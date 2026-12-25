using DashboardApi.Features.Abrechnung;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests;

public sealed class SammelVerknuepfungTests
{
	private static CancellationToken Ct => TestContext.Current.CancellationToken;
	private static readonly DateTimeOffset Tag = new(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);

	private static InMemoryAbrechnungStore Store() => new(
		InMemoryAbrechnungStore.Buchung("a", "einnahme", Tag, 15),
		InMemoryAbrechnungStore.Buchung("b", "einnahme", Tag, 12),
		InMemoryAbrechnungStore.Buchung("c", "einnahme", Tag, 46),
		InMemoryAbrechnungStore.Buchung("k", "barentnahme", Tag, 73));

	private static AbrechnungEntity Zeile(InMemoryAbrechnungStore store, string id) => store.Entities.Single(e => e.RowKey == id);

	private static BuchungsCommand Einnahme(double betrag, KassenVerknuepfungCommand? link = null) =>
		new("einnahme", "2026-12-13", "Socken", null, null, 1, betrag, betrag, true, null, null, link);

	private static async Task<(InMemoryAbrechnungStore, KassenVerknuepfungen)> Verknuepft()
	{
		var store = Store();
		var kasse = Kasse.Fuer(store);
		Assert.Equal(VerknuepfungsStatus.Gespeichert, (await kasse.SammelZuordnenAsync("k", ["a", "b", "c"], Ct)).Status);
		return (store, kasse);
	}

	[Fact]
	public async Task Alle_Einnahmen_zeigen_auf_die_eine_Barentnahme()
	{
		var (store, _) = await Verknuepft();
		Assert.Equal("a;b;c", Zeile(store, "k").GegenbuchungId);
		Assert.All(["a", "b", "c"], id => Assert.Equal("k", Zeile(store, id).GegenbuchungId));
	}

	[Fact]
	public async Task Abweichende_Summe_wird_abgelehnt_ohne_zu_schreiben()
	{
		var store = Store();
		var ergebnis = await Kasse.Fuer(store).SammelZuordnenAsync("k", ["a", "b"], Ct);
		Assert.Equal(VerknuepfungsStatus.Abgelehnt, ergebnis.Status);
		Assert.All(store.Entities, e => Assert.Null(e.GegenbuchungId));
	}

	[Fact]
	public async Task Loesen_an_einer_Einnahme_trennt_die_ganze_Gruppe()
	{
		var (store, kasse) = await Verknuepft();
		var ergebnis = await kasse.AendernAsync("b", Einnahme(12, new(Loesen: true)), Ct);
		Assert.Equal(VerknuepfungsStatus.Gespeichert, ergebnis.Status);
		Assert.All(store.Entities, e => Assert.Null(e.GegenbuchungId));
		Assert.Equal(73, Zeile(store, "k").Betrag);
	}

	[Fact]
	public async Task Betrag_ist_gesperrt_und_andere_Angaben_bleiben_aenderbar()
	{
		var (store, kasse) = await Verknuepft();
		Assert.Equal(VerknuepfungsStatus.Abgelehnt, (await kasse.AendernAsync("b", Einnahme(20), Ct)).Status);
		var unveraendert = Einnahme(12, new(TestPersonen.Eins, "k")) with { Person = "Familie Huber" };
		Assert.Equal(VerknuepfungsStatus.Gespeichert, (await kasse.AendernAsync("b", unveraendert, Ct)).Status);
		Assert.Equal("k", Zeile(store, "b").GegenbuchungId);
	}

	[Fact]
	public async Task Loeschen_verlangt_zuerst_das_Loesen()
	{
		var (store, kasse) = await Verknuepft();
		Assert.Equal(VerknuepfungsStatus.Abgelehnt, (await kasse.LoeschenAsync("a", true, Ct)).Status);
		Assert.Equal(VerknuepfungsStatus.Abgelehnt, (await kasse.LoeschenAsync("k", true, Ct)).Status);
		Assert.Equal(4, store.Entities.Count);
	}

	[Fact]
	public async Task Leere_Liste_loest_alle()
	{
		var (store, kasse) = await Verknuepft();
		Assert.Equal(VerknuepfungsStatus.Gespeichert, (await kasse.SammelZuordnenAsync("k", [], Ct)).Status);
		Assert.All(store.Entities, e => Assert.Null(e.GegenbuchungId));
	}
}
