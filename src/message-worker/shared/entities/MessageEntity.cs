using Azure;
using Azure.Data.Tables;

namespace message_worker.shared.entities;

public sealed class MessageEntity : ITableEntity
{
	public required string Name { get; set; }
	public required string Email { get; set; }
	public string? Phone { get; set; }
	public required string Message { get; set; }
	public bool PrivacyPolicyAccepted { get; set; }
	public bool IsSpam { get; set; }
	public bool IsRead { get; set; }

	/// <summary>Set once the push went out, so a retry of the queue message (after a failed email) does not push twice.</summary>
	public bool PushSent { get; set; }

	public DateTimeOffset? Timestamp { get; set; }
	public ETag ETag { get; set; }
	public string PartitionKey { get; set; } = "ContactPartition";
	public string RowKey { get; set; } = Guid.NewGuid().ToString();
}
