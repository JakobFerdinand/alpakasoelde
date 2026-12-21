using Azure;
using Azure.Data.Tables;

namespace dashboard_api.shared.entities;

/// <summary>Eine der beiden Personen der Kasse; die Namen stehen nur in der Tabelle, nie im Code.</summary>
public sealed class PersonEntity : ITableEntity
{
	/// <summary>Die eine Partition aller Personen.</summary>
	public const string PersonenPartition = "PersonenPartition";

	public required string Name { get; set; }

	public string PartitionKey { get; set; } = PersonenPartition;

	/// <summary>"1" oder "2"; die Reihenfolge der Zeilen ist die Reihenfolge der Personen.</summary>
	public required string RowKey { get; set; }
	public DateTimeOffset? Timestamp { get; set; }
	public ETag ETag { get; set; }
}
