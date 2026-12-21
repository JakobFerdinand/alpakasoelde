namespace DashboardApi.Features.Abrechnung;

/// <summary>
/// Die Personen einer Kassenbewegung. Ihre Namen stehen nur in der Tabelle <c>personen</c>
/// und kommen als Liste (in fester Reihenfolge) von dort; im Code kommt kein Name vor.
/// </summary>
public static class KassenPersonen
{
	public static string AuswahlFehler => BuchungsRegeln.Meldung("kassenPerson");

	public static bool IstGueltig(IReadOnlyList<string> personen, string? person) => person is not null && personen.Contains(person);

	/// <summary>Alte Kassenbewegungen ohne Person gehören der ersten Person; neue Buchungen verlangen eine Auswahl.</summary>
	public static string? FuerBestand(IReadOnlyList<string> personen, string art, string? person) =>
		(art is AbrechnungValidierung.ArtBareinlage or AbrechnungValidierung.ArtBarentnahme) && string.IsNullOrWhiteSpace(person)
			? personen.FirstOrDefault()
			: person;
}
