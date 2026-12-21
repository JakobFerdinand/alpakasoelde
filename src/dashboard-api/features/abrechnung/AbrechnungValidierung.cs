using System.Globalization;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Abrechnung;

/// <summary>
/// Ein Abrechnungs-Buchungssatz, wie ihn Add und Update annehmen. Für eine
/// Einnahme wird der Betrag aus Anzahl × Einzelpreis gerechnet, für eine
/// Ausgabe wird Anzahl/Einzelpreis ignoriert und der Betrag direkt gesetzt.
/// Eine Ausgabe mit Tierbezug (AlpakaIds) ist ein Ereignis; mit Betrag 0 ist
/// sie ein reines Ereignis ohne Kosten. Bareinlagen und Barentnahmen sind
/// reine Kassenbewegungen mit festem Betrag und Person, ohne Kategorie und Tierbezug.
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
	bool? Bezahlt,
	List<string>? AlpakaIds,
	string? Notiz,
	KassenVerknuepfungCommand? KassenVerknuepfung = null);

/// <summary>Null erhält eine bestehende Verbindung. Loesen trennt sie, ohne Geldbuchungen zu löschen.</summary>
public sealed record KassenVerknuepfungCommand(string? Person = null, string? BuchungId = null, bool Loesen = false);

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
	public List<string>? AlpakaIds { get; init; }
	public string? Notiz { get; init; }
	public KassenVerknuepfungCommand? KassenVerknuepfung { get; init; }

	public BuchungsCommand ToCommand() => new(
		Art ?? string.Empty,
		Datum ?? string.Empty,
		Bezeichnung ?? string.Empty,
		Kategorie,
		Person,
		Anzahl,
		Einzelpreis,
		Betrag,
		Bezahlt,
		AlpakaIds,
		Notiz,
		KassenVerknuepfung);
}

/// <summary>Geteilte Validierung von Add und Update.</summary>
public static class AbrechnungValidierung
{
	public const string ArtEinnahme = "einnahme";
	public const string ArtAusgabe = "ausgabe";
	public const string ArtBareinlage = "bareinlage";
	public const string ArtBarentnahme = "barentnahme";

	/// <summary>Baut aus dem Command eine fertige Entity oder einen deutschen Fehler.</summary>
	/// <remarks>PartitionKey und RowKey setzt der Aufrufer (Add: neu, Update: vom Bestand).</remarks>
	public static (AbrechnungEntity? Entity, string? Fehler) Erstelle(BuchungsCommand command, IReadOnlyList<string> personen)
	{
		string art = command.Art?.Trim().ToLowerInvariant() ?? string.Empty;
		if (art is not (ArtEinnahme or ArtAusgabe or ArtBareinlage or ArtBarentnahme))
		{
			return (null, "Die Buchungsart muss 'einnahme', 'ausgabe', 'bareinlage' oder 'barentnahme' sein.");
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

		// Tierbezug: getrimmt, ohne Leerzeichen-Einträge, ohne Duplikate.
		List<string> alpakaIds = [.. (command.AlpakaIds ?? [])
			.Where(id => !string.IsNullOrWhiteSpace(id))
			.Select(id => id.Trim())
			.Distinct(StringComparer.OrdinalIgnoreCase)];

		string? notiz = string.IsNullOrWhiteSpace(command.Notiz) ? null : command.Notiz.Trim();
		if (notiz is { Length: > 1000 })
		{
			return (null, "Die Notiz darf maximal 1000 Zeichen enthalten.");
		}

		AbrechnungEntity entity = new()
		{
			Art = art,
			Datum = datum,
			Bezeichnung = bezeichnung,
			AlpakaIds = string.Join(';', alpakaIds),
			Notiz = notiz,
		};

		if (art == ArtEinnahme)
		{
			if (alpakaIds.Count > 0)
			{
				return (null, "Einnahmen können keinem Alpaka zugeordnet werden.");
			}

			double anzahl = command.Anzahl ?? 1;
			if (anzahl <= 0)
			{
				return (null, BuchungsRegeln.Meldung("einnahmeAnzahl"));
			}

			if (command.Einzelpreis is null or <= 0)
			{
				return (null, BuchungsRegeln.Meldung("einnahmeEinzelpreis"));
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
		else if (art is ArtBareinlage or ArtBarentnahme)
		{
			// Kassenbewegungen: Bezeichnung, Betrag und Person, kein Tierbezug
			// und keine Kategorie.
			if (alpakaIds.Count > 0)
			{
				return (null, "Bareinlagen und Barentnahmen können keinem Alpaka zugeordnet werden.");
			}

			if (command.Betrag is null or <= 0)
			{
				return (null, BuchungsRegeln.Meldung("kassenBetrag"));
			}

			string? person = command.Person?.Trim();
			if (!KassenPersonen.IstGueltig(personen, person))
			{
				return (null, BuchungsRegeln.Meldung("kassenPerson"));
			}

			entity.Anzahl = 1;
			entity.Einzelpreis = command.Betrag.Value;
			entity.Betrag = command.Betrag.Value;
			entity.Kategorie = null;
			entity.Person = person;
			entity.Bezahlt = true;
		}
		else
		{
			if (command.Betrag is null or < 0)
			{
				return (null, BuchungsRegeln.Meldung("ausgabeBetrag"));
			}

			// Betrag 0 ist ein reines Ereignis ohne Kosten und braucht einen Tierbezug.
			if (command.Betrag.Value == 0 && alpakaIds.Count == 0)
			{
				return (null, BuchungsRegeln.Meldung("ausgabeEreignis"));
			}

			string kategorie = command.Kategorie?.Trim() ?? string.Empty;
			if (command.Betrag.Value > 0 && kategorie.Length == 0)
			{
				return (null, BuchungsRegeln.Meldung("ausgabeKategorie"));
			}

			if (kategorie.Length > 100)
			{
				return (null, "Die Kategorie darf höchstens 100 Zeichen enthalten.");
			}

			entity.Anzahl = 1;
			entity.Einzelpreis = command.Betrag.Value;
			entity.Betrag = command.Betrag.Value;
			entity.Kategorie = kategorie.Length == 0 ? null : kategorie;
			entity.Person = null;
			entity.Bezahlt = true;
		}

		return (entity, null);
	}
}
