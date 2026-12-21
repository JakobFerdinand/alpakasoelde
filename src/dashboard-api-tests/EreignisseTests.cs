using DashboardApi.Features.Abrechnung;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests;

public sealed class EreignisseTests
{
	private static AbrechnungEntity Buchung(string rowKey, string art, string alpakaIds, double betrag = 0) => new()
	{
		RowKey = rowKey,
		Art = art,
		Datum = new DateTimeOffset(2025, 5, 2, 0, 0, 0, TimeSpan.Zero),
		Bezeichnung = rowKey,
		AlpakaIds = alpakaIds,
		Anzahl = 1,
		Einzelpreis = betrag,
		Betrag = betrag,
		Bezahlt = true,
	};

	[Fact]
	public async Task The_events_of_an_alpaka_are_its_ausgaben_with_Tierbezug_including_those_without_cost()
	{
		Ereignisse ereignisse = new(new InMemoryAbrechnungStore(
			Buchung("tierarzt", "ausgabe", "alpaka-1", 80),
			Buchung("naegel", "ausgabe", "alpaka-2;alpaka-1"),
			Buchung("heu", "ausgabe", "", 120),
			Buchung("fremd", "ausgabe", "alpaka-2", 10)));

		var gefunden = await ereignisse.VonAlpakaAsync("alpaka-1", TestContext.Current.CancellationToken);

		Assert.Equal(["naegel", "tierarzt"], gefunden.Select(e => e.RowKey).Order());
	}

	[Fact]
	public async Task The_alpaka_id_is_matched_whole_and_case_insensitively()
	{
		Ereignisse ereignisse = new(new InMemoryAbrechnungStore(
			Buchung("a", "ausgabe", "Alpaka-1"),
			Buchung("b", "ausgabe", "alpaka-10")));

		var gefunden = await ereignisse.VonAlpakaAsync("alpaka-1", TestContext.Current.CancellationToken);

		Assert.Equal(["a"], gefunden.Select(e => e.RowKey));
	}

	[Theory]
	[InlineData("ausgabe", "alpaka-1", true)]
	[InlineData("ausgabe", "", false)]
	[InlineData("ausgabe", " ; ", false)]
	[InlineData("einnahme", "alpaka-1", false)]
	[InlineData("barentnahme", "alpaka-1", false)]
	public void Only_an_ausgabe_with_Tierbezug_is_an_event(string art, string alpakaIds, bool erwartet)
	{
		AbrechnungEntity entity = Buchung("x", art, alpakaIds);

		Assert.Equal(erwartet, Ereignisse.IstEreignis(entity));
		Assert.Equal(erwartet, Ereignisse.IstEreignis(AbrechnungProjektion.VonBuchung(entity, [TestPersonen.Eins, TestPersonen.Zwei])));
	}

	[Theory]
	[InlineData(0, null)]
	[InlineData(16.5, 16.5)]
	public void A_zero_Betrag_means_no_cost(double betrag, double? erwartet)
		=> Assert.Equal(erwartet, Ereignisse.Kosten(betrag));
}
