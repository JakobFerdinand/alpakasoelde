using Azure;
using DashboardApi.Features.Gutscheine;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests.Contracts;

/// <summary>
/// Verhalten, das <see cref="IGutscheinStore"/> für die Handler garantieren muss. Erwartet ist, was
/// <see cref="TableGutscheinStore"/> gegen Azure Table liefert: Lesen und Schreiben kopieren, ein doppeltes Anlegen
/// scheitert mit 409, ein unbekannter Gutschein mit 404. <c>UpdateAsync</c> schreibt mit <c>ETag.All</c> blind
/// über, ein veraltetes ETag scheitert also nicht. Ein weiterer Adapter (echter Store gegen Azurite) erbt diese
/// Klasse und liefert nur <see cref="CreateStore"/>.
/// </summary>
public abstract class GutscheinStoreContract
{
	protected static CancellationToken Ct => TestContext.Current.CancellationToken;

	protected abstract IGutscheinStore CreateStore();

	private static GutscheinEntity Gutschein(string nummer = "202601")
		=> InMemoryGutscheinStore.Gutschein(nummer, new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.Zero));

	private async Task<(IGutscheinStore Store, GutscheinEntity Gelesen)> MitGutschein(string nummer = "202601")
	{
		var store = CreateStore();
		await store.AddAsync(Gutschein(nummer), Ct);
		return (store, (await store.GetByGutscheinnummerAsync(nummer, Ct))!);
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
	public async Task Gelesener_Gutschein_hat_ein_ETag()
	{
		var (_, gelesen) = await MitGutschein();
		Assert.NotEqual(default, gelesen.ETag);
	}

	[Fact]
	public async Task GetByGutscheinnummer_liefert_null_fuer_Unbekannte()
	{
		Assert.Null(await CreateStore().GetByGutscheinnummerAsync("209999", Ct));
	}

	[Fact]
	public async Task Lesen_liefert_bei_jedem_Aufruf_eine_frische_Instanz()
	{
		var (store, erste) = await MitGutschein();
		erste.Betrag = 999;
		var zweite = (await store.GetByGutscheinnummerAsync("202601", Ct))!;
		Assert.NotSame(erste, zweite);
		Assert.Equal(50, zweite.Betrag);
	}

	[Fact]
	public async Task GetAll_liefert_Kopien()
	{
		var (store, _) = await MitGutschein();
		(await store.GetAllAsync(Ct)).Single().Betrag = 999;
		Assert.Equal(50, (await store.GetAllAsync(Ct)).Single().Betrag);
	}

	[Fact]
	public async Task Add_speichert_eine_Kopie()
	{
		var store = CreateStore();
		var entity = Gutschein();
		await store.AddAsync(entity, Ct);
		entity.Betrag = 999;
		Assert.Equal(50, (await store.GetByGutscheinnummerAsync("202601", Ct))!.Betrag);
	}

	[Fact]
	public async Task Add_mit_vorhandener_Gutscheinnummer_scheitert_mit_409()
	{
		var (store, _) = await MitGutschein();
		var doppelt = Gutschein();
		doppelt.Betrag = 70;
		Assert.Equal(409, await StatusAsync(() => store.AddAsync(doppelt, Ct)));
		Assert.Equal(50, (await store.GetByGutscheinnummerAsync("202601", Ct))!.Betrag);
	}

	[Fact]
	public async Task Update_speichert_und_vergibt_ein_neues_ETag()
	{
		var (store, gelesen) = await MitGutschein();
		var alt = gelesen.ETag;
		gelesen.EingeloestAm = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
		await store.UpdateAsync(gelesen, Ct);
		var neu = (await store.GetByGutscheinnummerAsync("202601", Ct))!;
		Assert.NotNull(neu.EingeloestAm);
		Assert.NotEqual(alt, neu.ETag);
	}

	[Fact]
	public async Task Update_wirkt_nur_ueber_den_Store_nicht_ueber_die_gelesene_Instanz()
	{
		var (store, gelesen) = await MitGutschein();
		gelesen.EingeloestAm = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
		Assert.Null((await store.GetByGutscheinnummerAsync("202601", Ct))!.EingeloestAm);
	}

	[Fact]
	public async Task Update_mit_veraltetem_ETag_ueberschreibt_blind()
	{
		var (store, gelesen) = await MitGutschein();
		var veraltet = (await store.GetByGutscheinnummerAsync("202601", Ct))!;
		gelesen.Betrag = 60;
		await store.UpdateAsync(gelesen, Ct);

		veraltet.Betrag = 70;
		await store.UpdateAsync(veraltet, Ct);
		Assert.Equal(70, (await store.GetByGutscheinnummerAsync("202601", Ct))!.Betrag);
	}

	[Fact]
	public async Task Update_eines_unbekannten_Gutscheins_scheitert_mit_404()
	{
		var store = CreateStore();
		Assert.Equal(404, await StatusAsync(() => store.UpdateAsync(Gutschein("209999"), Ct)));
		Assert.Null(await store.GetByGutscheinnummerAsync("209999", Ct));
	}
}

public sealed class InMemoryGutscheinStoreContractTests : GutscheinStoreContract
{
	protected override IGutscheinStore CreateStore() => new InMemoryGutscheinStore();
}
