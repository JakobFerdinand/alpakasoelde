using Azure;
using Azure.Data.Tables;

namespace dashboard_api.shared.entities;

public sealed class ProduktEntity : ITableEntity
{
	/// <summary>Die eine Partition aller Produkte.</summary>
	public const string ProduktePartition = "ProduktePartition";

	public required string Name { get; set; }
	public double Preis { get; set; }

	/// <summary>Der Tag, ab dem das Produkt aus dem Sortiment ist; null bedeutet im Sortiment.</summary>
	public DateTimeOffset? SortimentAus { get; set; }

	public string PartitionKey { get; set; } = ProduktePartition;
	public string RowKey { get; set; } = Guid.NewGuid().ToString();
	public DateTimeOffset? Timestamp { get; set; }
	public ETag ETag { get; set; }
}
