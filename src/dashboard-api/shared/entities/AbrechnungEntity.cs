using Azure;
using Azure.Data.Tables;

namespace dashboard_api.shared.entities;

public sealed class AbrechnungEntity : ITableEntity
{
	/// <summary>"einnahme", "ausgabe", "bareinlage" oder "barentnahme".</summary>
	public required string Art { get; set; }
	public DateTimeOffset Datum { get; set; }
	public required string Bezeichnung { get; set; }
	public string? Kategorie { get; set; }
	/// <summary>Käufer bei Einnahmen, verpflichtende zugeordnete Person bei Kassenbewegungen.</summary>
	public string? Person { get; set; }
	/// <summary>
	/// Gegenseitige Verknüpfung: Einnahme/Ausgabe zeigt auf ihre Kassenbewegung; diese zeigt zurück,
	/// bei einer Sammelverknüpfung auf mehrere Ids, durch ';' getrennt.
	/// </summary>
	public string? GegenbuchungId { get; set; }
	/// <summary>Privat zahlende/entnehmende Person der Einnahme oder Ausgabe; Käufer bleibt separat.</summary>
	public string? PrivatPerson { get; set; }
	/// <summary>Nur Verknüpfungsanker für einen Gutschein; keine zusätzliche Einnahme.</summary>
	public string? GutscheinNummer { get; set; }
	public double Anzahl { get; set; } = 1;
	public double Einzelpreis { get; set; }
	public double Betrag { get; set; }
	public bool Bezahlt { get; set; } = true;

	/// <summary>Alpaka-RowKeys, durch ';' getrennt — leer bedeutet kein Tierbezug.</summary>
	public string AlpakaIds { get; set; } = string.Empty;

	/// <summary>Freie Notiz, z. B. die früheren Ereignis-Kommentare.</summary>
	public string? Notiz { get; set; }

	public string PartitionKey { get; set; } = "AbrechnungPartition";
	public string RowKey { get; set; } = Guid.NewGuid().ToString();
	public DateTimeOffset? Timestamp { get; set; }
	public ETag ETag { get; set; }

	public AbrechnungEntity Kopie() => (AbrechnungEntity)MemberwiseClone();
}
