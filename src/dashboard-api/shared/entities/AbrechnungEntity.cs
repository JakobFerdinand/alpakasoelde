using Azure;
using Azure.Data.Tables;

namespace dashboard_api.shared.entities;

public sealed class AbrechnungEntity : ITableEntity
{
	/// <summary>"einnahme" oder "ausgabe".</summary>
	public required string Art { get; set; }
	public DateTimeOffset Datum { get; set; }
	public required string Bezeichnung { get; set; }
	public string? Kategorie { get; set; }
	public string? Person { get; set; }
	public double Anzahl { get; set; } = 1;
	public double Einzelpreis { get; set; }
	public double Betrag { get; set; }
	public string? Zahlart { get; set; }
	public bool Bezahlt { get; set; } = true;

	public string PartitionKey { get; set; } = "AbrechnungPartition";
	public string RowKey { get; set; } = Guid.NewGuid().ToString();
	public DateTimeOffset? Timestamp { get; set; }
	public ETag ETag { get; set; }
}
