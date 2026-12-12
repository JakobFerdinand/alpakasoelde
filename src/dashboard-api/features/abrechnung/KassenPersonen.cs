namespace DashboardApi.Features.Abrechnung;

public static class KassenPersonen
{
	public const string Marlene = "Marlene Diermair";
	public const string Jakob = "Jakob Wegenschimmel";
	public const string AuswahlFehler = "Bitte Marlene Diermair oder Jakob Wegenschimmel als Person auswählen.";

	public static bool IstGueltig(string? person) => person is Marlene or Jakob;

	/// <summary>Alte Kassenbewegungen ohne Person gehören Marlene; neue Buchungen verlangen eine Auswahl.</summary>
	public static string? FuerBestand(string art, string? person) =>
		(art is AbrechnungValidierung.ArtBareinlage or AbrechnungValidierung.ArtBarentnahme) && string.IsNullOrWhiteSpace(person)
			? Marlene
			: person;
}
