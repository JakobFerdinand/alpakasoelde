using WebsiteApi.Features.Messages;

namespace WebsiteApi.Tests;

public sealed class SendMessageHandlerTests
{
	private sealed class RecordingQueue : SendMessage.IMessageQueue
	{
		public List<SendMessage.NewMessage> Enqueued { get; } = [];

		public bool Throws { get; init; }

		public Task EnqueueAsync(SendMessage.NewMessage message, CancellationToken cancellationToken)
		{
			if (Throws) throw new InvalidOperationException("queue down");
			Enqueued.Add(message);
			return Task.CompletedTask;
		}
	}

	[Fact]
	public async Task A_valid_message_is_trimmed_queued_and_redirects()
	{
		RecordingQueue queue = new();
		SendMessage.Handler handler = new(queue);

		var (result, validation) = await handler.HandleAsync(
			new SendMessage.Command("  Anna Huber  ", " anna@example.at ", "  Wir wollen wandern.  ", " +43 660 1234567 "),
			TestContext.Current.CancellationToken);

		Assert.Null(validation);
		Assert.Equal("/nachricht-gesendet", result!.RedirectLocation);
		SendMessage.NewMessage queued = Assert.Single(queue.Enqueued);
		Assert.True(Guid.TryParse(queued.Id, out _));
		Assert.Equal("Anna Huber", queued.Name);
		Assert.Equal("anna@example.at", queued.Email);
		Assert.Equal("Wir wollen wandern.", queued.Message);
		Assert.Equal("+43 660 1234567", queued.Phone);
	}

	[Fact]
	public async Task A_message_without_a_phone_number_is_queued_with_null()
	{
		RecordingQueue queue = new();

		await new SendMessage.Handler(queue).HandleAsync(
			new SendMessage.Command("Anna", "anna@example.at", "Wir wollen wandern.", ""),
			TestContext.Current.CancellationToken);

		Assert.Null(Assert.Single(queue.Enqueued).Phone);
	}

	[Fact]
	public async Task Every_message_gets_its_own_id()
	{
		RecordingQueue queue = new();
		SendMessage.Handler handler = new(queue);

		await handler.HandleAsync(new SendMessage.Command("Anna", "anna@example.at", "Hallo", ""), TestContext.Current.CancellationToken);
		await handler.HandleAsync(new SendMessage.Command("Anna", "anna@example.at", "Hallo", ""), TestContext.Current.CancellationToken);

		Assert.Equal(2, queue.Enqueued.Select(m => m.Id).Distinct().Count());
	}

	[Fact]
	public async Task Missing_fields_are_reported_together_and_nothing_is_queued()
	{
		RecordingQueue queue = new();

		var (result, validation) = await new SendMessage.Handler(queue).HandleAsync(
			new SendMessage.Command("", "   ", "", "+43 660 1234567"),
			TestContext.Current.CancellationToken);

		Assert.Null(result);
		Assert.NotNull(validation);
		Assert.Equal(["Name", "Email", "Message"], validation.Errors);
		Assert.Equal("Name, Email, Message are required fields and must be provided.", validation.Detail);
		Assert.Empty(queue.Enqueued);
	}

	[Fact]
	public async Task Oversized_fields_are_reported_together_and_nothing_is_queued()
	{
		RecordingQueue queue = new();

		var (result, validation) = await new SendMessage.Handler(queue).HandleAsync(
			new SendMessage.Command(new string('n', 101), new string('e', 255), new string('m', 2001), new string('p', 31)),
			TestContext.Current.CancellationToken);

		Assert.Null(result);
		Assert.NotNull(validation);
		Assert.Equal(
			"Name exceeds 100 characters. Email exceeds 254 characters. Phone exceeds 30 characters. Message exceeds 2000 characters.",
			validation.Detail);
		Assert.Empty(queue.Enqueued);
	}

	[Fact]
	public async Task A_failing_queue_is_not_hidden_from_the_visitor()
	{
		SendMessage.Handler handler = new(new RecordingQueue { Throws = true });

		// Without the queue the message would be lost, so the form must fail instead of redirecting to "sent".
		await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(
			new SendMessage.Command("Anna", "anna@example.at", "Hallo", ""),
			TestContext.Current.CancellationToken));
	}
}
