namespace DashboardApi.Features.Abrechnung;

public static class KassenPersonen
{
	public static readonly string Marlene = BuchungsRegeln.Personen[0];
	public static readonly string Jakob = BuchungsRegeln.Personen[1];
	public static string AuswahlFehler => BuchungsRegeln.Meldung("kassenPerson");

	public static bool IstGueltig(string? person) => person is not null && BuchungsRegeln.Personen.Contains(person);

	/// <summary>Alte Kassenbewegungen ohne Person gehören Marlene; neue Buchungen verlangen eine Auswahl.</summary>
	public static string? FuerBestand(string art, string? person) =>
		(art is AbrechnungValidierung.ArtBareinlage or AbrechnungValidierung.ArtBarentnahme) && string.IsNullOrWhiteSpace(person)
			? Marlene
			: person;
}
