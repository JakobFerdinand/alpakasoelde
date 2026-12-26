using Jobs.Features.Messages;
using Jobs.Features.Push;
using Jobs.Shared;
using jobs.shared.entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jobs.Tests;

public sealed class ProcessNewMessageHandlerTests
{
	private static readonly DateTimeOffset Queued = new(2026, 3, 2, 10, 15, 0, TimeSpan.Zero);

	private sealed class InMemoryStore : ProcessNewMessage.IMessageStore
	{
		public Dictionary<string, MessageEntity> Rows { get; } = [];

		public int Unread { get; set; } = 1;

		public Task<MessageEntity?> GetAsync(string id, CancellationToken cancellationToken)
			=> Task.FromResult(Rows.GetValueOrDefault(id));

		public Task<MessageEntity> AddAsync(MessageEntity entity, CancellationToken cancellationToken)
			=> Task.FromResult(Rows.TryAdd(entity.RowKey, entity) ? entity : Rows[entity.RowKey]);

		public Task MarkPushSentAsync(string id, CancellationToken cancellationToken)
		{
			Rows[id].PushSent = true;
			return Task.CompletedTask;
		}

		public Task MarkEmailSentAsync(string id, CancellationToken cancellationToken)
		{
			Rows[id].EmailSent = true;
			return Task.CompletedTask;
		}

		public Task<int> CountUnreadAsync(CancellationToken cancellationToken) => Task.FromResult(Unread);
	}

	private sealed record SentEmail(string Sender, string[] Recipients, string Subject, string PlainText, string Html);

	private sealed class RecordingEmailSender : ProcessNewMessage.IEmailSender
	{
		public List<SentEmail> Sent { get; } = [];

		public int FailuresLeft { get; set; }

		public Task SendAsync(string senderEmail, IEnumerable<string> recipients, string subject, string plainText, string html, CancellationToken cancellationToken)
		{
			if (FailuresLeft > 0)
			{
				FailuresLeft--;
				throw new InvalidOperationException("email down");
			}
			Sent.Add(new SentEmail(senderEmail, [.. recipients], subject, plainText, html));
			return Task.CompletedTask;
		}
	}

	private sealed class RecordingPushSender : IPushSender
	{
		public List<PushNachricht> Sent { get; } = [];

		public bool Throws { get; init; }

		/// <summary>The outcomes of the next calls; once used up, every call is delivered.</summary>
		public Queue<PushErgebnis> Outcomes { get; } = [];

		public Task<PushErgebnis> SendeAnAlleAsync(PushNachricht nachricht, CancellationToken cancellationToken)
		{
			if (Throws) throw new InvalidOperationException("push down");
			Sent.Add(nachricht);
			return Task.FromResult(Outcomes.TryDequeue(out PushErgebnis outcome) ? outcome : PushErgebnis.Gesendet);
		}

		public Task<PushErgebnis> SendeAnAboAsync(string rowKey, PushNachricht nachricht, CancellationToken cancellationToken)
			=> throw new NotSupportedException();
	}

	private sealed class StubClassifier(Einschaetzung einschaetzung) : IMessageClassifier
	{
		public int Calls { get; private set; }

		public DateTimeOffset ReceivedAt { get; private set; }

		public Task<Einschaetzung> ClassifyAsync(string name, string email, string message, DateTimeOffset receivedAt, CancellationToken cancellationToken)
		{
			Calls++;
			ReceivedAt = receivedAt;
			return Task.FromResult(einschaetzung);
		}
	}

	private static IConfiguration Configuration(bool email = true) => new ConfigurationBuilder()
		.AddInMemoryCollection(email
			? new Dictionary<string, string?>
			{
				[EnvironmentVariables.EmailSenderAddress] = "noreply@alpakasoelde.at",
				// Deliberately ragged: the handler has to split, trim and drop the blank.
				[EnvironmentVariables.ReceiverEmailAddresses] = "hof@alpakasoelde.at; kontakt@alpakasoelde.at ;;",
			}
			: new Dictionary<string, string?>())
		.Build();

	private sealed record Fixture(
		ProcessNewMessage.Handler Handler,
		InMemoryStore Store,
		RecordingEmailSender Emails,
		RecordingPushSender Push,
		StubClassifier Classifier);

	private static Fixture Create(Einschaetzung? einschaetzung = null, bool email = true, bool pushThrows = false)
	{
		InMemoryStore store = new();
		RecordingEmailSender emails = new();
		RecordingPushSender push = new() { Throws = pushThrows };
		StubClassifier classifier = new(einschaetzung ?? Einschaetzung.Unbekannt);
		return new Fixture(
			new ProcessNewMessage.Handler(store, emails, push, classifier, NullLogger<ProcessNewMessage.Handler>.Instance, Configuration(email)),
			store, emails, push, classifier);
	}

	private static ProcessNewMessage.NewMessage Message(string id = "m-1", string? phone = "+43 660 1234567", string text = "Wir wollen wandern.")
		=> new(id, "Anna Huber", "anna@example.at", phone, text);

	[Fact]
	public async Task A_legit_message_is_stored_pushed_and_emailed_to_every_configured_receiver()
	{
		var f = Create();
		f.Store.Unread = 3;

		await f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken);

		MessageEntity stored = Assert.Single(f.Store.Rows).Value;
		Assert.Equal("m-1", stored.RowKey);
		Assert.Equal("ContactPartition", stored.PartitionKey);
		Assert.Equal("Anna Huber", stored.Name);
		Assert.Equal("+43 660 1234567", stored.Phone);
		Assert.False(stored.IsSpam);
		Assert.True(stored.PushSent);

		PushNachricht push = Assert.Single(f.Push.Sent);
		Assert.Equal("Neue Nachricht von Anna Huber", push.Titel);
		Assert.Equal("Wir wollen wandern.", push.Text);
		Assert.Equal("/website/messages", push.Url);
		Assert.Equal(3, push.Ungelesen);

		SentEmail sent = Assert.Single(f.Emails.Sent);
		Assert.Equal("noreply@alpakasoelde.at", sent.Sender);
		Assert.Equal(["hof@alpakasoelde.at", "kontakt@alpakasoelde.at"], sent.Recipients);
		Assert.Equal("Neue Kontaktanfrage über alpakasoelde.at", sent.Subject);
		Assert.Contains("Telefon: +43 660 1234567", sent.PlainText);
		Assert.Contains("<strong>Telefon:</strong> +43 660 1234567", sent.Html);
	}

	[Fact]
	public async Task The_row_is_dated_by_when_the_message_was_queued_not_by_when_it_was_processed()
	{
		var f = Create();

		await f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken);

		Assert.Equal(Queued, f.Store.Rows["m-1"].ReceivedAt);
		Assert.Equal(Queued, f.Classifier.ReceivedAt);
	}

	[Fact]
	public async Task Without_a_queue_time_the_row_is_dated_by_the_processing_time()
	{
		var f = Create();
		DateTimeOffset before = DateTimeOffset.UtcNow;

		await f.Handler.HandleAsync(Message(), null, TestContext.Current.CancellationToken);

		Assert.InRange(f.Store.Rows["m-1"].ReceivedAt!.Value, before, DateTimeOffset.UtcNow);
	}

	[Fact]
	public async Task A_retry_leaves_the_received_date_alone()
	{
		var f = Create();
		f.Emails.FailuresLeft = 1;

		await Assert.ThrowsAsync<InvalidOperationException>(() => f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken));
		await f.Handler.HandleAsync(Message(), Queued.AddDays(1), TestContext.Current.CancellationToken);

		Assert.Equal(Queued, f.Store.Rows["m-1"].ReceivedAt);
	}

	// The host hands trigger metadata that is not a string to the isolated worker as JSON.
	[Theory]
	[InlineData("\"2026-03-02T10:15:00+00:00\"")]
	[InlineData("2026-03-02T10:15:00+00:00")]
	public void The_queue_time_is_read_from_the_trigger_metadata(string insertionTime)
	{
		Dictionary<string, object?> bindingData = new() { ["InsertionTime"] = insertionTime };

		Assert.Equal(Queued, ProcessNewMessage.QueuedAt(bindingData));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("bald")]
	public void Unusable_trigger_metadata_gives_no_queue_time(string? insertionTime)
	{
		Dictionary<string, object?> bindingData = new() { ["InsertionTime"] = insertionTime };

		Assert.Null(ProcessNewMessage.QueuedAt(bindingData));
		Assert.Null(ProcessNewMessage.QueuedAt(new Dictionary<string, object?>()));
	}

	[Fact]
	public async Task A_message_without_a_phone_number_leaves_the_phone_line_out()
	{
		var f = Create();

		await f.Handler.HandleAsync(Message(phone: null), Queued, TestContext.Current.CancellationToken);

		Assert.Null(Assert.Single(f.Store.Rows).Value.Phone);
		SentEmail sent = Assert.Single(f.Emails.Sent);
		Assert.DoesNotContain("Telefon", sent.PlainText);
		Assert.DoesNotContain("Telefon", sent.Html);
	}

	[Fact]
	public async Task Spam_is_stored_but_neither_pushed_nor_emailed()
	{
		var f = Create(new Einschaetzung(IsSpam: true, SpamUnsicher: false, Anliegen: "sonstiges", Dringend: false));

		await f.Handler.HandleAsync(Message(text: "Buy cheap traffic now"), Queued, TestContext.Current.CancellationToken);

		Assert.True(Assert.Single(f.Store.Rows).Value.IsSpam);
		Assert.Empty(f.Push.Sent);
		Assert.Empty(f.Emails.Sent);
	}

	[Fact]
	public async Task An_unsure_message_is_delivered_but_flagged_as_possible_spam()
	{
		var f = Create(new Einschaetzung(IsSpam: false, SpamUnsicher: true, Anliegen: null, Dringend: false));

		await f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken);

		MessageEntity stored = Assert.Single(f.Store.Rows).Value;
		Assert.False(stored.IsSpam);
		Assert.True(stored.SpamUnsicher);
		Assert.Equal("Vielleicht Spam: Neue Nachricht von Anna Huber", Assert.Single(f.Push.Sent).Titel);
		Assert.Equal("Vielleicht Spam: Neue Kontaktanfrage über alpakasoelde.at", Assert.Single(f.Emails.Sent).Subject);
	}

	[Fact]
	public async Task Topic_and_urgency_are_stored_and_mentioned_in_push_and_email()
	{
		var f = Create(new Einschaetzung(IsSpam: false, SpamUnsicher: false, Anliegen: "besuch", Dringend: true));

		await f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken);

		MessageEntity stored = Assert.Single(f.Store.Rows).Value;
		Assert.Equal("besuch", stored.Anliegen);
		Assert.True(stored.Dringend);
		Assert.Equal("Dringend · Hofbesuch: Wir wollen wandern.", Assert.Single(f.Push.Sent).Text);
		SentEmail sent = Assert.Single(f.Emails.Sent);
		Assert.Equal("Neue Kontaktanfrage über alpakasoelde.at", sent.Subject);
		Assert.Contains("Anliegen: Hofbesuch", sent.PlainText);
		Assert.Contains("Dringend: ja", sent.PlainText);
		Assert.Contains("<strong>Anliegen:</strong> Hofbesuch", sent.Html);
		Assert.Contains("<strong>Dringend:</strong> ja", sent.Html);
	}

	[Fact]
	public async Task The_html_mail_encodes_what_the_visitor_typed()
	{
		var f = Create();

		await f.Handler.HandleAsync(Message(text: "<script>alert(1)</script>"), Queued, TestContext.Current.CancellationToken);

		SentEmail sent = Assert.Single(f.Emails.Sent);
		Assert.DoesNotContain("<script>", sent.Html);
		Assert.Contains("&lt;script&gt;", sent.Html);
	}

	[Fact]
	public async Task A_long_message_is_cut_and_whitespace_collapsed_for_the_push_text()
	{
		var f = Create();

		await f.Handler.HandleAsync(Message(text: new string('a', 500)), Queued, TestContext.Current.CancellationToken);

		Assert.Equal(141, Assert.Single(f.Push.Sent).Text.Length);
		Assert.EndsWith("…", f.Push.Sent[0].Text);

		var g = Create();
		await g.Handler.HandleAsync(Message(text: "Wir   wollen\nwandern."), Queued, TestContext.Current.CancellationToken);
		Assert.Equal("Wir wollen wandern.", Assert.Single(g.Push.Sent).Text);
	}

	[Fact]
	public async Task A_push_that_throws_does_not_stop_the_email_and_the_queue_retries_it()
	{
		var f = Create(pushThrows: true);

		await Assert.ThrowsAsync<InvalidOperationException>(() => f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken));

		MessageEntity row = Assert.Single(f.Store.Rows).Value;
		Assert.Single(f.Emails.Sent);
		Assert.True(row.EmailSent);
		Assert.False(row.PushSent);
	}

	[Fact]
	public async Task A_push_that_a_device_did_not_accept_is_retried_and_the_email_is_not_sent_twice()
	{
		var f = Create();
		f.Push.Outcomes.Enqueue(PushErgebnis.Fehlgeschlagen);

		await Assert.ThrowsAsync<InvalidOperationException>(() => f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken));
		Assert.False(Assert.Single(f.Store.Rows).Value.PushSent);

		await f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken); // the retry

		Assert.True(f.Store.Rows["m-1"].PushSent);
		Assert.Equal(2, f.Push.Sent.Count);
		Assert.Single(f.Emails.Sent);
		Assert.Equal(1, f.Classifier.Calls);
	}

	[Fact]
	public async Task A_failing_email_throws_so_that_the_queue_retries_and_the_retry_does_not_push_twice()
	{
		var f = Create();
		f.Emails.FailuresLeft = 1;

		await Assert.ThrowsAsync<InvalidOperationException>(() => f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken));
		await f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken); // the retry

		Assert.Single(f.Store.Rows);
		Assert.Single(f.Push.Sent);
		Assert.Single(f.Emails.Sent);
		Assert.Equal(1, f.Classifier.Calls);
	}

	[Fact]
	public async Task Missing_vapid_settings_are_no_reason_to_retry()
	{
		var f = Create();
		f.Push.Outcomes.Enqueue(PushErgebnis.NichtEingerichtet);

		await f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken);

		Assert.True(Assert.Single(f.Store.Rows).Value.PushSent);
		Assert.Single(f.Emails.Sent);
	}

	[Fact]
	public async Task A_message_that_is_completely_done_is_not_sent_again()
	{
		var f = Create();

		await f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken);
		await f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken); // a duplicate delivery of the queue message

		Assert.Single(f.Push.Sent);
		Assert.Single(f.Emails.Sent);
	}

	[Fact]
	public async Task Without_email_settings_the_message_is_still_stored_and_pushed()
	{
		var f = Create(email: false);

		await f.Handler.HandleAsync(Message(), Queued, TestContext.Current.CancellationToken);

		Assert.Single(f.Push.Sent);
		Assert.Empty(f.Emails.Sent);
	}
}
