using DashboardApi.Features.Personen;
using DashboardApi.Tests.Fakes;

namespace DashboardApi.Tests;

public sealed class PersonenHandlerTests
{
	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	[Fact]
	public async Task Ohne_Einrichtung_ist_die_Liste_leer()
	{
		Assert.Empty(await new GetPersonen.Handler(new InMemoryPersonenStore()).HandleAsync(Ct));
	}

	[Fact]
	public async Task Die_Einrichtung_speichert_getrimmte_Namen_in_Reihenfolge()
	{
		InMemoryPersonenStore store = new();
		var (namen, fehler) = await new SetPersonen.Handler(store).HandleAsync([$" {TestPersonen.Eins} ", TestPersonen.Zwei], Ct);

		Assert.Null(fehler);
		Assert.Equal([TestPersonen.Eins, TestPersonen.Zwei], namen);
		Assert.Equal([TestPersonen.Eins, TestPersonen.Zwei], await new GetPersonen.Handler(store).HandleAsync(Ct));
	}

	[Theory]
	[InlineData("nur eine")]
	[InlineData("a", "b", "c")]
	[InlineData("a", " ")]
	[InlineData("a", "A")]
	public async Task Ungueltige_Namen_werden_abgelehnt(params string[] namen)
	{
		InMemoryPersonenStore store = new();
		var (ergebnis, fehler) = await new SetPersonen.Handler(store).HandleAsync(namen, Ct);

		Assert.Null(ergebnis);
		Assert.NotNull(fehler);
		Assert.Empty(store.Namen);
	}

	[Fact]
	public async Task Eingerichtete_Personen_bleiben_unveraendert()
	{
		InMemoryPersonenStore store = new(TestPersonen.Eins, TestPersonen.Zwei);
		var (ergebnis, fehler) = await new SetPersonen.Handler(store).HandleAsync(["Neu A", "Neu B"], Ct);

		Assert.Null(ergebnis);
		Assert.Equal("Die Personen sind bereits eingerichtet und bleiben, weil Buchungen ihre Namen tragen.", fehler);
		Assert.Equal([TestPersonen.Eins, TestPersonen.Zwei], store.Namen);
	}
}
