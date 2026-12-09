using DashboardApi.Features.Produkte;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;
using Microsoft.Extensions.Logging.Abstractions;

namespace DashboardApi.Tests;

public sealed class ProduktHandlerTests
{
	private static AddProdukt.Handler AddHandler(InMemoryProduktStore store)
		=> new(store, NullLogger<AddProdukt.Handler>.Instance);

	private static UpdateProdukt.Handler UpdateHandler(InMemoryProduktStore store)
		=> new(store, NullLogger<UpdateProdukt.Handler>.Instance);

	private static GetProdukte.Handler GetHandler(InMemoryProduktStore store)
		=> new(store);

	private static ProduktCommand Command(string name = "Wollsocken", double? preis = 19.5, string? sortimentAus = null)
		=> new(name, preis, sortimentAus);

	[Fact]
	public async Task Ein_Produkt_wird_mit_Namen_und_Preis_angelegt()
	{
		InMemoryProduktStore store = new();
		AddProdukt.Handler handler = AddHandler(store);

		var (result, error) = await handler.HandleAsync(Command("  Wollsocken  ", 19.5), TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.NotNull(result);
		Assert.Null(result.SortimentAus);

		ProduktEntity stored = Assert.Single(store.Entities);
		Assert.Equal(ProduktEntity.ProduktePartition, stored.PartitionKey);
		Assert.Equal("Wollsocken", stored.Name);
		Assert.Equal(19.5, stored.Preis);
		Assert.Null(stored.SortimentAus);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-3)]
	public async Task Ein_Preis_ohne_positive_Summe_wird_abgelehnt(double preis)
	{
		InMemoryProduktStore store = new();
		AddProdukt.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(Command("Wollsocken", preis), TestContext.Current.CancellationToken);

		Assert.Equal("Der Preis muss größer als 0 sein.", error);
		Assert.Empty(store.Entities);
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public async Task Ein_leerer_Name_wird_abgelehnt(string name)
	{
		InMemoryProduktStore store = new();
		AddProdukt.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(Command(name), TestContext.Current.CancellationToken);

		Assert.Equal("Der Name darf nicht leer sein.", error);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Ein_zu_langes_Name_wird_abgelehnt()
	{
		InMemoryProduktStore store = new();
		AddProdukt.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(Command(new string('x', 201)), TestContext.Current.CancellationToken);

		Assert.Equal("Der Name darf höchstens 200 Zeichen enthalten.", error);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Ein_doppelter_Name_wird_abgelehnt_und_schreibt_nichts()
	{
		InMemoryProduktStore store = new(InMemoryProduktStore.Produkt("p1", "Wollsocken", 19.5));
		AddProdukt.Handler handler = AddHandler(store);

		// Der Vergleich ignoriert Groß-/Kleinschreibung und umgebende Leerzeichen.
		var (_, error) = await handler.HandleAsync(Command(" WOLLSOCKEN ", 21), TestContext.Current.CancellationToken);

		Assert.Equal("Ein Produkt mit diesem Namen existiert bereits.", error);
		Assert.Single(store.Entities);
	}

	[Theory]
	// The day as written is the day stored, whatever the host time zone is: a bare
	// date, an instant late in the day, and an instant carrying its own offset.
	[InlineData("2026-01-31")]
	[InlineData("2026-01-31T23:30:00Z")]
	[InlineData("2026-01-31T01:30:00+02:00")]
	public async Task Das_Sortiment_Aus_Datum_ist_ein_Kalendertag_ohne_Zeitverschiebung(string datum)
	{
		InMemoryProduktStore store = new();
		AddProdukt.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(Command("Decke", 45, datum), TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.Equal(new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), Assert.Single(store.Entities).SortimentAus);
	}

	[Fact]
	public async Task Ein_ungueltiges_Sortiment_Aus_Datum_wird_abgelehnt()
	{
		InMemoryProduktStore store = new();
		AddProdukt.Handler handler = AddHandler(store);

		var (_, error) = await handler.HandleAsync(Command("Decke", 45, "31.12.2026"), TestContext.Current.CancellationToken);

		Assert.Equal("Das Datum für 'aus dem Sortiment' ist ungültig.", error);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Ein_Update_ersetzt_die_Felder_und_behaelt_die_Id()
	{
		InMemoryProduktStore store = new(InMemoryProduktStore.Produkt("p1", "Wollsocken", 19.5));
		UpdateProdukt.Handler handler = UpdateHandler(store);

		var (result, error) = await handler.HandleAsync(
			new UpdateProdukt.Command("p1"),
			Command("  Decke  ", 45, "2026-12-31"),
			TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.NotNull(result);
		Assert.Equal("p1", result.Id);
		Assert.Equal("Decke", result.Name);
		Assert.Equal(45, result.Preis);
		Assert.Equal("2026-12-31", result.SortimentAus);
		Assert.Equal(1, store.UpdateCount);

		ProduktEntity stored = Assert.Single(store.Entities);
		Assert.Equal("Decke", stored.Name);
		Assert.Equal(new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero), stored.SortimentAus);
	}

	[Fact]
	public async Task Ein_leeres_Sortiment_Aus_Datum_nimmt_das_Produkt_wieder_ins_Sortiment()
	{
		InMemoryProduktStore store = new(InMemoryProduktStore.Produkt("p1", "Wollsocken", 19.5, new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero)));
		UpdateProdukt.Handler handler = UpdateHandler(store);

		var (result, error) = await handler.HandleAsync(
			new UpdateProdukt.Command("p1"),
			Command("Wollsocken", 19.5, sortimentAus: ""),
			TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.NotNull(result);
		Assert.Null(result.SortimentAus);
		Assert.Null(Assert.Single(store.Entities).SortimentAus);
	}

	[Fact]
	public async Task Ein_Update_einer_fehlenden_Id_wird_nicht_gefunden()
	{
		InMemoryProduktStore store = new();
		UpdateProdukt.Handler handler = UpdateHandler(store);

		var (_, error) = await handler.HandleAsync(
			new UpdateProdukt.Command("fehlt"),
			Command("Wollsocken", 19.5),
			TestContext.Current.CancellationToken);

		Assert.Equal(UpdateProdukt.Handler.NichtGefunden, error);
	}

	[Fact]
	public async Task Ein_Update_auf_den_Namen_eines_anderen_Produkts_wird_abgelehnt()
	{
		InMemoryProduktStore store = new(
			InMemoryProduktStore.Produkt("p1", "Wollsocken", 19.5),
			InMemoryProduktStore.Produkt("p2", "Decke", 45));
		UpdateProdukt.Handler handler = UpdateHandler(store);

		var (_, error) = await handler.HandleAsync(
			new UpdateProdukt.Command("p1"),
			Command("decke", 19.5),
			TestContext.Current.CancellationToken);

		Assert.Equal("Ein Produkt mit diesem Namen existiert bereits.", error);
		Assert.Equal("Wollsocken", store.Entities.Single(e => e.RowKey == "p1").Name);
	}

	[Fact]
	public async Task Der_Name_des_eigenen_Produkts_blockiert_kein_Update()
	{
		InMemoryProduktStore store = new(InMemoryProduktStore.Produkt("p1", "Wollsocken", 19.5));
		UpdateProdukt.Handler handler = UpdateHandler(store);

		var (_, error) = await handler.HandleAsync(
			new UpdateProdukt.Command("p1"),
			Command("WOLLSOCKEN", 21),
			TestContext.Current.CancellationToken);

		Assert.Null(error);
		Assert.Equal(21, Assert.Single(store.Entities).Preis);
	}

	[Fact]
	public async Task Die_Liste_faehrt_die_im_Sortiment_nach_Name_und_danach_die_anderen()
	{
		InMemoryProduktStore store = new(
			InMemoryProduktStore.Produkt("p1", "Decke", 45),
			InMemoryProduktStore.Produkt("p2", "Wollsocken", 19.5, new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero)),
			InMemoryProduktStore.Produkt("p3", "Alpakawolle", 12),
			InMemoryProduktStore.Produkt("p4", "Honig", 7, new DateTimeOffset(2026, 6, 30, 0, 0, 0, TimeSpan.Zero)));
		GetProdukte.Handler handler = GetHandler(store);

		IReadOnlyList<ProduktResult> produkte = await handler.HandleAsync(TestContext.Current.CancellationToken);

		Assert.Equal(["Alpakawolle", "Decke", "Honig", "Wollsocken"], produkte.Select(produkt => produkt.Name));
	}
}
