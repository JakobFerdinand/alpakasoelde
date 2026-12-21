using System.Globalization;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Abrechnung;

/// <summary>
/// Die eine Projektion aller Abrechnungs-Quellen, die der HTTP-Handler und
/// das Dashboard teilen. "Id" ist nur für Quelle "buchung" eine echte
/// Tabellen-Id; Gutschein-Zeilen sind abgeleitet und tragen ein Präfix
/// ("g:…"), damit sie nicht mit Editier-Aufrufen verwechselt werden.
/// Ereignisse sind eigene Buchungen mit Tierbezug und nicht mehr abgeleitet.
/// </summary>
public sealed record EintragResult(
	string Id,
	string Quelle,
	string Art,
	string Datum,
	string Bezeichnung,
	string? Kategorie,
	string? Person,
	string? Notiz,
	List<string> AlpakaIds,
	double Anzahl,
	double Einzelpreis,
	double Betrag,
	bool Bezahlt,
	string? GegenbuchungId = null,
	string? PrivatPerson = null);

public static class AbrechnungProjektion
{
	/// <summary>Zerlegt die gespeicherte ';'-Liste in die Alpaka-Ids.</summary>
	internal static List<string> AlpakaIdListe(string alpakaIds) =>
		[.. alpakaIds.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

	internal static EintragResult VonBuchung(AbrechnungEntity entity, IReadOnlyList<string> personen) => new(
		entity.RowKey,
		"buchung",
		entity.Art,
		entity.Datum.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
		entity.Bezeichnung,
		entity.Kategorie,
		KassenPersonen.FuerBestand(personen, entity.Art, entity.Person),
		entity.Notiz,
		AlpakaIdListe(entity.AlpakaIds),
		entity.Anzahl,
		entity.Einzelpreis,
		entity.Betrag,
		entity.Bezahlt,
		entity.GegenbuchungId,
		entity.PrivatPerson);

	internal static EintragResult VonGutschein(string gutscheinnummer, DateTimeOffset kaufdatum, double betrag, string? verkauftAn,
		string? gegenbuchungId = null, string? privatPerson = null) => new(
		$"g:{gutscheinnummer}",
		"gutschein",
		"einnahme",
		kaufdatum.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
		"Gutschein",
		null,
		verkauftAn,
		null,
		[],
		1,
		betrag,
		betrag,
		true,
		gegenbuchungId,
		privatPerson);
}
