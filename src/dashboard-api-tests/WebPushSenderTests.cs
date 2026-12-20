using System.Net;
using DashboardApi.Features.Push;
using dashboard_api.shared.entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace DashboardApi.Tests;

public sealed class WebPushSenderTests
{
	private sealed class StubHandler(HttpStatusCode status) : HttpMessageHandler
	{
		public List<HttpRequestMessage> Requests { get; } = [];

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Requests.Add(request);
			return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("{\"reason\":\"BadJwtToken\"}") });
		}
	}

	private static IConfiguration Vapid(bool configured = true)
	{
		System.Security.Cryptography.ECParameters p = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256).ExportParameters(true);
		return new ConfigurationBuilder().AddInMemoryCollection(configured
			? new Dictionary<string, string?>
			{
				["VapidPublicKey"] = WebPushProtocol.Base64Url([4, .. p.Q.X!, .. p.Q.Y!]),
				["VapidPrivateKey"] = WebPushProtocol.Base64Url(p.D!),
				["VapidSubject"] = "mailto:hof@alpakasoelde.at",
			}
			: new Dictionary<string, string?>()).Build();
	}

	private static PushAboEntity Abo() => new()
	{
		RowKey = "x",
		Endpoint = "https://web.push.apple.com/QKbq0hO3pQnxNIwsC4BR",
		P256dh = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4",
		Auth = "BTBZMqHH6r4Tts7J_aSIgg",
	};

	private static readonly PushNachricht Nachricht = new("Titel", "Text", "/website/messages", 2);

	[Theory]
	[InlineData(HttpStatusCode.Created, PushErgebnis.Gesendet)]
	[InlineData(HttpStatusCode.Gone, PushErgebnis.Abgemeldet)]
	[InlineData(HttpStatusCode.NotFound, PushErgebnis.Abgemeldet)]
	[InlineData(HttpStatusCode.BadRequest, PushErgebnis.Fehlgeschlagen)]
	[InlineData(HttpStatusCode.TooManyRequests, PushErgebnis.Fehlgeschlagen)]
	public async Task The_answer_of_the_push_service_decides_the_result(HttpStatusCode status, PushErgebnis expected)
	{
		StubHandler handler = new(status);
		WebPushSender sender = new(new HttpClient(handler), Vapid(), NullLogger<WebPushSender>.Instance);

		PushErgebnis result = await sender.SendeAsync(Abo(), Nachricht, TestContext.Current.CancellationToken);

		Assert.Equal(expected, result);
		HttpRequestMessage request = Assert.Single(handler.Requests);
		Assert.Equal(Abo().Endpoint, request.RequestUri!.ToString());
	}

	[Fact]
	public async Task Without_vapid_settings_nothing_is_sent()
	{
		StubHandler handler = new(HttpStatusCode.Created);
		WebPushSender sender = new(new HttpClient(handler), Vapid(configured: false), NullLogger<WebPushSender>.Instance);

		PushErgebnis result = await sender.SendeAsync(Abo(), Nachricht, TestContext.Current.CancellationToken);

		Assert.Equal(PushErgebnis.NichtEingerichtet, result);
		Assert.Empty(handler.Requests);
	}
}
