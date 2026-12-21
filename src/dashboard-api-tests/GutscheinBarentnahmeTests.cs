using System.Net;
using System.Text;
using System.Text.Json;
using DashboardApi.Features.Abrechnung;
using DashboardApi.Features.Assistant;
using DashboardApi.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace DashboardApi.Tests;

public sealed class GutscheinBarentnahmeTests
{
	private static CancellationToken Ct => TestContext.Current.CancellationToken;
	private static InMemoryGutscheinStore Gutscheine()
	{
		var gutschein = InMemoryGutscheinStore.Gutschein("202601", new DateTimeOffset(2026, 12, 12, 0, 0, 0, TimeSpan.Zero));
		gutschein.VerkauftAn = "Kundin";
		return new(gutschein);
	}

	[Theory]
	[InlineData("202601", "{\"person\":\"Marlene Diermair\"}", HttpStatusCode.OK)]
	[InlineData("202601", "{\"loesen\":true}", HttpStatusCode.OK)]
	[InlineData("202601", "null", HttpStatusCode.BadRequest)]
	[InlineData("202601", "{", HttpStatusCode.BadRequest)]
	[InlineData("202601", "{}", HttpStatusCode.BadRequest)]
	[InlineData("fehlt", "{\"person\":\"Marlene Diermair\"}", HttpStatusCode.NotFound)]
	public async Task Http_Vertrag_verarbeitet_Zuordnung_Loesen_und_ungueltige_Anfragen(string nummer, string json, HttpStatusCode status)
	{
		InMemoryAbrechnungStore store = new();
		var function = new SetGutscheinBarentnahme(new(Kasse.Fuer(store), Gutscheine()), NullLogger<SetGutscheinBarentnahme>.Instance);
		var request = new FakeHttpRequestData("PUT");
		request.Body.Write(Encoding.UTF8.GetBytes(json));
		request.Body.Position = 0;
		var response = await function.Run(request, nummer);
		Assert.Equal(status, response.StatusCode);
		if (status == HttpStatusCode.OK)
		{
			using var body = JsonDocument.Parse(((FakeHttpResponseData)response).BodyText());
			Assert.Equal("g:202601", body.RootElement.GetProperty("Id").GetString());
			Assert.Equal("gutschein", body.RootElement.GetProperty("Quelle").GetString());
		}
		else Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Neue_Entnahme_und_Anker_sind_atomisch_und_Gutschein_zaehlt_nur_einmal()
	{
		InMemoryAbrechnungStore store = new();
		var gutscheine = Gutscheine();
		var handler = new SetGutscheinBarentnahme.Handler(Kasse.Fuer(store), gutscheine);
		var (result, error) = await handler.HandleAsync("202601", new(KassenPersonen.Marlene), Ct);
		Assert.Null(error);
		Assert.Equal("g:202601", result!.Id);
		Assert.Equal("gutschein", result.Quelle);
		Assert.Equal("Kundin", result.Person);
		Assert.Equal(KassenPersonen.Marlene, result.PrivatPerson);
		var entnahme = Assert.Single(store.Entities, b => b.Art == "barentnahme");
		Assert.Equal(result.Id, entnahme.GegenbuchungId);
		Assert.Equal(entnahme.RowKey, result.GegenbuchungId);
		Assert.Equal(50, entnahme.Betrag);
		Assert.Equal(1, store.TransactionCount);
		var liste = await new GetAbrechnung.Handler(Kasse.Fuer(store), gutscheine).HandleAlleAsync(Ct);
		Assert.Equal(2, liste.Count);
		Assert.Equal(50, Assert.Single(liste, b => b.Art == "einnahme").Betrag);
		Assert.Equal("gutschein", Assert.Single(liste, b => b.Art == "einnahme").Quelle);
		Assert.Equal(0, liste.Sum(b => b.Art == "einnahme" ? b.Betrag : -b.Betrag));
		Assert.Equal(0, gutscheine.UpdateCount);
		string json = JsonSerializer.Serialize(AssistantTables.Abrechnung.Liste(liste, 2026));
		Assert.DoesNotContain("Kundin", json);
		Assert.DoesNotContain("Marlene", json);
		Assert.DoesNotContain("PrivatPerson", json);
		// Wiederholte Anfragen erzeugen keine weitere Entnahme.
		await handler.HandleAsync("202601", new(KassenPersonen.Marlene), Ct);
		Assert.Equal(2, store.Entities.Count);
	}

	[Fact]
	public async Task Vorhandene_Entnahme_aus_anderem_Jahr_bleibt_unveraendert_und_nur_einmal_zugeordnet()
	{
		var cash = InMemoryAbrechnungStore.Buchung("cash", "barentnahme", new DateTimeOffset(2025, 12, 31, 0, 0, 0, TimeSpan.Zero), 50);
		cash.Notiz = "Beleg";
		InMemoryAbrechnungStore store = new(cash);
		var gutscheine = Gutscheine();
		var handler = new SetGutscheinBarentnahme.Handler(Kasse.Fuer(store), gutscheine);
		var (_, error) = await handler.HandleAsync("202601", new(KassenPersonen.Marlene, "cash"), Ct);
		Assert.Null(error);
		Assert.Equal(2, store.Entities.Count);
		Assert.Equal(cash.Datum, store.Entities.Single(b => b.RowKey == "cash").Datum);
		Assert.Equal("Beleg", store.Entities.Single(b => b.RowKey == "cash").Notiz);
		var get = new GetAbrechnung.Handler(Kasse.Fuer(store), gutscheine);
		Assert.Equal("barentnahme", Assert.Single(await get.HandleAsync(new(2025), Ct)).Art);
		Assert.Equal("gutschein", Assert.Single(await get.HandleAsync(new(2026), Ct)).Quelle);
		Assert.Equal(new[] { 2026, 2025 }, await get.HandleJahreAsync(Ct));
		gutscheine.Entities.Add(InMemoryGutscheinStore.Gutschein("202602", cash.Datum));
		var (_, doppelt) = await handler.HandleAsync("202602", new(KassenPersonen.Marlene, "cash"), Ct);
		Assert.Equal("Eine Buchung wurde zwischenzeitlich geändert oder bereits verknüpft. Bitte neu laden.", doppelt);
		Assert.Equal(2, store.Entities.Count);
	}

	[Fact]
	public async Task Person_aendern_und_Loesen_behalten_Gutschein_und_Barentnahme()
	{
		InMemoryAbrechnungStore store = new();
		var gutscheine = Gutscheine();
		var handler = new SetGutscheinBarentnahme.Handler(Kasse.Fuer(store), gutscheine);
		await handler.HandleAsync("202601", new(KassenPersonen.Marlene), Ct);
		var (result, error) = await handler.HandleAsync("202601", new(KassenPersonen.Jakob), Ct);
		Assert.Null(error);
		Assert.Equal(KassenPersonen.Jakob, result!.PrivatPerson);
		Assert.Equal(KassenPersonen.Jakob, Assert.Single(store.Entities, b => b.Art == "barentnahme").Person);
		var (unlinked, unlinkError) = await handler.HandleAsync("202601", new(Loesen: true), Ct);
		Assert.Null(unlinkError);
		Assert.Null(unlinked!.GegenbuchungId);
		Assert.All(store.Entities, b => { Assert.Null(b.GegenbuchungId); Assert.Null(b.PrivatPerson); Assert.Equal(50, b.Betrag); });
		Assert.Equal(2, (await new GetAbrechnung.Handler(Kasse.Fuer(store), gutscheine).HandleAlleAsync(Ct)).Count);
		Assert.Equal("Kundin", Assert.Single(gutscheine.Entities).VerkauftAn);
		// Der freigewordene Anker kann dieselbe Entnahme wieder verknüpfen.
		await handler.HandleAsync("202601", new(KassenPersonen.Jakob, result.GegenbuchungId), Ct);
		Assert.Equal(2, store.Entities.Count);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Konflikt_schreibt_keine_halbe_Verknuepfung(bool vorhandene)
	{
		InMemoryAbrechnungStore store = new() { FailNextTransaction = true };
		if (vorhandene) store.Entities.Add(InMemoryAbrechnungStore.Buchung("cash", "barentnahme", DateTimeOffset.UtcNow, 50));
		var (_, error) = await new SetGutscheinBarentnahme.Handler(Kasse.Fuer(store), Gutscheine())
			.HandleAsync("202601", new(KassenPersonen.Marlene, vorhandene ? "cash" : null), Ct);
		Assert.Equal("Eine Buchung wurde zwischenzeitlich geändert oder bereits verknüpft. Bitte neu laden.", error);
		Assert.Equal(vorhandene ? 1 : 0, store.Entities.Count);
		Assert.All(store.Entities, b => Assert.Null(b.GegenbuchungId));
	}

	[Theory]
	[InlineData("bareinlage", 50, "Marlene Diermair")]
	[InlineData("barentnahme", 49, "Marlene Diermair")]
	[InlineData("barentnahme", 50, "Jakob Wegenschimmel")]
	public async Task Falsche_Art_Betraege_und_Personen_werden_abgelehnt(string art, double betrag, string person)
	{
		var cash = InMemoryAbrechnungStore.Buchung("cash", art, DateTimeOffset.UtcNow, betrag);
		cash.Person = person;
		InMemoryAbrechnungStore store = new(cash);
		var (_, error) = await new SetGutscheinBarentnahme.Handler(Kasse.Fuer(store), Gutscheine())
			.HandleAsync("202601", new(KassenPersonen.Marlene, "cash"), Ct);
		Assert.NotNull(error);
		Assert.Null(Assert.Single(store.Entities).GegenbuchungId);
	}

	[Fact]
	public async Task Fehlender_Gutschein_oder_Person_erzeugen_keine_Buchungen()
	{
		InMemoryAbrechnungStore store = new();
		var handler = new SetGutscheinBarentnahme.Handler(Kasse.Fuer(store), Gutscheine());
		var (_, fehlt) = await handler.HandleAsync("fehlt", new(KassenPersonen.Marlene), Ct);
		var (_, person) = await handler.HandleAsync("202601", new("Unbekannt"), Ct);
		var (_, leer) = await handler.HandleAsync("202601", new(), Ct);
		Assert.Equal(SetGutscheinBarentnahme.Handler.NichtGefunden, fehlt);
		Assert.NotNull(person);
		Assert.NotNull(leer);
		Assert.Empty(store.Entities);
		await handler.HandleAsync("202601", new(Loesen: true), Ct);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task Allgemeine_Aenderung_und_Paarloeschung_duerfen_den_Gutschein_nicht_antasten()
	{
		InMemoryAbrechnungStore store = new();
		var gutscheine = Gutscheine();
		var handler = new SetGutscheinBarentnahme.Handler(Kasse.Fuer(store), gutscheine);
		var (result, _) = await handler.HandleAsync("202601", new(KassenPersonen.Marlene), Ct);
		var update = new UpdateAbrechnungEintrag.Handler(Kasse.Fuer(store), NullLogger<UpdateAbrechnungEintrag.Handler>.Instance);
		var command = new BuchungsCommand("einnahme", "2026-12-01", "Falsch", null, "Falsch", 1, 100, 100, true, null, null);
		var (_, fehler) = await update.HandleAsync(new(result!.Id), command, Ct);
		Assert.NotNull(fehler);
		var (_, betragFehler) = await update.HandleAsync(new(result.GegenbuchungId!),
			command with { Art = "barentnahme", Person = KassenPersonen.Marlene }, Ct);
		Assert.NotNull(betragFehler);
		var delete = new DeleteAbrechnungEintrag.Handler(Kasse.Fuer(store));
		foreach (string id in new[] { result.Id, result.GegenbuchungId! })
		{
			var (deleted, error) = await delete.HandleAsync(new(id, true), Ct);
			Assert.False(deleted);
			Assert.Equal("Der Gutschein bleibt erhalten. Bitte zuerst die Verknüpfung lösen, danach kann die Barentnahme gelöscht werden.", error);
		}
		await handler.HandleAsync("202601", new(Loesen: true), Ct);
		var (cashDeleted, cashError) = await delete.HandleAsync(new(result.GegenbuchungId!), Ct);
		Assert.True(cashDeleted);
		Assert.Null(cashError);
		Assert.Equal("gutschein", Assert.Single(await new GetAbrechnung.Handler(Kasse.Fuer(store), gutscheine).HandleAlleAsync(Ct)).Quelle);
	}
}
