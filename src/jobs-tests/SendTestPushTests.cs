using Jobs.Features.Push;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jobs.Tests;

public sealed class SendTestPushTests
{
	private sealed class StubPushSender(PushErgebnis result) : IPushSender
	{
		public List<(string RowKey, PushNachricht Nachricht)> Sent { get; } = [];

		public Task<PushErgebnis> SendeAnAlleAsync(PushNachricht nachricht, CancellationToken cancellationToken) => throw new NotSupportedException();

		public Task<PushErgebnis> SendeAnAboAsync(string rowKey, PushNachricht nachricht, CancellationToken cancellationToken)
		{
			Sent.Add((rowKey, nachricht));
			return Task.FromResult(result);
		}
	}

	[Fact]
	public async Task The_test_push_goes_only_to_the_requested_device()
	{
		StubPushSender sender = new(PushErgebnis.Gesendet);
		SendTestPush.Handler handler = new(sender, NullLogger<SendTestPush.Handler>.Instance);

		PushErgebnis result = await handler.HandleAsync(new SendTestPush.TestPushRequest("abo-1"), TestContext.Current.CancellationToken);

		Assert.Equal(PushErgebnis.Gesendet, result);
		var (rowKey, nachricht) = Assert.Single(sender.Sent);
		Assert.Equal("abo-1", rowKey);
		Assert.Equal("Testmitteilung", nachricht.Titel);
		// A test push must leave the badge alone: 0 would clear the unread count.
		Assert.Null(nachricht.Ungelesen);
	}

	[Theory]
	[InlineData(PushErgebnis.Abgemeldet)]
	[InlineData(PushErgebnis.Fehlgeschlagen)]
	[InlineData(PushErgebnis.NichtEingerichtet)]
	public async Task A_test_push_that_goes_wrong_is_reported_in_the_result_and_not_thrown(PushErgebnis outcome)
	{
		SendTestPush.Handler handler = new(new StubPushSender(outcome), NullLogger<SendTestPush.Handler>.Instance);

		Assert.Equal(outcome, await handler.HandleAsync(new SendTestPush.TestPushRequest("abo-1"), TestContext.Current.CancellationToken));
	}
}
