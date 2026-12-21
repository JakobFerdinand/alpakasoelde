using System.Text.Json;
using DashboardApi.Features.Abrechnung;
using DashboardApi.Features.Assistant;
using DashboardApi.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace DashboardApi.Tests;

public sealed class KassenVerknuepfungTests
{
	private static CancellationToken Ct => TestContext.Current.CancellationToken;
	private static AddAbrechnungEintrag.Handler Add(InMemoryAbrechnungStore store) => new(Kasse.Fuer(store), NullLogger<AddAbrechnungEintrag.Handler>.Instance);
	private static UpdateAbrechnungEintrag.Handler Update(InMemoryAbrechnungStore store) => new(Kasse.Fuer(store), NullLogger<UpdateAbrechnungEintrag.Handler>.Instance);
	private static DeleteAbrechnungEintrag.Handler Delete(InMemoryAbrechnungStore store) => new(Kasse.Fuer(store));
	private static BuchungsCommand Buchung(string art, KassenVerknuepfungCommand? link = null, double betrag = 2000) =>
		new(art, "2026-12-13", "Decken", "Produkte", art == "einnahme" ? "Kundin" : null, 2, betrag / 2, betrag, true, null, "Beleg 42", link);

	[Theory]
	[InlineData("ausgabe", "bareinlage")]
	[InlineData("einnahme", "barentnahme")]
	public async Task Neue_Verknuepfung_erzeugt_genau_zwei_gegenseitig_zugeordnete_Buchungen(string art, string kassenArt)
	{
		InMemoryAbrechnungStore store = new();
		var (result, error) = await Add(store).HandleAsync(Buchung(art, new(KassenPersonen.Marlene)), Ct);
		Assert.Null(error);
		Assert.NotNull(result);
		Assert.Equal(2, store.Entities.Count);
		Assert.Equal(1, store.TransactionCount);
		var basis = Assert.Single(store.Entities, e => e.Art == art);
		var kasse = Assert.Single(store.Entities, e => e.Art == kassenArt);
		Assert.Equal(kasse.RowKey, basis.GegenbuchungId);
		Assert.Equal(basis.RowKey, kasse.GegenbuchungId);
		Assert.Equal(kasse.RowKey, result.GegenbuchungId);
		Assert.Equal(KassenPersonen.Marlene, result.PrivatPerson);
		Assert.Equal(KassenPersonen.Marlene, kasse.Person);
		Assert.Equal(art == "einnahme" ? "Kundin" : null, basis.Person);
		Assert.Equal(basis.Betrag, kasse.Betrag);
		Assert.Equal(basis.Datum, kasse.Datum);
		Assert.Equal("Beleg 42", basis.Notiz);
		Assert.True(basis.Bezahlt && kasse.Bezahlt);
	}

	[Theory]
	[InlineData("ausgabe", "bareinlage")]
	[InlineData("einnahme", "barentnahme")]
	public async Task Vorhandene_Buchungen_werden_ohne_neue_Betraege_auch_jahresuebergreifend_verknuepft(string art, string kassenArt)
	{
		var basis = InMemoryAbrechnungStore.Buchung("basis", art, DateTimeOffset.UtcNow, 2000);
		var kasse = InMemoryAbrechnungStore.Buchung("kasse", kassenArt, new DateTimeOffset(2025, 12, 31, 0, 0, 0, TimeSpan.Zero), 2000);
		kasse.Notiz = "Bestehender Beleg";
		InMemoryAbrechnungStore store = new(basis, kasse);
		var command = Buchung(art, new(KassenPersonen.Marlene, "kasse"));
		var (result, error) = await Update(store).HandleAsync(new("basis"), command, Ct);
		Assert.Null(error);
		Assert.Equal("kasse", result!.GegenbuchungId);
		Assert.Equal(2, store.Entities.Count);
		Assert.Equal(4000, store.Entities.Sum(e => e.Betrag));
		Assert.Equal(kasse.Datum, store.Entities.Single(e => e.RowKey == "kasse").Datum);
		Assert.Equal("Bestehender Beleg", store.Entities.Single(e => e.RowKey == "kasse").Notiz);
		// Wiederholtes Speichern derselben Zuordnung darf keine zweite Kassenbewegung erzeugen.
		var (_, wiederholt) = await Update(store).HandleAsync(new("basis"), command, Ct);
		Assert.Null(wiederholt);
		Assert.Equal(2, store.Entities.Count);
	}

	[Theory]
	[InlineData("ausgabe")]
	[InlineData("einnahme")]
	public async Task Betrag_und_Person_bleiben_beim_Aendern_gemeinsam_und_Kaeufer_bleibt_separat(string art)
	{
		InMemoryAbrechnungStore store = new();
		var (basis, _) = await Add(store).HandleAsync(Buchung(art, new(KassenPersonen.Marlene)), Ct);
		var (updated, error) = await Update(store).HandleAsync(new(basis!.Id), Buchung(art, new(KassenPersonen.Jakob), 1200), Ct);
		Assert.Null(error);
		Assert.Equal(KassenPersonen.Jakob, updated!.PrivatPerson);
		Assert.Equal(1200, store.Entities.Single(e => e.RowKey == updated.GegenbuchungId).Betrag);
		Assert.Equal(KassenPersonen.Jakob, store.Entities.Single(e => e.RowKey == updated.GegenbuchungId).Person);
		Assert.Equal(art == "einnahme" ? "Kundin" : null, updated.Person);

		// Auch andere Editoren ohne neue Verknüpfungs-Felder erhalten die Verbindung.
		var (inline, inlineError) = await Update(store).HandleAsync(new(basis.Id), Buchung(art, betrag: 1400), Ct);
		Assert.Null(inlineError);
		Assert.Equal(updated.GegenbuchungId, inline!.GegenbuchungId);
		Assert.All(store.Entities, e => Assert.Equal(1400, e.Betrag));
	}

	[Theory]
	[InlineData("ausgabe")]
	[InlineData("einnahme")]
	public async Task Loesen_erhaelt_beide_Buchungen_und_alle_Betraege(string art)
	{
		InMemoryAbrechnungStore store = new();
		var (basis, _) = await Add(store).HandleAsync(Buchung(art, new(KassenPersonen.Marlene)), Ct);
		var (_, error) = await Update(store).HandleAsync(new(basis!.Id), Buchung(art, new(Loesen: true)), Ct);
		Assert.Null(error);
		Assert.Equal(2, store.Entities.Count);
		Assert.All(store.Entities, e => { Assert.Null(e.GegenbuchungId); Assert.Null(e.PrivatPerson); Assert.Equal(2000, e.Betrag); });
	}

	[Theory]
	[InlineData("ausgabe")]
	[InlineData("einnahme")]
	public async Task Loeschen_verlangt_die_ausdrueckliche_Paar_Aktion_und_entfernt_beide_atomisch(string art)
	{
		InMemoryAbrechnungStore store = new();
		var (basis, _) = await Add(store).HandleAsync(Buchung(art, new(KassenPersonen.Marlene)), Ct);
		var (deleted, error) = await Delete(store).HandleAsync(new(basis!.Id), Ct);
		Assert.False(deleted);
		Assert.NotNull(error);
		Assert.Equal(2, store.Entities.Count);
		store.FailNextTransaction = true;
		var (failed, conflict) = await Delete(store).HandleAsync(new(basis.Id, true), Ct);
		Assert.False(failed);
		Assert.Equal("Eine Buchung wurde zwischenzeitlich geändert oder bereits verknüpft. Bitte neu laden.", conflict);
		Assert.Equal(2, store.Entities.Count);
		var (success, lastError) = await Delete(store).HandleAsync(new(basis.GegenbuchungId!, true), Ct);
		Assert.True(success);
		Assert.Null(lastError);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Konflikt_schreibt_keine_halbe_Buchung_und_veraendert_keinen_Altbestand()
	{
		var kasse = InMemoryAbrechnungStore.Buchung("kasse", "bareinlage", DateTimeOffset.UtcNow, 2000);
		InMemoryAbrechnungStore store = new(kasse) { FailNextTransaction = true };
		var (_, error) = await Add(store).HandleAsync(Buchung("ausgabe", new(KassenPersonen.Marlene, "kasse")), Ct);
		Assert.Equal("Eine Buchung wurde zwischenzeitlich geändert oder bereits verknüpft. Bitte neu laden.", error);
		Assert.Null(Assert.Single(store.Entities).GegenbuchungId);
		Assert.Null(kasse.Person);
		Assert.Equal(0, store.TransactionCount);
	}

	[Theory]
	[InlineData("einnahme", "bareinlage", 2000, null)]
	[InlineData("ausgabe", "barentnahme", 2000, null)]
	[InlineData("ausgabe", "bareinlage", 1000, null)]
	[InlineData("ausgabe", "bareinlage", 2000, "Jakob Wegenschimmel")]
	public async Task Falsche_Art_Betraege_oder_Personen_werden_nicht_verknuepft(string art, string kassenArt, double betrag, string? person)
	{
		var kasse = InMemoryAbrechnungStore.Buchung("kasse", kassenArt, DateTimeOffset.UtcNow, betrag);
		kasse.Person = person;
		InMemoryAbrechnungStore store = new(kasse);
		var (_, error) = await Add(store).HandleAsync(Buchung(art, new(KassenPersonen.Marlene, "kasse")), Ct);
		Assert.NotNull(error);
		Assert.Null(Assert.Single(store.Entities).GegenbuchungId);
	}

	[Fact]
	public async Task Verknuepfte_Kassenbewegung_kann_nicht_zweimal_verwendet_oder_einzeln_umgebucht_werden()
	{
		InMemoryAbrechnungStore store = new();
		var (basis, _) = await Add(store).HandleAsync(Buchung("ausgabe", new(KassenPersonen.Marlene)), Ct);
		var (_, doppelt) = await Add(store).HandleAsync(Buchung("ausgabe", new(KassenPersonen.Marlene, basis!.GegenbuchungId)), Ct);
		Assert.NotNull(doppelt);
		var cashCommand = new BuchungsCommand("bareinlage", "2026-12-13", "Einlage", null, KassenPersonen.Marlene, null, null, 1000, true, null, null);
		var (_, falsch) = await Update(store).HandleAsync(new(basis.GegenbuchungId!), cashCommand, Ct);
		Assert.Equal("Betrag und Person bitte über die verknüpfte Einnahme oder Ausgabe ändern.", falsch);
		Assert.Equal(2, store.Entities.Count);
		Assert.All(store.Entities, e => Assert.Equal(2000, e.Betrag));
		var (_, loesen) = await Update(store).HandleAsync(new(basis.GegenbuchungId!), cashCommand with { Betrag = 2000, KassenVerknuepfung = new(Loesen: true) }, Ct);
		Assert.Null(loesen);
		Assert.All(store.Entities, e => Assert.Null(e.GegenbuchungId));
	}

	[Fact]
	public async Task Offene_Einnahmen_und_unbekannte_Personen_erzeugen_keine_Kassenbewegung()
	{
		InMemoryAbrechnungStore store = new();
		var (_, offen) = await Add(store).HandleAsync(Buchung("einnahme", new(KassenPersonen.Jakob)) with { Bezahlt = false }, Ct);
		var (_, person) = await Add(store).HandleAsync(Buchung("ausgabe", new("Unbekannt")), Ct);
		var (_, fehlt) = await Add(store).HandleAsync(Buchung("ausgabe", new(KassenPersonen.Jakob, "fehlt")), Ct);
		Assert.NotNull(offen);
		Assert.NotNull(person);
		Assert.NotNull(fehlt);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Verknuepfung_bleibt_im_Dashboard_lesbar_aber_Personen_gelangen_nicht_zum_Assistenten()
	{
		InMemoryAbrechnungStore store = new();
		await Add(store).HandleAsync(Buchung("einnahme", new(KassenPersonen.Jakob)), Ct);
		var liste = await new GetAbrechnung.Handler(Kasse.Fuer(store), new InMemoryGutscheinStore()).HandleAlleAsync(Ct);
		Assert.All(liste, b => Assert.NotNull(b.GegenbuchungId));
		string json = JsonSerializer.Serialize(AssistantTables.Abrechnung.Liste(liste, 2026));
		Assert.DoesNotContain("Jakob", json);
		Assert.DoesNotContain("Kundin", json);
		Assert.DoesNotContain("PrivatPerson", json);
	}
}
