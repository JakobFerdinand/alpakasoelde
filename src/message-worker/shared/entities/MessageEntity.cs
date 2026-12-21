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

	/// <summary>Set once every device got the push, so a retry of the queue message does not push again.</summary>
	public bool PushSent { get; set; }

	/// <summary>Set once the email went out, so a retry (after a failed push) does not email again.</summary>
	public bool EmailSent { get; set; }

	public DateTimeOffset? Timestamp { get; set; }
	public ETag ETag { get; set; }
	public string PartitionKey { get; set; } = "ContactPartition";
	public string RowKey { get; set; } = Guid.NewGuid().ToString();
}
