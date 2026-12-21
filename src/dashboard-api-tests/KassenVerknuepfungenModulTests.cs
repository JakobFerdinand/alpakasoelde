using DashboardApi.Features.Abrechnung;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests;

public sealed class KassenVerknuepfungenModulTests
{
	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	private static BuchungsCommand Ausgabe(KassenVerknuepfungCommand? link = null) =>
		new("ausgabe", "2026-12-13", "Heu", "Heu & Futter", null, 1, 100, 100, true, null, null, link);

	[Fact]
	public async Task Anlegen_mit_Verknuepfung_liefert_Gespeichert_mit_der_Gegenbuchung()
	{
		InMemoryAbrechnungStore store = new();
		var ergebnis = await Kasse.Fuer(store).AnlegenAsync(Ausgabe(new(KassenPersonen.Jakob)), Ct);
		Assert.Equal(VerknuepfungsStatus.Gespeichert, ergebnis.Status);
		Assert.Equal(store.Entities.Single(e => e.Art == "bareinlage").RowKey, ergebnis.Entity!.GegenbuchungId);
	}

	[Fact]
	public async Task Ungueltige_Verknuepfung_wird_typisiert_abgelehnt_ohne_zu_schreiben()
	{
		InMemoryAbrechnungStore store = new();
		var ergebnis = await Kasse.Fuer(store).AnlegenAsync(Ausgabe(new("Niemand")), Ct);
		Assert.Equal(VerknuepfungsStatus.Abgelehnt, ergebnis.Status);
		Assert.NotNull(ergebnis.Meldung);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Gleichzeitige_Aenderung_ist_ein_Konflikt()
	{
		InMemoryAbrechnungStore store = new() { FailNextTransaction = true };
		var ergebnis = await Kasse.Fuer(store).AnlegenAsync(Ausgabe(new(KassenPersonen.Jakob)), Ct);
		Assert.Equal(VerknuepfungsStatus.Konflikt, ergebnis.Status);
		Assert.Equal(KassenVerknuepfungen.KonfliktMeldung, ergebnis.Meldung);
	}

	[Fact]
	public async Task Unbekannte_Buchung_ist_NichtGefunden_beim_Aendern_und_Loeschen()
	{
		var kasse = Kasse.Fuer(new InMemoryAbrechnungStore());
		Assert.Equal(VerknuepfungsStatus.NichtGefunden, (await kasse.AendernAsync("x", Ausgabe(), Ct)).Status);
		Assert.Equal(VerknuepfungsStatus.NichtGefunden, (await kasse.LoeschenAsync("x", false, Ct)).Status);
	}

	[Fact]
	public async Task Gutschein_Anker_bleibt_hinter_der_Schnittstelle_verborgen_und_ist_unveraenderlich()
	{
		InMemoryAbrechnungStore store = new();
		var kasse = Kasse.Fuer(store);
		var gutschein = new GutscheinEntity { Gutscheinnummer = "202601", Kaufdatum = new(2026, 1, 5, 0, 0, 0, TimeSpan.Zero), Betrag = 50 };
		var zugeordnet = await kasse.GutscheinZuordnenAsync(gutschein, new(KassenPersonen.Marlene), Ct);
		Assert.Equal(VerknuepfungsStatus.Gespeichert, zugeordnet.Status);

		var bestand = await kasse.LeseAsync(Ct);
		Assert.Single(bestand.Buchungen, b => b.Art == "barentnahme");
		Assert.Equal(zugeordnet.Entity!.GegenbuchungId, bestand.VerbindungFuer("202601")!.BarentnahmeId);
		Assert.Equal(VerknuepfungsStatus.Abgelehnt, (await kasse.AendernAsync("g:202601", Ausgabe(), Ct)).Status);
		Assert.Equal(VerknuepfungsStatus.Abgelehnt, (await kasse.LoeschenAsync("g:202601", true, Ct)).Status);
	}
}
