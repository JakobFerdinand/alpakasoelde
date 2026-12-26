using dashboard_api.shared.entities;

namespace DashboardApi.Features.Messages;

/// <summary>Was „eingegangen“, „ungelesen“ und „alt“ für eine Nachricht heißt.</summary>
public static class MessageRules
{
	/// <summary>Sechs Monate.</summary>
	public static readonly TimeSpan OldAge = TimeSpan.FromDays(30 * 6);

	/// <summary>
	/// Eingang der Nachricht. Der Timestamp ersetzt ihn nur bei alten Zeilen ohne <c>ReceivedAt</c>: Azure Table
	/// setzt ihn bei jedem Schreiben neu.
	/// </summary>
	public static DateTimeOffset? ReceivedAt(MessageEntity message) => message.ReceivedAt ?? message.Timestamp;

	/// <summary>Spam zählt nie als ungelesen: er löst auch keine Mitteilung aus.</summary>
	public static bool IsUnread(MessageEntity message) => !message.IsSpam && !message.IsRead;

	/// <summary>Eine Nachricht ohne Eingangsdatum ist nie alt.</summary>
	public static bool IsOlderThan(MessageEntity message, TimeSpan age, DateTimeOffset now)
		=> ReceivedAt(message) < now - age;
}
