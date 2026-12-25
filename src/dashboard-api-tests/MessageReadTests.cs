using DashboardApi.Features.Messages;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests;

public sealed class MessageReadTests
{
	private sealed class InMemoryMessageStore(params MessageEntity[] seed) : GetMessages.IReadStore
	{
		public Task<IReadOnlyList<MessageEntity>> GetAllAsync(CancellationToken cancellationToken)
			=> Task.FromResult<IReadOnlyList<MessageEntity>>(seed);
	}

	private sealed class RecordingReadStore(bool exists = true) : SetMessageRead.IStore
	{
		public List<(string RowKey, bool Read)> Calls { get; } = [];

		public Task<bool> SetReadAsync(string rowKey, bool read, CancellationToken cancellationToken)
		{
			Calls.Add((rowKey, read));
			return Task.FromResult(exists);
		}
	}

	private sealed class CountingMarkAllStore(int count) : MarkAllMessagesRead.IStore
	{
		public Task<int> MarkAllReadAsync(CancellationToken cancellationToken) => Task.FromResult(count);
	}

	private static MessageEntity Message(string rowKey, bool isSpam = false, bool isRead = false) => new()
	{
		Name = "Anna",
		Email = "anna@example.at",
		Message = "Wir wollen wandern.",
		RowKey = rowKey,
		IsSpam = isSpam,
		IsRead = isRead,
		Timestamp = new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero),
	};

	[Fact]
	public async Task Unread_count_ignores_spam_and_read_messages()
	{
		GetUnreadMessageCount.Handler handler = new(new InMemoryMessageStore(
			Message("neu-1"),
			Message("neu-2"),
			Message("gelesen", isRead: true),
			Message("spam", isSpam: true)));

		GetUnreadMessageCount.Result result = await handler.HandleAsync(TestContext.Current.CancellationToken);

		Assert.Equal(2, result.Count);
	}

	[Fact]
	public async Task The_message_list_carries_the_read_state()
	{
		GetMessages.Handler handler = new(new InMemoryMessageStore(Message("neu"), Message("gelesen", isRead: true)));

		IReadOnlyList<GetMessages.DashboardMessage> messages = await handler.HandleAsync(new GetMessages.Query(), TestContext.Current.CancellationToken);

		Assert.False(messages.Single(m => m.Id == "neu").IsRead);
		Assert.True(messages.Single(m => m.Id == "gelesen").IsRead);
	}

	[Fact]
	public async Task The_message_list_carries_the_classification_and_old_rows_have_none()
	{
		MessageEntity unsicher = Message("unsicher");
		unsicher.SpamUnsicher = true;
		unsicher.Anliegen = "besuch";
		unsicher.Dringend = true;
		GetMessages.Handler handler = new(new InMemoryMessageStore(unsicher, Message("alt")));

		IReadOnlyList<GetMessages.DashboardMessage> messages = await handler.HandleAsync(new GetMessages.Query(), TestContext.Current.CancellationToken);

		GetMessages.DashboardMessage markiert = messages.Single(m => m.Id == "unsicher");
		Assert.True(markiert.SpamUnsicher);
		Assert.Equal("besuch", markiert.Anliegen);
		Assert.True(markiert.Dringend);
		GetMessages.DashboardMessage alt = messages.Single(m => m.Id == "alt");
		Assert.False(alt.SpamUnsicher);
		Assert.Null(alt.Anliegen);
		Assert.False(alt.Dringend);
	}

	[Fact]
	public async Task Setting_the_read_state_passes_it_to_the_store()
	{
		RecordingReadStore store = new();
		SetMessageRead.Handler handler = new(store);

		bool found = await handler.HandleAsync(new SetMessageRead.Command("m-1", false), TestContext.Current.CancellationToken);

		Assert.True(found);
		Assert.Equal(("m-1", false), Assert.Single(store.Calls));
	}

	[Fact]
	public async Task Setting_the_read_state_of_a_missing_message_reports_not_found()
	{
		SetMessageRead.Handler handler = new(new RecordingReadStore(exists: false));

		Assert.False(await handler.HandleAsync(new SetMessageRead.Command("weg", true), TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task Marking_all_as_read_returns_the_number_of_changed_messages()
	{
		MarkAllMessagesRead.Handler handler = new(new CountingMarkAllStore(4));

		MarkAllMessagesRead.Result result = await handler.HandleAsync(TestContext.Current.CancellationToken);

		Assert.Equal(4, result.Count);
	}
}
