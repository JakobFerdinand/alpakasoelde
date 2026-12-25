using Azure;
using Azure.Data.Tables;

namespace dashboard_api.shared.entities;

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

	public DateTimeOffset? Timestamp { get; set; }
	public ETag ETag { get; set; }
	public string PartitionKey { get; set; } = "ContactPartition";
	public string RowKey { get; set; } = Guid.NewGuid().ToString();
}
