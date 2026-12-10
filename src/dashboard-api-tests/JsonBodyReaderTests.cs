using System.Net;
using System.Text;
using DashboardApi.Features.Produkte;
using DashboardApi.Shared;
using DashboardApi.Tests.Fakes;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DashboardApi.Tests;

public sealed class JsonBodyReaderTests
{
	[Fact]
	public async Task Property_names_are_matched_case_insensitively()
	{
		FakeHttpRequestData request = RequestWithBody("""{"naMe":"Heu","PREIS":12.5}""");

		var (payload, invalid) = await JsonBodyReader.ReadAsync<ProduktRequest>(request, "add-produkt", NullLogger.Instance, TestContext.Current.CancellationToken);

		Assert.Null(invalid);
		Assert.Equal(new ProduktCommand("Heu", 12.5, null), payload!.ToCommand());
	}

	[Fact]
	public async Task A_json_null_body_yields_a_null_payload_and_no_response()
	{
		FakeHttpRequestData request = RequestWithBody("null");

		var (payload, invalid) = await JsonBodyReader.ReadAsync<ProduktRequest>(request, "add-produkt", NullLogger.Instance, TestContext.Current.CancellationToken);

		Assert.Null(payload);
		Assert.Null(invalid);
	}

	[Theory]
	[InlineData("{")]
	[InlineData("""{"name":4}""")]
	[InlineData("kein json")]
	public async Task An_unreadable_body_yields_the_400_problem_details(string body)
	{
		FakeHttpRequestData request = RequestWithBody(body);

		var (payload, invalid) = await JsonBodyReader.ReadAsync<ProduktRequest>(request, "add-produkt", NullLogger.Instance, TestContext.Current.CancellationToken);

		Assert.Null(payload);
		Assert.NotNull(invalid);
		Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
		Assert.Equal("""{"title":"Bad Request","status":400,"detail":"Ung\u00FCltiger Anfrageinhalt."}""", ((FakeHttpResponseData)invalid).BodyText());
	}

	[Fact]
	public async Task An_unreadable_body_is_logged_as_a_warning_naming_the_function()
	{
		FakeHttpRequestData request = RequestWithBody("{");
		RecordingLogger logger = new();

		await JsonBodyReader.ReadAsync<ProduktRequest>(request, "update-produkt", logger, TestContext.Current.CancellationToken);

		RecordedLog entry = Assert.Single(logger.Entries);
		Assert.Equal(LogLevel.Warning, entry.Level);
		Assert.Equal("Invalid JSON payload for update-produkt.", entry.Message);
	}

	private static FakeHttpRequestData RequestWithBody(string json)
	{
		FakeHttpRequestData request = new();
		byte[] bytes = Encoding.UTF8.GetBytes(json);
		request.Body.Write(bytes, 0, bytes.Length);
		request.Body.Position = 0;
		return request;
	}

	private sealed record RecordedLog(LogLevel Level, string Message);

	private sealed class RecordingLogger : ILogger
	{
		public List<RecordedLog> Entries { get; } = [];

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled<TState>(TState state) => true;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
			Entries.Add(new RecordedLog(logLevel, formatter(state, exception)));
	}
}
