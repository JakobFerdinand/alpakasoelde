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

	private sealed class RecordingTestQueue : SendTestPush.IPushTestQueue
	{
		public List<SendTestPush.TestPushRequest> Enqueued { get; } = [];

		public Task EnqueueAsync(SendTestPush.TestPushRequest request, CancellationToken cancellationToken)
		{
			Enqueued.Add(request);
			return Task.CompletedTask;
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
	public async Task A_test_push_is_queued_for_the_asking_device_only()
	{
		InMemoryPushAboStore store = new();
		await store.UpsertAsync(Abo(), TestContext.Current.CancellationToken);
		RecordingTestQueue queue = new();

		bool queued = await new SendTestPush.Handler(store, queue).HandleAsync(AppleEndpoint, TestContext.Current.CancellationToken);

		Assert.True(queued);
		// The jobs app reads the subscription by this key, the same hash the subscription was stored under.
		Assert.Equal(PushAbos.RowKeyFor(AppleEndpoint), Assert.Single(queue.Enqueued).RowKey);
	}

	[Fact]
	public async Task A_test_push_to_an_unknown_device_queues_nothing()
	{
		RecordingTestQueue queue = new();

		bool queued = await new SendTestPush.Handler(new InMemoryPushAboStore(), queue).HandleAsync(AppleEndpoint, TestContext.Current.CancellationToken);

		Assert.False(queued);
		Assert.Empty(queue.Enqueued);
	}

	[Fact]
	public void The_config_hands_out_the_public_key_only_when_it_exists()
	{
		static GetPushConfig.Handler Handler(params (string Key, string Value)[] values) => new(new ConfigurationBuilder()
			.AddInMemoryCollection(values.ToDictionary(v => v.Key, v => (string?)v.Value))
			.Build());

		Assert.Null(Handler().Handle().PublicKey);
		Assert.Null(Handler(("VapidPublicKey", "")).Handle().PublicKey);
		Assert.Equal("pub", Handler(("VapidPublicKey", "pub")).Handle().PublicKey);
	}
}
