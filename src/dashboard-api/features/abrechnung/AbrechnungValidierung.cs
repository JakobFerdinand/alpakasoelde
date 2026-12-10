using System.Globalization;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Abrechnung;

/// <summary>
/// Ein Abrechnungs-Buchungssatz, wie ihn Add und Update annehmen. Für eine
/// Einnahme wird der Betrag aus Anzahl × Einzelpreis gerechnet, für eine
/// Ausgabe wird Anzahl/Einzelpreis ignoriert und der Betrag direkt gesetzt.
/// </summary>
public sealed record BuchungsCommand(
	string Art,
	string Datum,
	string Bezeichnung,
	string? Kategorie,
	string? Person,
	double? Anzahl,
	double? Einzelpreis,
	double? Betrag,
	bool? Bezahlt);

/// <summary>Eine Buchung, wie sie das Dashboard im Anfrageinhalt von Add und Update schickt.</summary>
public sealed record BuchungsRequest
{
	public string? Art { get; init; }
	public string? Datum { get; init; }
	public string? Bezeichnung { get; init; }
	public string? Kategorie { get; init; }
	public string? Person { get; init; }
	public double? Anzahl { get; init; }
	public double? Einzelpreis { get; init; }
	public double? Betrag { get; init; }
	public bool? Bezahlt { get; init; }

	public BuchungsCommand ToCommand() => new(
		Art ?? string.Empty,
		Datum ?? string.Empty,
		Bezeichnung ?? string.Empty,
		Kategorie,
		Person,
		Anzahl,
		Einzelpreis,
		Betrag,
		Bezahlt);
}

/// <summary>Geteilte Validierung von Add und Update.</summary>
public static class AbrechnungValidierung
{
	public const string ArtEinnahme = "einnahme";
	public const string ArtAusgabe = "ausgabe";

	/// <summary>Baut aus dem Command eine fertige Entity oder einen deutschen Fehler.</summary>
	/// <remarks>PartitionKey und RowKey setzt der Aufrufer (Add: neu, Update: vom Bestand).</remarks>
	public static (AbrechnungEntity? Entity, string? Fehler) Erstelle(BuchungsCommand command)
	{
		string art = command.Art?.Trim().ToLowerInvariant() ?? string.Empty;
		if (art is not (ArtEinnahme or ArtAusgabe))
		{
			return (null, "Die Buchungsart muss 'einnahme' oder 'ausgabe' sein.");
		}

		if (!Gutscheine.GutscheinDates.TryParseDate(command.Datum, out DateTimeOffset datum))
		{
			return (null, "Das Datum ist ungültig.");
		}

		string bezeichnung = command.Bezeichnung?.Trim() ?? string.Empty;
		if (bezeichnung.Length == 0)
		{
			return (null, "Die Bezeichnung darf nicht leer sein.");
		}

		if (bezeichnung.Length > 200)
		{
			return (null, "Die Bezeichnung darf höchstens 200 Zeichen enthalten.");
		}

		AbrechnungEntity entity = new()
		{
			Art = art,
			Datum = datum,
			Bezeichnung = bezeichnung,
		};

		if (art == ArtEinnahme)
		{
			double anzahl = command.Anzahl ?? 1;
			if (anzahl <= 0)
			{
				return (null, "Die Anzahl muss größer als 0 sein.");
			}

			if (command.Einzelpreis is null or <= 0)
			{
				return (null, "Der Einzelpreis muss größer als 0 sein.");
			}

			string? person = string.IsNullOrWhiteSpace(command.Person)
				? null
				: command.Person.Trim();
			if (person is not null && person.Length > 200)
			{
				return (null, "Der Name des Käufers darf höchstens 200 Zeichen enthalten.");
			}

			entity.Anzahl = anzahl;
			entity.Einzelpreis = command.Einzelpreis.Value;
			entity.Betrag = Math.Round(anzahl * command.Einzelpreis.Value, 2);
			entity.Person = person;
			entity.Kategorie = null;
			entity.Bezahlt = command.Bezahlt ?? true;
		}
		else
		{
			if (command.Betrag is null or <= 0)
			{
				return (null, "Der Betrag muss größer als 0 sein.");
			}

			string kategorie = command.Kategorie?.Trim() ?? string.Empty;
			if (kategorie.Length == 0)
			{
				return (null, "Die Kategorie darf nicht leer sein.");
			}

			if (kategorie.Length > 100)
			{
				return (null, "Die Kategorie darf höchstens 100 Zeichen enthalten.");
			}

			entity.Anzahl = 1;
			entity.Einzelpreis = command.Betrag.Value;
			entity.Betrag = command.Betrag.Value;
			entity.Kategorie = kategorie;
			entity.Person = null;
			entity.Bezahlt = true;
		}

		return (entity, null);
	}
}
