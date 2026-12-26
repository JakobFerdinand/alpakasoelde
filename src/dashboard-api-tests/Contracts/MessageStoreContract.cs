using DashboardApi.Features.Messages;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests.Contracts;

/// <summary>
/// Verhalten, das <see cref="IMessageStore"/> für die Handler garantieren muss. Erwartet ist, was
/// <see cref="TableMessageStore"/> gegen Azure Table liefert: Lesen kopiert, gelesen wird nach RowKey geordnet,
/// das Lesefeld wird ohne die übrigen Felder gemischt, und eine fehlende Zeile meldet <c>false</c>. Ein weiterer
/// Adapter (echter Store gegen Azurite) erbt diese Klasse und liefert nur <see cref="CreateStore"/>.
/// </summary>
public abstract class MessageStoreContract
{
	protected static CancellationToken Ct => TestContext.Current.CancellationToken;

	/// <summary>Ein Store, in dem genau die gesäten Zeilen liegen.</summary>
	protected abstract IMessageStore CreateStore(params MessageEntity[] seed);

	private static MessageEntity Message(string rowKey) => new()
	{
		Name = "Anna",
		Email = "anna@example.at",
		Phone = "+43 660 1234567",
		Message = "Wir wollen wandern.",
		Anliegen = "besuch",
		RowKey = rowKey,
		Timestamp = new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero),
	};

	private static async Task<MessageEntity> Single(IMessageStore store)
		=> Assert.Single(await store.GetAllAsync(Ct));

	[Fact]
	public async Task GetAll_liefert_nichts_fuer_eine_leere_Tabelle()
	{
		Assert.Empty(await CreateStore().GetAllAsync(Ct));
	}

	[Fact]
	public async Task GetAll_ordnet_nach_RowKey_und_liefert_ETags()
	{
		var rows = await CreateStore(Message("b"), Message("a"), Message("c")).GetAllAsync(Ct);

		Assert.Equal(["a", "b", "c"], rows.Select(m => m.RowKey));
		Assert.All(rows, m => Assert.NotEqual(default, m.ETag));
	}

	[Fact]
	public async Task Lesen_liefert_Kopien()
	{
		MessageEntity seed = Message("a");
		var store = CreateStore(seed);
		seed.Name = "Berta";
		(await Single(store)).Name = "Clara";

		Assert.Equal("Anna", (await Single(store)).Name);
	}

	[Fact]
	public async Task SetRead_setzt_nur_das_Lesefeld_und_vergibt_ein_neues_ETag()
	{
		var store = CreateStore(Message("a"));
		MessageEntity vorher = await Single(store);

		Assert.True(await store.SetReadAsync("a", true, Ct));

		MessageEntity nachher = await Single(store);
		Assert.True(nachher.IsRead);
		Assert.NotEqual(vorher.ETag, nachher.ETag);
		Assert.Equal("+43 660 1234567", nachher.Phone);
		Assert.Equal("besuch", nachher.Anliegen);

		Assert.True(await store.SetReadAsync("a", false, Ct));
		Assert.False((await Single(store)).IsRead);
	}

	[Fact]
	public async Task SetRead_haelt_bei_einer_alten_Zeile_den_bisherigen_Timestamp_als_Eingang_fest()
	{
		var eingang = new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero);
		var store = CreateStore(Message("a"));

		await store.SetReadAsync("a", true, Ct);
		await store.SetReadAsync("a", false, Ct);

		MessageEntity row = await Single(store);
		Assert.Equal(eingang, row.ReceivedAt);
		Assert.NotEqual(eingang, row.Timestamp);
	}

	[Fact]
	public async Task SetRead_laesst_einen_vorhandenen_Eingang_stehen()
	{
		var eingang = new DateTimeOffset(2025, 5, 20, 8, 30, 0, TimeSpan.Zero);
		MessageEntity seed = Message("a");
		seed.ReceivedAt = eingang;
		var store = CreateStore(seed);

		await store.SetReadAsync("a", true, Ct);

		Assert.Equal(eingang, (await Single(store)).ReceivedAt);
	}

	[Fact]
	public async Task SetRead_einer_fehlenden_Nachricht_meldet_false_und_legt_nichts_an()
	{
		var store = CreateStore();

		Assert.False(await store.SetReadAsync("fehlt", true, Ct));
		Assert.Empty(await store.GetAllAsync(Ct));
	}

	[Fact]
	public async Task Delete_entfernt_die_Nachricht_einmal()
	{
		var store = CreateStore(Message("a"), Message("b"));

		Assert.True(await store.DeleteAsync("a", Ct));
		Assert.False(await store.DeleteAsync("a", Ct));
		Assert.Equal("b", (await Single(store)).RowKey);
	}
}

public sealed class InMemoryMessageStoreContractTests : MessageStoreContract
{
	protected override IMessageStore CreateStore(params MessageEntity[] seed) => new InMemoryMessageStore(seed);
}
