using DashboardApi.Features.Push;
using dashboard_api.shared.entities;
using Microsoft.Extensions.Configuration;

namespace DashboardApi.Tests;

public sealed class PushHandlerTests
{
	private const string AppleEndpoint = "https://web.push.apple.com/QKbq0hO3pQnxNIwsC4BR";
	private static readonly string ValidKey = new('A', 87);
	private static readonly string ValidAuth = new('B', 22);

	private sealed class InMemoryPushAboStore : IPushAboStore
	{
		public Dictionary<string, PushAboEntity> Abos { get; } = [];

		public Task UpsertAsync(PushAboEntity abo, CancellationToken cancellationToken)
		{
			Abos[abo.Endpoint] = abo;
			return Task.CompletedTask;
		}

		public Task<PushAboEntity?> GetAsync(string endpoint, CancellationToken cancellationToken)
			=> Task.FromResult(Abos.GetValueOrDefault(endpoint));

		public Task DeleteAsync(string endpoint, CancellationToken cancellationToken)
		{
			Abos.Remove(endpoint);
			return Task.CompletedTask;
		}
	}

	private sealed class StubPushSender(PushErgebnis ergebnis) : IPushSender
	{
		public List<PushNachricht> Sent { get; } = [];

		public Task<PushErgebnis> SendeAsync(PushAboEntity abo, PushNachricht nachricht, CancellationToken cancellationToken)
		{
			Sent.Add(nachricht);
			return Task.FromResult(ergebnis);
		}
	}

	private static PushAboEntity Abo() => new()
	{
		PartitionKey = PushAbos.Partition,
		RowKey = PushAbos.RowKeyFor(AppleEndpoint),
		Endpoint = AppleEndpoint,
		P256dh = ValidKey,
		Auth = ValidAuth,
	};

	[Theory]
	[InlineData("https://web.push.apple.com/abc", true)]
	[InlineData("https://fcm.googleapis.com/fcm/send/abc", true)]
	[InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc", true)]
	[InlineData("https://wns2-par02p.notify.windows.com/w/?token=abc", true)]
	[InlineData("http://web.push.apple.com/abc", false)]
	[InlineData("https://evil.example.com/abc", false)]
	[InlineData("https://web.push.apple.com.evil.example.com/abc", false)]
	[InlineData("https://web.push.apple.com@evil.example.com/abc", false)]
	[InlineData("https://web.push.apple.com:8443/abc", false)]
	[InlineData("https://127.0.0.1/abc", false)]
	[InlineData("not a url", false)]
	public void Only_the_push_services_of_the_big_vendors_are_accepted(string endpoint, bool allowed)
		=> Assert.Equal(allowed, PushAbos.IsAllowedEndpoint(endpoint));

	[Fact]
	public void A_subscription_needs_well_formed_device_keys()
	{
		Assert.Null(PushAbos.Validate(new PushAboRequest(AppleEndpoint, ValidKey, ValidAuth)));
		Assert.Equal("Ungültiger Geräteschlüssel.", PushAbos.Validate(new PushAboRequest(AppleEndpoint, "kurz", ValidAuth)));
		Assert.Equal("Ungültiges Auth-Geheimnis.", PushAbos.Validate(new PushAboRequest(AppleEndpoint, ValidKey, new string('+', 22))));
		Assert.Equal("Unbekannter Push-Dienst.", PushAbos.Validate(null));
	}

	[Fact]
	public async Task Subscribing_stores_the_device_and_a_second_time_overwrites_it()
	{
		InMemoryPushAboStore store = new();
		SubscribePush.Handler handler = new(store);

		Assert.Null(await handler.HandleAsync(new PushAboRequest(AppleEndpoint, ValidKey, ValidAuth), TestContext.Current.CancellationToken));
		Assert.Null(await handler.HandleAsync(new PushAboRequest(AppleEndpoint, ValidKey, new string('C', 22)), TestContext.Current.CancellationToken));

		PushAboEntity stored = Assert.Single(store.Abos).Value;
		Assert.Equal(new string('C', 22), stored.Auth);
		Assert.Equal(PushAbos.RowKeyFor(AppleEndpoint), stored.RowKey);
	}

	[Fact]
	public async Task A_rejected_subscription_is_not_stored()
	{
		InMemoryPushAboStore store = new();
		SubscribePush.Handler handler = new(store);

		string? error = await handler.HandleAsync(new PushAboRequest("https://evil.example.com/x", ValidKey, ValidAuth), TestContext.Current.CancellationToken);

		Assert.Equal("Unbekannter Push-Dienst.", error);
		Assert.Empty(store.Abos);
	}

	[Fact]
	public async Task Unsubscribing_removes_the_device_and_an_unknown_one_is_no_error()
	{
		InMemoryPushAboStore store = new();
		await store.UpsertAsync(Abo(), TestContext.Current.CancellationToken);
		UnsubscribePush.Handler handler = new(store);

		await handler.HandleAsync(AppleEndpoint, TestContext.Current.CancellationToken);
		await handler.HandleAsync("https://fcm.googleapis.com/fcm/send/unbekannt", TestContext.Current.CancellationToken);

		Assert.Empty(store.Abos);
	}

	[Fact]
	public async Task A_test_push_goes_only_to_the_asking_device()
	{
		InMemoryPushAboStore store = new();
		await store.UpsertAsync(Abo(), TestContext.Current.CancellationToken);
		StubPushSender sender = new(PushErgebnis.Gesendet);
		SendTestPush.Handler handler = new(store, sender);

		PushErgebnis ergebnis = await handler.HandleAsync(AppleEndpoint, TestContext.Current.CancellationToken);

		Assert.Equal(PushErgebnis.Gesendet, ergebnis);
		Assert.Equal("Testmitteilung", Assert.Single(sender.Sent).Titel);
	}

	[Fact]
	public async Task A_test_push_to_an_unknown_device_sends_nothing()
	{
		StubPushSender sender = new(PushErgebnis.Gesendet);
		SendTestPush.Handler handler = new(new InMemoryPushAboStore(), sender);

		PushErgebnis ergebnis = await handler.HandleAsync(AppleEndpoint, TestContext.Current.CancellationToken);

		Assert.Equal(PushErgebnis.Abgemeldet, ergebnis);
		Assert.Empty(sender.Sent);
	}

	[Fact]
	public async Task A_revoked_subscription_is_removed_by_the_test_push()
	{
		InMemoryPushAboStore store = new();
		await store.UpsertAsync(Abo(), TestContext.Current.CancellationToken);
		SendTestPush.Handler handler = new(store, new StubPushSender(PushErgebnis.Abgemeldet));

		PushErgebnis ergebnis = await handler.HandleAsync(AppleEndpoint, TestContext.Current.CancellationToken);

		Assert.Equal(PushErgebnis.Abgemeldet, ergebnis);
		Assert.Empty(store.Abos);
	}

	[Fact]
	public void The_config_hides_the_key_until_all_vapid_settings_exist()
	{
		static GetPushConfig.Handler Handler(params (string Key, string Value)[] values) => new(new ConfigurationBuilder()
			.AddInMemoryCollection(values.ToDictionary(v => v.Key, v => (string?)v.Value))
			.Build());

		Assert.Null(Handler().Handle().PublicKey);
		Assert.Null(Handler(("VapidPublicKey", "pub"), ("VapidPrivateKey", "priv")).Handle().PublicKey);
		Assert.Equal("pub", Handler(("VapidPublicKey", "pub"), ("VapidPrivateKey", "priv"), ("VapidSubject", "mailto:a@b.at")).Handle().PublicKey);
	}
}
