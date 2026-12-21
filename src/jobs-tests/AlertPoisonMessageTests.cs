using Jobs.Features.Messages;
using Jobs.Features.Push;
using Jobs.Shared;
using jobs.shared.entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jobs.Tests;

public sealed class AlertPoisonMessageTests
{
	private sealed class StubStore(bool stored, bool throws = false) : ProcessNewMessage.IMessageStore
	{
		public Task<MessageEntity?> GetAsync(string id, CancellationToken cancellationToken)
			=> throws
				? throw new InvalidOperationException("table down")
				: Task.FromResult<MessageEntity?>(stored ? new MessageEntity { RowKey = id, Name = "n", Email = "e", Message = "m" } : null);

		public Task<MessageEntity> AddAsync(MessageEntity entity, CancellationToken cancellationToken) => throw new NotSupportedException();

		public Task MarkPushSentAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();

		public Task MarkEmailSentAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();

		public Task<int> CountUnreadAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
	}

	private sealed class RecordingPush(bool throws = false) : IPushSender
	{
		public List<PushNachricht> Sent { get; } = [];

		public Task<PushErgebnis> SendeAnAlleAsync(PushNachricht nachricht, CancellationToken cancellationToken)
		{
			if (throws) throw new InvalidOperationException("push down");
			Sent.Add(nachricht);
			return Task.FromResult(PushErgebnis.Gesendet);
		}

		public Task<PushErgebnis> SendeAnAboAsync(string rowKey, PushNachricht nachricht, CancellationToken cancellationToken) => throw new NotSupportedException();
	}

	private sealed class RecordingEmail(bool throws = false) : ProcessNewMessage.IEmailSender
	{
		public List<(string[] Recipients, string Subject, string Plain, string Html)> Sent { get; } = [];

		public Task SendAsync(string senderEmail, IEnumerable<string> recipients, string subject, string plainText, string html, CancellationToken cancellationToken)
		{
			if (throws) throw new InvalidOperationException("email down");
			Sent.Add(([.. recipients], subject, plainText, html));
			return Task.CompletedTask;
		}
	}

	private const string Body = """{"id":"m-1","name":"Anna Huber","email":"anna@example.at","phone":null,"message":"Wir wollen <b>wandern</b>."}""";

	private static IConfiguration Configuration(bool email = true) => new ConfigurationBuilder()
		.AddInMemoryCollection(email
			? new Dictionary<string, string?>
			{
				[EnvironmentVariables.EmailSenderAddress] = "noreply@alpakasoelde.at",
				[EnvironmentVariables.ReceiverEmailAddresses] = "hof@alpakasoelde.at",
			}
			: new Dictionary<string, string?>())
		.Build();

	private static AlertPoisonMessage.Handler Handler(ProcessNewMessage.IMessageStore store, RecordingPush push, RecordingEmail email, bool emailConfigured = true)
		=> new(store, email, push, NullLogger<AlertPoisonMessage.Handler>.Instance, Configuration(emailConfigured));

	[Fact]
	public async Task A_stored_message_is_reported_by_push_and_by_email_with_its_text()
	{
		RecordingPush push = new();
		RecordingEmail email = new();

		await Handler(new StubStore(stored: true), push, email).HandleAsync(Body, TestContext.Current.CancellationToken);

		PushNachricht sent = Assert.Single(push.Sent);
		Assert.Equal("Kontaktanfrage von Anna Huber nicht zugestellt", sent.Titel);
		Assert.Contains("steht aber im Dashboard", sent.Text);
		Assert.Equal("/website/messages", sent.Url);
		// An alert must not touch the badge: a made-up 0 would clear the real unread count.
		Assert.Null(sent.Ungelesen);

		var mail = Assert.Single(email.Sent);
		Assert.Equal(["hof@alpakasoelde.at"], mail.Recipients);
		Assert.Contains("Wir wollen <b>wandern</b>.", mail.Plain);
		Assert.Contains("&lt;b&gt;wandern&lt;/b&gt;", mail.Html);
		Assert.DoesNotContain("<b>wandern</b>", mail.Html);
	}

	[Fact]
	public async Task A_message_that_was_not_stored_says_so()
	{
		RecordingPush push = new();

		await Handler(new StubStore(stored: false), push, new RecordingEmail()).HandleAsync(Body, TestContext.Current.CancellationToken);

		Assert.Contains("nicht gespeichert", Assert.Single(push.Sent).Text);
	}

	[Theory]
	[InlineData("not json")]
	[InlineData("{}")]
	[InlineData("")]
	public async Task An_unreadable_message_still_raises_the_push_but_has_no_text_to_email(string body)
	{
		RecordingPush push = new();
		RecordingEmail email = new();

		await Handler(new StubStore(stored: false), push, email).HandleAsync(body, TestContext.Current.CancellationToken);

		Assert.Equal("Kontaktanfrage nicht zugestellt", Assert.Single(push.Sent).Titel);
		Assert.Empty(email.Sent);
	}

	[Fact]
	public async Task A_failing_channel_neither_stops_the_other_nor_throws()
	{
		RecordingEmail email = new();
		await Handler(new StubStore(stored: true), new RecordingPush(throws: true), email).HandleAsync(Body, TestContext.Current.CancellationToken);
		Assert.Single(email.Sent);

		RecordingPush push = new();
		await Handler(new StubStore(stored: true), push, new RecordingEmail(throws: true)).HandleAsync(Body, TestContext.Current.CancellationToken);
		Assert.Single(push.Sent);
	}

	[Fact]
	public async Task A_store_that_cannot_be_read_does_not_stop_the_alert()
	{
		RecordingPush push = new();

		await Handler(new StubStore(stored: true, throws: true), push, new RecordingEmail()).HandleAsync(Body, TestContext.Current.CancellationToken);

		Assert.Contains("nicht gespeichert", Assert.Single(push.Sent).Text);
	}

	[Fact]
	public async Task Without_email_settings_only_the_push_goes_out()
	{
		RecordingPush push = new();
		RecordingEmail email = new();

		await Handler(new StubStore(stored: true), push, email, emailConfigured: false).HandleAsync(Body, TestContext.Current.CancellationToken);

		Assert.Single(push.Sent);
		Assert.Empty(email.Sent);
	}
}
