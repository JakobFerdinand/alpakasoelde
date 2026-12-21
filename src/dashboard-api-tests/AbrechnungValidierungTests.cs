using DashboardApi.Features.Abrechnung;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests;

public sealed class AbrechnungValidierungTests
{
	private static readonly string[] Personen = [TestPersonen.Eins, TestPersonen.Zwei];

	private static BuchungsCommand Einnahme(double? anzahl = 1, double? einzelpreis = 10)
		=> new("einnahme", "2026-01-05", "Wolle", null, null, anzahl, einzelpreis, null, null, null, null);

	private static BuchungsCommand Ausgabe(double? betrag, string? kategorie = "Futter", List<string>? alpakaIds = null)
		=> new("ausgabe", "2026-01-05", "Heu", kategorie, null, null, null, betrag, null, alpakaIds, null);

	private static BuchungsCommand Kasse(string? person, double? betrag = 50, string art = "bareinlage")
		=> new(art, "2026-01-05", "Kasse", null, person, null, null, betrag, null, null, null);

	[Theory]
	[InlineData(3, 15, 45)]
	[InlineData(3, 0.1, 0.3)]
	[InlineData(0.333, 3, 1)]
	public void Der_Betrag_einer_Einnahme_wird_auf_Cent_gerundet(double anzahl, double einzelpreis, double erwartet)
	{
		var (entity, fehler) = AbrechnungValidierung.Erstelle(Einnahme(anzahl, einzelpreis), Personen);

		Assert.Null(fehler);
		Assert.Equal(erwartet, entity!.Betrag);
	}

	public static TheoryData<BuchungsCommand, string> Verstoesse => new()
	{
		{ Einnahme(anzahl: 0), "einnahmeAnzahl" },
		{ Einnahme(einzelpreis: 0), "einnahmeEinzelpreis" },
		{ Einnahme(einzelpreis: null), "einnahmeEinzelpreis" },
		{ Kasse(TestPersonen.Eins, betrag: 0), "kassenBetrag" },
		{ Kasse(TestPersonen.Zwei, betrag: null, art: "barentnahme"), "kassenBetrag" },
		{ Kasse(null), "kassenPerson" },
		{ Kasse("Andere Person"), "kassenPerson" },
		{ Ausgabe(-1), "ausgabeBetrag" },
		{ Ausgabe(null), "ausgabeBetrag" },
		{ Ausgabe(0), "ausgabeEreignis" },
		{ Ausgabe(12, kategorie: " "), "ausgabeKategorie" },
	};

	[Theory]
	[MemberData(nameof(Verstoesse))]
	public void Ein_Verstoss_liefert_den_Wortlaut_des_Regelkatalogs(BuchungsCommand command, string regel)
	{
		var (entity, fehler) = AbrechnungValidierung.Erstelle(command, Personen);

		Assert.Null(entity);
		Assert.Equal(BuchungsRegeln.Meldung(regel), fehler);
	}

	[Fact]
	public void Betrag_0_mit_Alpaka_ist_ein_Ereignis_ohne_Kategorie()
	{
		var (entity, fehler) = AbrechnungValidierung.Erstelle(Ausgabe(0, kategorie: null, alpakaIds: ["a1"]), Personen);

		Assert.Null(fehler);
		Assert.Equal(0, entity!.Betrag);
		Assert.Null(entity.Kategorie);
	}

	[Theory]
	[InlineData("Person Eins")]
	[InlineData(" Person Zwei ")]
	public void Kassenbewegungen_nehmen_jede_Person_des_Katalogs_an(string person)
	{
		var (entity, fehler) = AbrechnungValidierung.Erstelle(Kasse(person), Personen);

		Assert.Null(fehler);
		Assert.Contains(entity!.Person, Personen);
	}

	[Theory]
	[InlineData("bareinlage", null)]
	[InlineData("barentnahme", " ")]
	[InlineData("einnahme", null)]
	public void Altbestand_ohne_Person_gehoert_nur_bei_Kassenbewegungen_der_ersten_Person(string art, string? person)
	{
		string? erwartet = art == "einnahme" ? person : Personen[0];
		Assert.Equal(erwartet, KassenPersonen.FuerBestand(Personen, art, person));
	}

	[Fact]
	public void Der_Katalog_nennt_die_Regeln()
	{
		Assert.All(BuchungsRegeln.Regeln, regel => Assert.False(string.IsNullOrWhiteSpace(BuchungsRegeln.Meldung(regel))));
	}
}
