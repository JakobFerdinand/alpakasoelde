using Azure;
using Azure.Data.Tables;

namespace message_worker.shared.entities;

public sealed class PushAboEntity : ITableEntity
{
	public required string Endpoint { get; set; }
	public required string P256dh { get; set; }
	public required string Auth { get; set; }

	public DateTimeOffset? Timestamp { get; set; }
	public ETag ETag { get; set; }
	public string PartitionKey { get; set; } = "PushPartition";
	public required string RowKey { get; set; }
}
