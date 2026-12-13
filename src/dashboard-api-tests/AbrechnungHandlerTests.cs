using DashboardApi.Features.Abrechnung;
using DashboardApi.Features.Gutscheine;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;
using Microsoft.Extensions.Logging.Abstractions;

namespace DashboardApi.Tests;

public sealed class AbrechnungHandlerTests
{
	private static AddAbrechnungEintrag.Handler AddHandler(InMemoryAbrechnungStore store)
		=> new(store, NullLogger<AddAbrechnungEintrag.Handler>.Instance);

	private static UpdateAbrechnungEintrag.Handler UpdateHandler(InMemoryAbrechnungStore store)
		=> new(store, NullLogger<UpdateAbrechnungEintrag.Handler>.Instance);

	private static DeleteAbrechnungEintrag.Handler DeleteHandler(InMemoryAbrechnungStore store)
		=> new(store, NullLogger<DeleteAbrechnungEintrag.Handler>.Instance);

	private static GetAbrechnung.Handler GetHandler(InMemoryAbrechnungStore store, InMemoryGutscheinStore gutscheine)
		=> new(store, gutscheine);

	[Fact]
	public async Task Eine_Einnahme_berechnet_den_Betrag_aus_Anzahl_und_Einzelpreis()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (result, error) = await handler.HandleAsync(
			new BuchungsCommand("einnahme", "2025-04-05", "Schuheinlagen", null, "Claudia", 3, 15, null, null, null, null),
			TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.NotNull(result);
		Assert.Equal(45, result.Betrag);
		Assert.Equal("buchung", result.Quelle);
		Assert.True(result.Bezahlt);

		AbrechnungEntity stored = Assert.Single(store.Entities);
		Assert.Equal("AbrechnungPartition", stored.PartitionKey);
		Assert.Equal("einnahme", stored.Art);
		Assert.Equal(new DateTimeOffset(2025, 4, 5, 0, 0, 0, TimeSpan.Zero), stored.Datum);
		Assert.Null(stored.Kategorie);
	}

	[Fact]
	public async Task Eine_Ausgabe_braucht_Kategorie_und_Betrag_und_ignoriert_Anzahl_und_Einzelpreis()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (result, error) = await handler.HandleAsync(
			new BuchungsCommand("ausgabe", "2025-02-14", "Heufutter", "Heu & Futter", null, 99, 99, 120, null, null, null),
			TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.NotNull(result);
		Assert.Equal(120, result.Betrag);
		Assert.Equal("Heu & Futter", result.Kategorie);
		Assert.Equal(1, result.Anzahl);
	}

	[Fact]
	public async Task Eine_Ausgabe_ohne_Kategorie_wird_abgelehnt()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(
			new BuchungsCommand("ausgabe", "2025-02-14", "Heufutter", "  ", null, null, null, 120, null, null, null),
			TestContext.Current.CancellationToken);

		Assert.Equal("Die Kategorie darf nicht leer sein.", error);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Ein_Ereignist_ist_eine_Ausgabe_mit_Tierbezug_und_optionaler_Notiz()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (result, error) = await handler.HandleAsync(
			new BuchungsCommand("ausgabe", "2025-07-22", "Tierarzt", "Tierarzt", null, null, null, 16, null, ["a1", "a2"], "Zähne kontrolliert"),
			TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.NotNull(result);
		Assert.Equal(["a1", "a2"], result.AlpakaIds);
		Assert.Equal(16, result.Betrag);
		Assert.Equal("Zähne kontrolliert", result.Notiz);

		AbrechnungEntity stored = Assert.Single(store.Entities);
		Assert.Equal("a1;a2", stored.AlpakaIds);
	}

	[Fact]
	public async Task Ein_reines_Ereignis_ohne_Kosten_braucht_mindstens_ein_Alpaka_und_keine_Kategorie()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (result, error) = await handler.HandleAsync(
			new BuchungsCommand("ausgabe", "2025-06-01", "Nägel schneiden", null, null, null, null, 0, null, ["a1"], null),
			TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.NotNull(result);
		Assert.Equal(0, result.Betrag);
		Assert.Null(result.Kategorie);
		Assert.Equal(["a1"], result.AlpakaIds);
	}

	[Fact]
	public async Task Eine_Ausgabe_ohne_Kosten_und_ohne_Alpaka_wird_abgelehnt()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(
			new BuchungsCommand("ausgabe", "2025-06-01", "Luftbuchung", null, null, null, null, 0, null, null, null),
			TestContext.Current.CancellationToken);

		Assert.Equal("Eine Ausgabe ohne Betrag muss mindestens ein Alpaka zugeordnet bekommen.", error);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Ein_negativer_Ausgabenbetrag_wird_abgelehnt()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(
			new BuchungsCommand("ausgabe", "2025-06-01", "Heufutter", "Heu & Futter", null, null, null, -5, null, null, null),
			TestContext.Current.CancellationToken);

		Assert.Equal("Der Betrag darf nicht negativ sein.", error);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Einnahmen_mit_Alpakabezug_werden_abgelehnt()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(
			new BuchungsCommand("einnahme", "2025-04-05", "Schuheinlagen", null, "Claudia", 1, 15, null, null, ["a1"], null),
			TestContext.Current.CancellationToken);

		Assert.Equal("Einnahmen können keinem Alpaka zugeordnet werden.", error);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Eine_Bareinlage_wird_mit_Betrag_ohne_Kategorie_gespeichert()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (result, error) = await handler.HandleAsync(
			new BuchungsCommand("bareinlage", "2025-03-01", "Kasse aufgefüllt", null, KassenPersonen.Marlene, null, null, 200, null, null, null),
			TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.NotNull(result);
		Assert.Equal(200, result.Betrag);
		Assert.Null(result.Kategorie);
		Assert.Equal(KassenPersonen.Marlene, result.Person);
		Assert.True(result.Bezahlt);

		AbrechnungEntity stored = Assert.Single(store.Entities);
		Assert.Equal("bareinlage", stored.Art);
		Assert.Equal(KassenPersonen.Marlene, stored.Person);
	}

	[Fact]
	public async Task Eine_Barentnahme_wird_wie_eine_Bareinlage_validiert()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (result, error) = await handler.HandleAsync(
			new BuchungsCommand("barentnahme", "2025-06-15", "Geld zur Bank gebracht", null, KassenPersonen.Jakob, null, null, 150, null, null, null),
			TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.NotNull(result);
		Assert.Equal(150, result.Betrag);

		AbrechnungEntity stored = Assert.Single(store.Entities);
		Assert.Equal("barentnahme", stored.Art);
		Assert.Equal(KassenPersonen.Jakob, stored.Person);
		Assert.Equal(KassenPersonen.Jakob, result.Person);
	}

	[Theory]
	[InlineData("bareinlage", null)]
	[InlineData("barentnahme", "")]
	[InlineData("bareinlage", "  ")]
	[InlineData("barentnahme", "Andere Person")]
	[InlineData("bareinlage", "Marlene")]
	public async Task Kassenbewegungen_ohne_gueltige_Person_werden_beim_Anlegen_und_Aendern_abgelehnt(string art, string? person)
	{
		InMemoryAbrechnungStore store = new();
		BuchungsCommand buchung = new(art, "2026-12-01", "Kassenbewegung", null, person, null, null, 50, null, null, null);
		var (_, error) = await AddHandler(store).HandleAsync(buchung, TestContext.Current.CancellationToken);
		Assert.Equal(KassenPersonen.AuswahlFehler, error);
		Assert.Empty(store.Entities);

		AbrechnungEntity bestand = InMemoryAbrechnungStore.Buchung("k1", art, DateTimeOffset.UtcNow, 50);
		bestand.Person = KassenPersonen.Marlene;
		store.Entities.Add(bestand);
		var (_, updateError) = await UpdateHandler(store).HandleAsync(new("k1"), buchung, TestContext.Current.CancellationToken);
		Assert.Equal(KassenPersonen.AuswahlFehler, updateError);
		Assert.Equal(0, store.UpdateCount);
		Assert.Equal(KassenPersonen.Marlene, bestand.Person);
	}

	[Theory]
	[InlineData("bareinlage")]
	[InlineData("barentnahme")]
	public async Task Die_Person_einer_Kassenbewegung_kann_geaendert_werden(string art)
	{
		AbrechnungEntity bestand = InMemoryAbrechnungStore.Buchung("k1", art, DateTimeOffset.UtcNow, 50);
		bestand.Person = KassenPersonen.Marlene;
		InMemoryAbrechnungStore store = new(bestand);
		var (result, error) = await UpdateHandler(store).HandleAsync(
			new("k1"), new BuchungsCommand(art, "2026-12-01", "Kassenbewegung", null, " Jakob Wegenschimmel ", null, null, 50, null, null, null),
			TestContext.Current.CancellationToken);
		Assert.Null(error);
		Assert.Equal(KassenPersonen.Jakob, result!.Person);
		Assert.Equal(KassenPersonen.Jakob, Assert.Single(store.Entities).Person);
	}

	[Theory]
	[InlineData("bareinlage")]
	[InlineData("barentnahme")]
	public async Task Alte_Kassenbewegungen_gehoeren_Marlene_ohne_den_Leseweg_schreibend_zu_machen(string art)
	{
		AbrechnungEntity alt = InMemoryAbrechnungStore.Buchung("alt", art, new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), 50);
		AbrechnungEntity neu = InMemoryAbrechnungStore.Buchung("neu", art, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), 60);
		neu.Person = KassenPersonen.Jakob;
		AbrechnungEntity ausgabe = InMemoryAbrechnungStore.Buchung("ausgabe", "ausgabe", neu.Datum, 20);
		InMemoryAbrechnungStore store = new(alt, neu, ausgabe);
		var result = await GetHandler(store, new()).HandleAlleAsync(TestContext.Current.CancellationToken);
		Assert.Equal(KassenPersonen.Marlene, result.Single(b => b.Id == "alt").Person);
		Assert.Equal(KassenPersonen.Jakob, result.Single(b => b.Id == "neu").Person);
		Assert.Null(result.Single(b => b.Id == "ausgabe").Person);
		Assert.Equal(0, store.UpdateCount);
	}

	[Fact]
	public async Task Eine_Bareinlage_ohne_Betrag_wird_abgelehnt()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(
			new BuchungsCommand("barentnahme", "2025-06-15", "Geld zur Bank gebracht", null, null, null, null, 0, null, null, null),
			TestContext.Current.CancellationToken);

		Assert.Equal("Der Betrag muss größer als 0 sein.", error);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Eine_Bareinlage_mit_Tierbezug_wird_abgelehnt()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(
			new BuchungsCommand("bareinlage", "2025-03-01", "Kasse aufgefüllt", null, null, null, null, 200, null, ["a1"], null),
			TestContext.Current.CancellationToken);

		Assert.Equal("Bareinlagen und Barentnahmen können keinem Alpaka zugeordnet werden.", error);
		Assert.Empty(store.Entities);
	}

	[Theory]
	[InlineData("verkauft")]
	[InlineData("")]
	public async Task Eine_unbekannte_Buchungsart_wird_abgelehnt(string art)
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(
			new BuchungsCommand(art, "2025-04-05", "Schuheinlagen", null, null, 1, 15, null, null, null, null),
			TestContext.Current.CancellationToken);

		Assert.Equal("Die Buchungsart muss 'einnahme', 'ausgabe', 'bareinlage' oder 'barentnahme' sein.", error);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Ein_Update_ersetzt_die_Felder_und_behaelt_die_Id()
	{
		AbrechnungEntity seed = InMemoryAbrechnungStore.Buchung("b1", "einnahme", new DateTimeOffset(2025, 4, 5, 0, 0, 0, TimeSpan.Zero), 30);
		InMemoryAbrechnungStore store = new(seed);
		UpdateAbrechnungEintrag.Handler handler = UpdateHandler(store);

		var (result, error) = await handler.HandleAsync(
			new UpdateAbrechnungEintrag.Command("b1"),
			new BuchungsCommand("einnahme", "2025-04-06", "Schuheinlagen", null, "Claudia", 2, 15, null, false, null, null),
			TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.NotNull(result);
		Assert.Equal("b1", result.Id);
		Assert.Equal(30, result.Betrag);
		Assert.False(result.Bezahlt);
		Assert.Equal(1, store.UpdateCount);
		Assert.False(Assert.Single(store.Entities).Bezahlt);
	}

	[Fact]
	public async Task Ein_Update_einer_fehlenden_Id_wird_nicht_gefunden()
	{
		InMemoryAbrechnungStore store = new();
		UpdateAbrechnungEintrag.Handler handler = UpdateHandler(store);

		var (_, error) = await handler.HandleAsync(
			new UpdateAbrechnungEintrag.Command("fehlt"),
			new BuchungsCommand("ausgabe", "2025-02-14", "Heufutter", "Heu & Futter", null, null, null, 120, null, null, null),
			TestContext.Current.CancellationToken);

		Assert.Equal(UpdateAbrechnungEintrag.Handler.NichtGefunden, error);
	}

	[Fact]
	public async Task Ein_Loeschen_einer_fehlenden_Id_meldet_Fehlschlag()
	{
		InMemoryAbrechnungStore store = new();
		DeleteAbrechnungEintrag.Handler handler = DeleteHandler(store);

		var (deleted, error) = await handler.HandleAsync(new DeleteAbrechnungEintrag.Command("fehlt"), TestContext.Current.CancellationToken);

		Assert.False(deleted);
		Assert.Null(error);
	}

	[Fact]
	public async Task Die_Jahre_sammeln_sich_aus_Buchungen_und_Gutscheinen_neueste_zuerst()
	{
		InMemoryAbrechnungStore store = new(
			InMemoryAbrechnungStore.Buchung("b1", "einnahme", new DateTimeOffset(2026, 4, 2, 0, 0, 0, TimeSpan.Zero), 15),
			AssistantFixture.Ereignis("a1", "e1", "Tierarzt", new DateTimeOffset(2025, 7, 22, 0, 0, 0, TimeSpan.Zero), 16));
		InMemoryGutscheinStore gutscheine = new(InMemoryGutscheinStore.Gutschein("202401", new DateTimeOffset(2024, 12, 7, 0, 0, 0, TimeSpan.Zero)));
		GetAbrechnung.Handler handler = GetHandler(store, gutscheine);

		IReadOnlyList<int> jahre = await handler.HandleJahreAsync(TestContext.Current.CancellationToken);

		Assert.Equal([2026, 2025, 2024], jahre);
	}

	[Fact]
	public async Task Die_Abrechnung_vermischt_Buchungen_und_Gutscheine_des_Jahres()
	{
		InMemoryAbrechnungStore store = new(
			InMemoryAbrechnungStore.Buchung("b1", "ausgabe", new DateTimeOffset(2025, 2, 14, 0, 0, 0, TimeSpan.Zero), 120),
			// Tierbezug über mehrere Alpakas in einer Zeile.
			AssistantFixture.Ereignis("a1", "e1", "Tierarzt", new DateTimeOffset(2025, 7, 22, 0, 0, 0, TimeSpan.Zero), 16),
			// Outside the year: must not appear.
			AssistantFixture.Ereignis("a1", "e2", "Schur", new DateTimeOffset(2024, 5, 24, 0, 0, 0, TimeSpan.Zero), 250),
			// Reines Ereignis ohne Kosten: Ausgabe mit Betrag 0.
			AssistantFixture.Ereignis("a1", "e3", "Besuch", new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero)));
		InMemoryGutscheinStore gutscheine = new(InMemoryGutscheinStore.Gutschein("202501", new DateTimeOffset(2025, 3, 8, 0, 0, 0, TimeSpan.Zero)));
		GetAbrechnung.Handler handler = GetHandler(store, gutscheine);

		IReadOnlyList<EintragResult> eintraege = await handler.HandleAsync(new GetAbrechnung.Query(2025), TestContext.Current.CancellationToken);

		Assert.Collection(
			eintraege,
			eintrag =>
			{
				Assert.Equal("b1", eintrag.Id);
				Assert.Equal("buchung", eintrag.Quelle);
				Assert.Equal("ausgabe", eintrag.Art);
			},
			eintrag =>
			{
				Assert.Equal("g:202501", eintrag.Id);
				Assert.Equal("gutschein", eintrag.Quelle);
				Assert.Equal("einnahme", eintrag.Art);
			},
			eintrag =>
			{
				Assert.Equal("e3", eintrag.Id);
				Assert.Equal("buchung", eintrag.Quelle);
				Assert.Equal("ausgabe", eintrag.Art);
				Assert.Equal(0, eintrag.Betrag);
				Assert.Equal(["a1"], eintrag.AlpakaIds);
			},
			eintrag =>
			{
				Assert.Equal("e1", eintrag.Id);
				Assert.Equal("buchung", eintrag.Quelle);
				Assert.Equal("ausgabe", eintrag.Art);
				Assert.Equal(16, eintrag.Betrag);
				Assert.Equal("Tierarzt", eintrag.Bezeichnung);
			});
	}

	[Fact]
	public async Task Jahr_alle_liefert_alle_Jahre_ohne_Filter()
	{
		InMemoryAbrechnungStore store = new(
			InMemoryAbrechnungStore.Buchung("b1", "ausgabe", new DateTimeOffset(2024, 2, 14, 0, 0, 0, TimeSpan.Zero), 120),
			AssistantFixture.Ereignis("a1", "e1", "Tierarzt", new DateTimeOffset(2025, 7, 22, 0, 0, 0, TimeSpan.Zero), 16));
		GetAbrechnung.Handler handler = GetHandler(store, new InMemoryGutscheinStore());

		IReadOnlyList<EintragResult> eintraege = await handler.HandleAlleAsync(TestContext.Current.CancellationToken);

		Assert.Equal(2, eintraege.Count);
		Assert.Equal(["2024-02-14", "2025-07-22"], [.. eintraege.Select(eintrag => eintrag.Datum)]);
	}
}
