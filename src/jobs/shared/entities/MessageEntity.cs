using Azure;
using Azure.Data.Tables;

namespace jobs.shared.entities;

public sealed class MessageEntity : ITableEntity
{
	public required string Name { get; set; }
	public required string Email { get; set; }
	public string? Phone { get; set; }
	public required string Message { get; set; }
	public bool PrivacyPolicyAccepted { get; set; }
	public bool IsSpam { get; set; }
	public bool IsRead { get; set; }

	/// <summary>Vielleicht Spam: wird zugestellt, aber markiert. Ältere Zeilen haben diese drei Felder nicht.</summary>
	public bool SpamUnsicher { get; set; }

	/// <summary>gutschein, besuch, veranstaltung, sonstiges oder leer.</summary>
	public string? Anliegen { get; set; }
	public bool Dringend { get; set; }

	/// <summary>Set once every device got the push, so a retry of the queue message does not push again.</summary>
	public bool PushSent { get; set; }

	/// <summary>Set once the email went out, so a retry (after a failed push) does not email again.</summary>
	public bool EmailSent { get; set; }

	/// <summary>Eingang der Anfrage, einmal beim Anlegen geschrieben; den Timestamp setzt Azure Table bei jedem Schreiben neu.</summary>
	public DateTimeOffset? ReceivedAt { get; set; }

	public DateTimeOffset? Timestamp { get; set; }
	public ETag ETag { get; set; }
	public string PartitionKey { get; set; } = "ContactPartition";
	public string RowKey { get; set; } = Guid.NewGuid().ToString();
}
