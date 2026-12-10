using DashboardApi.Features.Gutscheine;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Produkte;

/// <summary>Ein Produkt, wie ihn Add und Update annehmen.</summary>
public sealed record ProduktCommand(string Name, double? Preis, string? SortimentAus);

/// <summary>Ein Produkt, wie ihn das Dashboard im Anfrageinhalt von Add und Update schickt.</summary>
public sealed record ProduktRequest
{
	public string? Name { get; init; }
	public double? Preis { get; init; }
	public string? SortimentAus { get; init; }

	public ProduktCommand ToCommand() => new(Name ?? string.Empty, Preis, SortimentAus);
}

/// <summary>Geteilte Validierung von Add und Update.</summary>
public static class ProduktValidierung
{
	/// <summary>Baut aus dem Command eine fertige Entity oder einen deutschen Fehler.</summary>
	/// <remarks>PartitionKey und RowKey setzt der Aufrufer (Add: neu, Update: vom Bestand).</remarks>
	public static (ProduktEntity? Entity, string? Fehler) Erstelle(ProduktCommand command)
	{
		string name = command.Name?.Trim() ?? string.Empty;
		if (name.Length == 0)
		{
			return (null, "Der Name darf nicht leer sein.");
		}

		if (name.Length > 200)
		{
			return (null, "Der Name darf höchstens 200 Zeichen enthalten.");
		}

		if (command.Preis is null or <= 0)
		{
			return (null, "Der Preis muss größer als 0 sein.");
		}

		// Leere Angabe bedeutet "im Sortiment"; ein Datum steht für den Kalendertag,
		// ab dem das Produkt aus dem Sortiment ist.
		DateTimeOffset? sortimentAus = null;
		if (!string.IsNullOrWhiteSpace(command.SortimentAus))
		{
			if (!GutscheinDates.TryParseDate(command.SortimentAus, out DateTimeOffset datum))
			{
				return (null, "Das Datum für 'aus dem Sortiment' ist ungültig.");
			}

			sortimentAus = datum;
		}

		return (new ProduktEntity { Name = name, Preis = command.Preis.Value, SortimentAus = sortimentAus }, null);
	}

	/// <summary>Prüft auf doppelte Produktnamen (case-insensitive); <paramref name="eigeneId"/> wird beim Update ausgenommen.</summary>
	public static string? DuplikatFehler(IEnumerable<ProduktEntity> produkte, string name, string? eigeneId)
	{
		if (produkte.Any(produkt =>
				!string.Equals(produkt.RowKey, eigeneId, StringComparison.Ordinal)
				&& string.Equals(produkt.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)))
		{
			return "Ein Produkt mit diesem Namen existiert bereits.";
		}

		return null;
	}
}
