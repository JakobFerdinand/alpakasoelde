using DashboardApi.Features.Messages;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;
using Microsoft.Extensions.Logging.Abstractions;

namespace DashboardApi.Tests;

public sealed class MessageHandlerTests
{
	private static MessageEntity Message(string rowKey, DateTimeOffset? timestamp, string? phone = null) => new()
	{
		Name = "Anna",
		Email = "anna@example.at",
		Phone = phone,
		Message = "Wir wollen wandern.",
		Timestamp = timestamp,
		RowKey = rowKey
	};

	private static DateTimeOffset Day(int day) => new(2025, 6, day, 0, 0, 0, TimeSpan.Zero);

	[Fact]
	public async Task Messages_come_back_newest_first_with_a_missing_phone_as_an_empty_string()
	{
		GetMessages.Handler handler = new(new InMemoryMessageStore(
			Message("m-2", Day(2), phone: "+43 660 1234567"),
			Message("m-3", Day(3)),
			Message("m-1", Day(1))));

		IReadOnlyList<GetMessages.DashboardMessage> messages = await handler.HandleAsync(new GetMessages.Query(), TestContext.Current.CancellationToken);

		Assert.Equal(["m-3", "m-2", "m-1"], messages.Select(m => m.Id));
		Assert.Equal(string.Empty, messages[0].Phone);
		Assert.Equal("+43 660 1234567", messages[1].Phone);
	}

	[Fact]
	public async Task A_message_without_a_timestamp_sorts_last_instead_of_throwing()
	{
		GetMessages.Handler handler = new(new InMemoryMessageStore(
			Message("m-ohne", timestamp: null),
			Message("m-1", Day(1))));

		IReadOnlyList<GetMessages.DashboardMessage> messages = await handler.HandleAsync(new GetMessages.Query(), TestContext.Current.CancellationToken);

		Assert.Equal(["m-1", "m-ohne"], messages.Select(m => m.Id));
	}

	[Fact]
	public async Task A_message_is_dated_and_sorted_by_when_it_was_received_not_by_its_last_write()
	{
		MessageEntity rewritten = Message("m-alt", Day(9));
		rewritten.ReceivedAt = Day(1);
		GetMessages.Handler handler = new(new InMemoryMessageStore(rewritten, Message("m-neu", Day(2))));

		IReadOnlyList<GetMessages.DashboardMessage> messages = await handler.HandleAsync(new GetMessages.Query(), TestContext.Current.CancellationToken);

		Assert.Equal(["m-neu", "m-alt"], messages.Select(m => m.Id));
		Assert.Equal(Day(1), messages[1].Timestamp);
	}

	[Fact]
	public async Task Marking_all_read_leaves_the_dates_and_the_old_count_alone()
	{
		InMemoryMessageStore store = new(Message("m-1", Day(1)));

		await new MarkAllMessagesRead.Handler(store).HandleAsync(TestContext.Current.CancellationToken);

		var messages = await new GetMessages.Handler(store).HandleAsync(new GetMessages.Query(), TestContext.Current.CancellationToken);
		Assert.Equal(Day(1), Assert.Single(messages).Timestamp);
		var old = await new GetOldMessageCount.Handler(store).HandleAsync(new GetOldMessageCount.Query(MessageRules.OldAge), TestContext.Current.CancellationToken);
		Assert.Equal(1, old.Count);
	}

	[Fact]
	public async Task Deleting_a_message_that_is_already_gone_reports_false_rather_than_failing()
	{
		DeleteMessage.Handler handler = new(new InMemoryMessageStore(), NullLogger<DeleteMessage.Handler>.Instance);

		Assert.False(await handler.HandleAsync(new DeleteMessage.Command("m-1"), TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task Deleting_an_existing_message_removes_only_that_one()
	{
		InMemoryMessageStore store = new(Message("m-1", Day(1)), Message("m-2", Day(2)));
		DeleteMessage.Handler handler = new(store, NullLogger<DeleteMessage.Handler>.Instance);

		Assert.True(await handler.HandleAsync(new DeleteMessage.Command("m-1"), TestContext.Current.CancellationToken));
		Assert.Equal("m-2", Assert.Single(await store.GetAllAsync(TestContext.Current.CancellationToken)).RowKey);
	}

	[Fact]
	public async Task The_old_message_count_only_counts_messages_past_the_threshold()
	{
		DateTimeOffset now = DateTimeOffset.UtcNow;
		GetOldMessageCount.Handler handler = new(new InMemoryMessageStore(
			Message("frisch", now.AddDays(-10)),
			Message("alt", now.AddDays(-200)),
			Message("aelter", now.AddDays(-400)),
			Message("ohne-zeitstempel", timestamp: null)));

		GetOldMessageCount.Result result = await handler.HandleAsync(
			new GetOldMessageCount.Query(TimeSpan.FromDays(180)),
			TestContext.Current.CancellationToken);

		Assert.Equal(2, result.Count);
	}
}
