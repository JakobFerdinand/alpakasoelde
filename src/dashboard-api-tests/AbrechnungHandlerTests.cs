using DashboardApi.Features.Abrechnung;
using DashboardApi.Features.Events;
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

	private static GetAbrechnung.Handler GetHandler(InMemoryAbrechnungStore store, InMemoryGutscheinStore gutscheine, InMemoryEventStore ereignisse)
		=> new(store, gutscheine, ereignisse);

	[Fact]
	public async Task Eine_Einnahme_berechnet_den_Betrag_aus_Anzahl_und_Einzelpreis()
	{
		InMemoryAbrechnungStore store = new();
		AddAbrechnungEintrag.Handler handler = AddHandler(store);

		var (result, error) = await handler.HandleAsync(
			new BuchungsCommand("einnahme", "2025-04-05", "Schuheinlagen", null, "Claudia", 3, 15, null, null),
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
			new BuchungsCommand("ausgabe", "2025-02-14", "Heufutter", "Heu & Futter", null, 99, 99, 120, null),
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
			new BuchungsCommand("ausgabe", "2025-02-14", "Heufutter", "  ", null, null, null, 120, null),
			TestContext.Current.CancellationToken);

		Assert.Equal("Die Kategorie darf nicht leer sein.", error);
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
			new BuchungsCommand(art, "2025-04-05", "Schuheinlagen", null, null, 1, 15, null, null),
			TestContext.Current.CancellationToken);

		Assert.Equal("Die Buchungsart muss 'einnahme' oder 'ausgabe' sein.", error);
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
			new BuchungsCommand("einnahme", "2025-04-06", "Schuheinlagen", null, "Claudia", 2, 15, null, false),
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
			new BuchungsCommand("ausgabe", "2025-02-14", "Heufutter", "Heu & Futter", null, null, null, 120, null),
			TestContext.Current.CancellationToken);

		Assert.Equal(UpdateAbrechnungEintrag.Handler.NichtGefunden, error);
	}

	[Fact]
	public async Task Ein_Loeschen_einer_fehlenden_Id_meldet_Fehlschlag()
	{
		InMemoryAbrechnungStore store = new();
		DeleteAbrechnungEintrag.Handler handler = DeleteHandler(store);

		bool deleted = await handler.HandleAsync(new DeleteAbrechnungEintrag.Command("fehlt"), TestContext.Current.CancellationToken);

		Assert.False(deleted);
	}

	[Fact]
	public async Task Die_Jahre_sammeln_sich_aus_allen_drei_Quellen_neueste_zuerst()
	{
		InMemoryAbrechnungStore store = new(
			InMemoryAbrechnungStore.Buchung("b1", "einnahme", new DateTimeOffset(2026, 4, 2, 0, 0, 0, TimeSpan.Zero), 15));
		InMemoryGutscheinStore gutscheine = new(InMemoryGutscheinStore.Gutschein("202401", new DateTimeOffset(2024, 12, 7, 0, 0, 0, TimeSpan.Zero)));
		InMemoryEventStore ereignisse = new(InMemoryEventStore.Ereignis("s1", "Tierarzt", new DateTimeOffset(2025, 7, 22, 0, 0, 0, TimeSpan.Zero), 16));
		GetAbrechnung.Handler handler = GetHandler(store, gutscheine, ereignisse);

		IReadOnlyList<int> jahre = await handler.HandleJahreAsync(TestContext.Current.CancellationToken);

		Assert.Equal([2026, 2025, 2024], jahre);
	}

	[Fact]
	public async Task Die_Abrechnung_vermischt_Buchungen_Gutscheine_und_Ereignisse_des_Jahres()
	{
		InMemoryAbrechnungStore store = new(
			InMemoryAbrechnungStore.Buchung("b1", "ausgabe", new DateTimeOffset(2025, 2, 14, 0, 0, 0, TimeSpan.Zero), 120));
		InMemoryGutscheinStore gutscheine = new(InMemoryGutscheinStore.Gutschein("202501", new DateTimeOffset(2025, 3, 8, 0, 0, 0, TimeSpan.Zero)));
		InMemoryEventStore ereignisse = new(
			// One shared event across three alpakas: three rows, one cost, counted once.
			InMemoryEventStore.Ereignis("s1", "Tierarzt", new DateTimeOffset(2025, 7, 22, 0, 0, 0, TimeSpan.Zero), 16),
			InMemoryEventStore.Ereignis("s1", "Tierarzt", new DateTimeOffset(2025, 7, 22, 0, 0, 0, TimeSpan.Zero), 16),
			InMemoryEventStore.Ereignis("s1", "Tierarzt", new DateTimeOffset(2025, 7, 22, 0, 0, 0, TimeSpan.Zero), 16),
			// Outside the year: must not appear.
			InMemoryEventStore.Ereignis("s2", "Schur", new DateTimeOffset(2024, 5, 24, 0, 0, 0, TimeSpan.Zero), 250),
			// No cost: not an expense line.
			InMemoryEventStore.Ereignis("s3", "Besuch", new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero), null));
		GetAbrechnung.Handler handler = GetHandler(store, gutscheine, ereignisse);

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
				Assert.Equal("e:s1", eintrag.Id);
				Assert.Equal("ereignis", eintrag.Quelle);
				Assert.Equal("ausgabe", eintrag.Art);
				Assert.Equal(16, eintrag.Betrag);
			});
	}
}
