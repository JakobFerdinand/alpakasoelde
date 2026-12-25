using DashboardApi.Features.Messages;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests;

public sealed class MessageReadTests
{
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
	public async Task Setting_the_read_state_changes_that_message()
	{
		InMemoryMessageStore store = new(Message("m-1", isRead: true));
		SetMessageRead.Handler handler = new(store);

		bool found = await handler.HandleAsync(new SetMessageRead.Command("m-1", false), TestContext.Current.CancellationToken);

		Assert.True(found);
		Assert.False(Assert.Single(await store.GetAllAsync(TestContext.Current.CancellationToken)).IsRead);
	}

	[Fact]
	public async Task Setting_the_read_state_of_a_missing_message_reports_not_found()
	{
		SetMessageRead.Handler handler = new(new InMemoryMessageStore());

		Assert.False(await handler.HandleAsync(new SetMessageRead.Command("weg", true), TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task Marking_all_as_read_changes_the_unread_messages_but_not_spam()
	{
		InMemoryMessageStore store = new(
			Message("neu-1"),
			Message("neu-2"),
			Message("gelesen", isRead: true),
			Message("spam", isSpam: true));
		MarkAllMessagesRead.Handler handler = new(store);

		MarkAllMessagesRead.Result result = await handler.HandleAsync(TestContext.Current.CancellationToken);

		Assert.Equal(2, result.Count);
		IReadOnlyList<MessageEntity> messages = await store.GetAllAsync(TestContext.Current.CancellationToken);
		Assert.Equal(["gelesen", "neu-1", "neu-2"], messages.Where(m => m.IsRead).Select(m => m.RowKey));
		// Nur was sich ändert, wird geschrieben und gezählt.
		Assert.Equal(0, (await handler.HandleAsync(TestContext.Current.CancellationToken)).Count);
	}
}
