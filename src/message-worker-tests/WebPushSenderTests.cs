using System.Net;
using MessageWorker.Features.Push;
using MessageWorker.Shared;
using message_worker.shared.entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace MessageWorker.Tests;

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

	private sealed class InMemoryPushAboStore(params PushAboEntity[] seed) : IPushAboStore
	{
		public List<PushAboEntity> Abos { get; } = [.. seed];

		public Task<IReadOnlyList<PushAboEntity>> ListAsync(CancellationToken cancellationToken)
			=> Task.FromResult<IReadOnlyList<PushAboEntity>>([.. Abos]);

		public Task<PushAboEntity?> GetAsync(string rowKey, CancellationToken cancellationToken)
			=> Task.FromResult(Abos.FirstOrDefault(a => a.RowKey == rowKey));

		public Task DeleteAsync(string rowKey, CancellationToken cancellationToken)
		{
			Abos.RemoveAll(a => a.RowKey == rowKey);
			return Task.CompletedTask;
		}
	}

	private static IConfiguration Vapid(bool configured = true)
	{
		System.Security.Cryptography.ECParameters p = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256).ExportParameters(true);
		return new ConfigurationBuilder().AddInMemoryCollection(configured
			? new Dictionary<string, string?>
			{
				[EnvironmentVariables.VapidPublicKey] = WebPushProtocol.Base64Url([4, .. p.Q.X!, .. p.Q.Y!]),
				[EnvironmentVariables.VapidPrivateKey] = WebPushProtocol.Base64Url(p.D!),
				[EnvironmentVariables.VapidSubject] = "mailto:hof@alpakasoelde.at",
			}
			: new Dictionary<string, string?>()).Build();
	}

	private static PushAboEntity Abo(string rowKey = "abo-1") => new()
	{
		RowKey = rowKey,
		Endpoint = $"https://web.push.apple.com/{rowKey}",
		P256dh = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4",
		Auth = "BTBZMqHH6r4Tts7J_aSIgg",
	};

	private static readonly PushNachricht Nachricht = new("Titel", "Text", "/website/messages", 2);

	private static WebPushSender Sender(StubHandler handler, InMemoryPushAboStore store, IConfiguration? configuration = null)
		=> new(new HttpClient(handler), store, configuration ?? Vapid(), NullLogger<WebPushSender>.Instance);

	[Theory]
	[InlineData(HttpStatusCode.Created, PushErgebnis.Gesendet)]
	[InlineData(HttpStatusCode.Gone, PushErgebnis.Abgemeldet)]
	[InlineData(HttpStatusCode.NotFound, PushErgebnis.Abgemeldet)]
	[InlineData(HttpStatusCode.BadRequest, PushErgebnis.Fehlgeschlagen)]
	[InlineData(HttpStatusCode.TooManyRequests, PushErgebnis.Fehlgeschlagen)]
	public async Task The_answer_of_the_push_service_decides_the_result(HttpStatusCode status, PushErgebnis expected)
	{
		StubHandler handler = new(status);
		InMemoryPushAboStore store = new(Abo());

		PushErgebnis result = await Sender(handler, store).SendeAnAboAsync("abo-1", Nachricht, TestContext.Current.CancellationToken);

		Assert.Equal(expected, result);
		Assert.Equal("https://web.push.apple.com/abo-1", Assert.Single(handler.Requests).RequestUri!.ToString());
		// Only a revoked subscription is dropped; a rejected request may be a hiccup.
		Assert.Equal(expected == PushErgebnis.Abgemeldet ? 0 : 1, store.Abos.Count);
	}

	[Fact]
	public async Task A_message_goes_to_every_device_and_revoked_ones_are_removed_without_counting_as_failed()
	{
		StubHandler handler = new(HttpStatusCode.Gone);
		InMemoryPushAboStore store = new(Abo("abo-1"), Abo("abo-2"));

		PushErgebnis result = await Sender(handler, store).SendeAnAlleAsync(Nachricht, TestContext.Current.CancellationToken);

		Assert.Equal(PushErgebnis.Gesendet, result);
		Assert.Equal(2, handler.Requests.Count);
		Assert.Empty(store.Abos);
	}

	[Fact]
	public async Task One_device_that_is_rejected_makes_the_whole_push_failed_but_the_others_still_get_it()
	{
		StubHandler handler = new(HttpStatusCode.ServiceUnavailable);
		InMemoryPushAboStore store = new(Abo("abo-1"), Abo("abo-2"));

		PushErgebnis result = await Sender(handler, store).SendeAnAlleAsync(Nachricht, TestContext.Current.CancellationToken);

		Assert.Equal(PushErgebnis.Fehlgeschlagen, result);
		Assert.Equal(2, handler.Requests.Count);
		Assert.Equal(2, store.Abos.Count);
	}

	[Fact]
	public async Task Without_any_device_the_push_counts_as_delivered()
	{
		StubHandler handler = new(HttpStatusCode.Created);

		PushErgebnis result = await Sender(handler, new InMemoryPushAboStore()).SendeAnAlleAsync(Nachricht, TestContext.Current.CancellationToken);

		Assert.Equal(PushErgebnis.Gesendet, result);
		Assert.Empty(handler.Requests);
	}

	[Fact]
	public async Task A_device_that_is_not_subscribed_any_more_gets_nothing()
	{
		StubHandler handler = new(HttpStatusCode.Created);

		PushErgebnis result = await Sender(handler, new InMemoryPushAboStore()).SendeAnAboAsync("weg", Nachricht, TestContext.Current.CancellationToken);

		Assert.Equal(PushErgebnis.Abgemeldet, result);
		Assert.Empty(handler.Requests);
	}

	[Fact]
	public async Task Without_vapid_settings_nothing_is_sent()
	{
		StubHandler handler = new(HttpStatusCode.Created);
		InMemoryPushAboStore store = new(Abo());
		WebPushSender sender = Sender(handler, store, Vapid(configured: false));

		PushErgebnis all = await sender.SendeAnAlleAsync(Nachricht, TestContext.Current.CancellationToken);
		PushErgebnis single = await sender.SendeAnAboAsync("abo-1", Nachricht, TestContext.Current.CancellationToken);

		Assert.Equal(PushErgebnis.NichtEingerichtet, all);
		Assert.Equal(PushErgebnis.NichtEingerichtet, single);
		Assert.Empty(handler.Requests);
		Assert.Single(store.Abos);
	}
}
