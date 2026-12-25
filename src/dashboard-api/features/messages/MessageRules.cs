using dashboard_api.shared.entities;

namespace DashboardApi.Features.Messages;

/// <summary>Was „ungelesen“ und „alt“ für eine Nachricht heißt.</summary>
public static class MessageRules
{
	/// <summary>Sechs Monate.</summary>
	public static readonly TimeSpan OldAge = TimeSpan.FromDays(30 * 6);

	/// <summary>Spam zählt nie als ungelesen: er löst auch keine Mitteilung aus.</summary>
	public static bool IsUnread(MessageEntity message) => !message.IsSpam && !message.IsRead;

	/// <summary>Eine Nachricht ohne Timestamp ist nie alt.</summary>
	public static bool IsOlderThan(MessageEntity message, TimeSpan age, DateTimeOffset now)
		=> message.Timestamp < now - age;
}
