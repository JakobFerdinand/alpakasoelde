using Azure;
using DashboardApi.Features.Abrechnung;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests.Contracts;

/// <summary>
/// Verhalten, das <see cref="IAbrechnungStore"/> für die Handler garantieren muss. Erwartet ist, was
/// <see cref="TableAbrechnungStore"/> gegen Azure Table liefert; ein weiterer Adapter (echter Store gegen Azurite)
/// erbt diese Klasse und liefert nur <see cref="CreateStore"/>.
/// </summary>
public abstract class AbrechnungStoreContract
{
	protected static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>Frischer, leerer Store.</summary>
	protected abstract IAbrechnungStore CreateStore();

	private static AbrechnungEntity Buchung(string id, double betrag = 10)
		=> InMemoryAbrechnungStore.Buchung(id, "ausgabe", new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.Zero), betrag);

	private async Task<(IAbrechnungStore Store, AbrechnungEntity Gelesen)> MitBuchung(string id = "a")
	{
		var store = CreateStore();
		await store.AddAsync(Buchung(id), Ct);
		return (store, (await store.GetByIdAsync(id, Ct))!);
	}

	private static async Task<int?> StatusAsync(Func<Task> aktion)
	{
		try
		{
			await aktion();
			return null;
		}
		catch (RequestFailedException ex)
		{
			return ex.Status;
		}
	}

	[Fact]
	public async Task Gelesene_Buchung_hat_ein_ETag()
	{
		var (_, gelesen) = await MitBuchung();
		Assert.NotEqual(default, gelesen.ETag);
	}

	[Fact]
	public async Task GetById_liefert_null_fuer_Unbekannte()
	{
		Assert.Null(await CreateStore().GetByIdAsync("fehlt", Ct));
	}

	[Fact]
	public async Task GetById_liefert_bei_jedem_Lesen_eine_frische_Instanz()
	{
		var (store, erste) = await MitBuchung();
		erste.Betrag = 999;
		var zweite = (await store.GetByIdAsync("a", Ct))!;
		Assert.NotSame(erste, zweite);
		Assert.Equal(10, zweite.Betrag);
	}

	[Fact]
	public async Task GetAll_liefert_Kopien()
	{
		var (store, _) = await MitBuchung();
		(await store.GetAllAsync(Ct)).Single().Betrag = 999;
		Assert.Equal(10, (await store.GetAllAsync(Ct)).Single().Betrag);
	}

	[Fact]
	public async Task Add_speichert_eine_Kopie()
	{
		var store = CreateStore();
		var entity = Buchung("a");
		await store.AddAsync(entity, Ct);
		entity.Betrag = 999;
		Assert.Equal(10, (await store.GetByIdAsync("a", Ct))!.Betrag);
	}

	[Fact]
	public async Task Add_mit_vorhandenem_RowKey_scheitert_mit_409()
	{
		var (store, _) = await MitBuchung();
		Assert.Equal(409, await StatusAsync(() => store.AddAsync(Buchung("a", 20), Ct)));
		Assert.Equal(10, (await store.GetByIdAsync("a", Ct))!.Betrag);
	}

	[Fact]
	public async Task Update_speichert_und_vergibt_ein_neues_ETag()
	{
		var (store, gelesen) = await MitBuchung();
		var alt = gelesen.ETag;
		gelesen.Betrag = 20;
		await store.UpdateAsync(gelesen, Ct);
		var neu = (await store.GetByIdAsync("a", Ct))!;
		Assert.Equal(20, neu.Betrag);
		Assert.NotEqual(alt, neu.ETag);
	}

	[Fact]
	public async Task Update_speichert_eine_Kopie()
	{
		var (store, gelesen) = await MitBuchung();
		gelesen.Betrag = 20;
		await store.UpdateAsync(gelesen, Ct);
		gelesen.Betrag = 999;
		Assert.Equal(20, (await store.GetByIdAsync("a", Ct))!.Betrag);
	}

	[Fact]
	public async Task Update_mit_veraltetem_ETag_scheitert_mit_412_und_aendert_nichts()
	{
		var (store, gelesen) = await MitBuchung();
		var veraltet = (await store.GetByIdAsync("a", Ct))!;
		gelesen.Betrag = 20;
		await store.UpdateAsync(gelesen, Ct);

		veraltet.Betrag = 30;
		Assert.Equal(412, await StatusAsync(() => store.UpdateAsync(veraltet, Ct)));
		Assert.Equal(20, (await store.GetByIdAsync("a", Ct))!.Betrag);
	}

	[Fact]
	public async Task Update_einer_unbekannten_Buchung_scheitert_mit_404()
	{
		var (store, gelesen) = await MitBuchung();
		gelesen.RowKey = "fehlt";
		Assert.Equal(404, await StatusAsync(() => store.UpdateAsync(gelesen, Ct)));
		Assert.Null(await store.GetByIdAsync("fehlt", Ct));
	}

	[Fact]
	public async Task Delete_entfernt_die_Buchung_ohne_ETag_Pruefung()
	{
		var (store, gelesen) = await MitBuchung();
		gelesen.Betrag = 20;
		await store.UpdateAsync(gelesen, Ct);
		await store.DeleteAsync("a", Ct);
		Assert.Null(await store.GetByIdAsync("a", Ct));
	}

	[Fact]
	public async Task Delete_einer_unbekannten_Buchung_scheitert_mit_404()
	{
		Assert.Equal(404, await StatusAsync(() => CreateStore().DeleteAsync("fehlt", Ct)));
	}

	[Fact]
	public async Task Transaktion_legt_an_aendert_und_loescht_gemeinsam_mit_neuen_ETags()
	{
		var (store, a) = await MitBuchung("a");
		await store.AddAsync(Buchung("b"), Ct);
		var b = (await store.GetByIdAsync("b", Ct))!;
		var altA = a.ETag;
		a.Betrag = 20;
		await store.SchreibeGemeinsamAsync([
			new(a, AbrechnungSchreibart.Aendern),
			new(b, AbrechnungSchreibart.Loeschen),
			new(Buchung("c", 30), AbrechnungSchreibart.Anlegen),
		], Ct);

		var neuA = (await store.GetByIdAsync("a", Ct))!;
		Assert.Equal(20, neuA.Betrag);
		Assert.NotEqual(altA, neuA.ETag);
		Assert.Null(await store.GetByIdAsync("b", Ct));
		var c = (await store.GetByIdAsync("c", Ct))!;
		Assert.Equal(30, c.Betrag);
		Assert.NotEqual(default, c.ETag);
	}

	[Fact]
	public async Task Transaktion_mit_veraltetem_ETag_scheitert_mit_412_und_schreibt_nichts()
	{
		var (store, a) = await MitBuchung("a");
		var veraltet = (await store.GetByIdAsync("a", Ct))!;
		a.Betrag = 20;
		await store.UpdateAsync(a, Ct);

		veraltet.Betrag = 30;
		Assert.Equal(412, await StatusAsync(() => store.SchreibeGemeinsamAsync([
			new(Buchung("neu"), AbrechnungSchreibart.Anlegen),
			new(veraltet, AbrechnungSchreibart.Aendern),
		], Ct)));
		Assert.Null(await store.GetByIdAsync("neu", Ct));
		Assert.Equal(20, (await store.GetByIdAsync("a", Ct))!.Betrag);
	}

	[Fact]
	public async Task Transaktion_loeschen_mit_veraltetem_ETag_scheitert_mit_412()
	{
		var (store, a) = await MitBuchung("a");
		var veraltet = (await store.GetByIdAsync("a", Ct))!;
		a.Betrag = 20;
		await store.UpdateAsync(a, Ct);

		Assert.Equal(412, await StatusAsync(() => store.SchreibeGemeinsamAsync([new(veraltet, AbrechnungSchreibart.Loeschen)], Ct)));
		Assert.NotNull(await store.GetByIdAsync("a", Ct));
	}

	[Fact]
	public async Task Transaktion_anlegen_mit_vorhandenem_RowKey_scheitert_mit_409_und_schreibt_nichts()
	{
		var (store, _) = await MitBuchung("a");
		Assert.Equal(409, await StatusAsync(() => store.SchreibeGemeinsamAsync([
			new(Buchung("neu"), AbrechnungSchreibart.Anlegen),
			new(Buchung("a", 20), AbrechnungSchreibart.Anlegen),
		], Ct)));
		Assert.Null(await store.GetByIdAsync("neu", Ct));
		Assert.Equal(10, (await store.GetByIdAsync("a", Ct))!.Betrag);
	}

	[Fact]
	public async Task Transaktion_speichert_Kopien()
	{
		var store = CreateStore();
		var entity = Buchung("a");
		await store.SchreibeGemeinsamAsync([new(entity, AbrechnungSchreibart.Anlegen)], Ct);
		entity.Betrag = 999;
		Assert.Equal(10, (await store.GetByIdAsync("a", Ct))!.Betrag);
	}
}

public sealed class InMemoryAbrechnungStoreContractTests : AbrechnungStoreContract
{
	protected override IAbrechnungStore CreateStore() => new InMemoryAbrechnungStore();
}
