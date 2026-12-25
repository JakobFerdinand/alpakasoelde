using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Jobs.Features.Messages;
using Jobs.Shared;

namespace Jobs.Tests;

public sealed class DecisionMessageClassifierTests
{
	private sealed class FakeHttp(Func<HttpResponseMessage> respond) : HttpMessageHandler
	{
		public List<(HttpMethod Method, string Url, string? ApiKey, string Body)> Requests { get; } = [];
		public List<long?> Laengen { get; } = [];

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			// Vor dem Lesen: Foundry lehnt Anfragen ohne Content-Length mit 400 ab.
			Laengen.Add(request.Content!.Headers.ContentLength);
			Requests.Add((
				request.Method,
				request.RequestUri!.ToString(),
				request.Headers.TryGetValues("api-key", out var keys) ? keys.Single() : null,
				await request.Content!.ReadAsStringAsync(cancellationToken)));
			return respond();
		}
	}

	private static FakeHttp Answering(string json, HttpStatusCode status = HttpStatusCode.OK)
		=> new(() => new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

	private static string Answer(double spam = 0.01, string anliegen = "besuch", double dringend = 0.1) => JsonSerializer.Serialize(new
	{
		model = "Microsoft-Decision-1.1",
		answers = new
		{
			spam = new { type = "noul", noul = spam },
			anliegen = new { type = "choice", choice = anliegen, confidence = 0.8 },
			dringend = new { type = "noul", noul = dringend },
		},
	});

	private static DecisionMessageClassifier Create(
		FakeHttp http, string? endpoint = "https://example.services.ai.azure.com/", string? apiKey = "key", string? deployment = "decision")
	{
		IConfiguration configuration = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?>
			{
				[EnvironmentVariables.DecisionEndpoint] = endpoint,
				[EnvironmentVariables.DecisionApiKey] = apiKey,
				[EnvironmentVariables.DecisionDeployment] = deployment,
			})
			.Build();

		return new DecisionMessageClassifier(new HttpClient(http), configuration, NullLogger<DecisionMessageClassifier>.Instance);
	}

	private static Task<Einschaetzung> Classify(DecisionMessageClassifier classifier)
		=> classifier.ClassifyAsync("Anna", "anna@example.at", "Können wir morgen wandern?",
			new DateTimeOffset(2026, 12, 25, 9, 30, 0, TimeSpan.Zero), TestContext.Current.CancellationToken);

	[Fact]
	public async Task One_request_asks_the_three_questions_about_the_message()
	{
		FakeHttp http = Answering(Answer());

		await Classify(Create(http));

		var request = Assert.Single(http.Requests);
		Assert.NotNull(Assert.Single(http.Laengen));
		Assert.Equal(HttpMethod.Post, request.Method);
		Assert.Equal("https://example.services.ai.azure.com/providers/microsoft/v1/systemone", request.Url);
		Assert.Equal("key", request.ApiKey);

		using JsonDocument body = JsonDocument.Parse(request.Body);
		Assert.Equal("decision", body.RootElement.GetProperty("model").GetString());

		JsonElement state = body.RootElement.GetProperty("state");
		Assert.Equal("Anna", state.GetProperty("name").GetString());
		Assert.Equal("anna@example.at", state.GetProperty("email").GetString());
		Assert.Equal("Können wir morgen wandern?", state.GetProperty("nachricht").GetString());
		Assert.Equal("2026-12-25", state.GetProperty("eingegangenAm").GetString());

		JsonElement questions = body.RootElement.GetProperty("questions");
		foreach (string name in new[] { "spam", "dringend" })
		{
			JsonElement question = questions.GetProperty(name);
			Assert.Equal("noul", question.GetProperty("type").GetString());
			Assert.NotEmpty(question.GetProperty("instructions").GetString()!);
			Assert.NotEmpty(question.GetProperty("criteria").GetProperty("true").GetString()!);
			Assert.NotEmpty(question.GetProperty("criteria").GetProperty("false").GetString()!);
		}

		JsonElement anliegen = questions.GetProperty("anliegen");
		Assert.Equal("choice", anliegen.GetProperty("type").GetString());
		Assert.Equal(
			["gutschein", "besuch", "veranstaltung", "sonstiges"],
			anliegen.GetProperty("criteria").EnumerateObject().Select(option => option.Name));
	}

	[Theory]
	[InlineData(0.99, true, false)]
	[InlineData(0.85, true, false)]
	[InlineData(0.8499, false, true)]
	[InlineData(0.35, false, true)]
	[InlineData(0.3499, false, false)]
	[InlineData(0.0, false, false)]
	public async Task The_spam_probability_decides_between_spam_unsure_and_legit(double probability, bool spam, bool unsure)
	{
		Einschaetzung result = await Classify(Create(Answering(Answer(spam: probability))));

		Assert.Equal(spam, result.IsSpam);
		Assert.Equal(unsure, result.SpamUnsicher);
	}

	[Theory]
	[InlineData(0.7, true)]
	[InlineData(0.6999, false)]
	public async Task Urgency_starts_at_seventy_percent(double probability, bool urgent)
	{
		Einschaetzung result = await Classify(Create(Answering(Answer(dringend: probability))));

		Assert.Equal(urgent, result.Dringend);
	}

	[Theory]
	[InlineData("gutschein", "gutschein")]
	[InlineData("veranstaltung", "veranstaltung")]
	[InlineData("erfunden", null)]
	public async Task The_topic_is_one_of_the_known_options(string choice, string? expected)
	{
		Einschaetzung result = await Classify(Create(Answering(Answer(anliegen: choice))));

		Assert.Equal(expected, result.Anliegen);
	}

	// The classifier fails open on purpose: a misconfigured or broken filter must
	// let a real enquiry through rather than silently swallow it.
	[Theory]
	[InlineData(null, "key", "decision")]
	[InlineData("https://example.services.ai.azure.com/", null, "decision")]
	[InlineData("https://example.services.ai.azure.com/", "key", null)]
	[InlineData("   ", "key", "decision")]
	public async Task Incomplete_configuration_classifies_as_legit_without_a_request(string? endpoint, string? apiKey, string? deployment)
	{
		FakeHttp http = Answering(Answer(spam: 1));

		Einschaetzung result = await Classify(Create(http, endpoint, apiKey, deployment));

		Assert.Equal(Einschaetzung.Unbekannt, result);
		Assert.Empty(http.Requests);
	}

	[Theory]
	[InlineData(HttpStatusCode.InternalServerError, "{}")]
	[InlineData(HttpStatusCode.Unauthorized, "")]
	[InlineData(HttpStatusCode.OK, "kein json")]
	[InlineData(HttpStatusCode.OK, "null")]
	[InlineData(HttpStatusCode.OK, "{\"answers\":{}}")]
	[InlineData(HttpStatusCode.OK, "{\"answers\":{\"spam\":{\"type\":\"noul\",\"noul\":\"hoch\"}}}")]
	public async Task An_error_or_an_unreadable_answer_classifies_as_legit(HttpStatusCode status, string body)
	{
		Einschaetzung result = await Classify(Create(Answering(body, status)));

		Assert.Equal(Einschaetzung.Unbekannt, result);
	}

	[Fact]
	public async Task A_timeout_of_the_request_classifies_as_legit()
	{
		FakeHttp http = new(() => throw new TaskCanceledException("timeout"));

		Assert.Equal(Einschaetzung.Unbekannt, await Classify(Create(http)));
	}

	[Fact]
	public async Task Unusable_endpoint_classifies_as_legit_instead_of_throwing()
	{
		Einschaetzung result = await Classify(Create(Answering(Answer(spam: 1)), endpoint: "nicht-einmal-eine-url"));

		Assert.Equal(Einschaetzung.Unbekannt, result);
	}
}
