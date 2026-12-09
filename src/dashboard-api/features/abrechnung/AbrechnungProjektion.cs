using System.Globalization;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Abrechnung;

/// <summary>
/// Die eine Projektion aller Abrechnungs-Quellen, die der HTTP-Handler und
/// das Dashboard teilen. "Id" ist nur für Quelle "buchung" eine echte
/// Tabellen-Id; Gutschein- und Ereignis-Zeilen sind abgeleitet und tragen
/// ein Präfix ("g:…", "e:…"), damit sie nicht mit Editier-Aufrufen verwechselt werden.
/// </summary>
public sealed record EintragResult(
	string Id,
	string Quelle,
	string Art,
	string Datum,
	string Bezeichnung,
	string? Kategorie,
	string? Person,
	double Anzahl,
	double Einzelpreis,
	double Betrag,
	string? Zahlart,
	bool Bezahlt);

public static class AbrechnungProjektion
{
	internal static EintragResult VonBuchung(AbrechnungEntity entity) => new(
		entity.RowKey,
		"buchung",
		entity.Art,
		entity.Datum.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
		entity.Bezeichnung,
		entity.Kategorie,
		entity.Person,
		entity.Anzahl,
		entity.Einzelpreis,
		entity.Betrag,
		entity.Zahlart,
		entity.Bezahlt);

	internal static EintragResult VonGutschein(string gutscheinnummer, DateTimeOffset kaufdatum, double betrag, string? verkauftAn) => new(
		$"g:{gutscheinnummer}",
		"gutschein",
		"einnahme",
		kaufdatum.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
		"Gutschein",
		null,
		verkauftAn,
		1,
		betrag,
		betrag,
		null,
		true);

	internal static EintragResult VonEreignis(string sharedEventId, string eventType, string? kommentar, DateTimeOffset eventDate, double cost) => new(
		$"e:{sharedEventId}",
		"ereignis",
		"ausgabe",
		eventDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
		string.IsNullOrWhiteSpace(kommentar) ? eventType : kommentar,
		eventType,
		null,
		1,
		cost,
		cost,
		null,
		true);
}
