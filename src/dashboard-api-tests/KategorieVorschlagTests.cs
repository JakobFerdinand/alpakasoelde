using System.Net;
using System.Text;
using System.Text.Json;
using DashboardApi.Features.Abrechnung;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace DashboardApi.Tests;

public sealed class KategorieVorschlagTests
{
	private static AbrechnungEntity Ausgabe(string bezeichnung, string? kategorie, int tag = 1) => new()
	{
		Art = "ausgabe",
		Datum = new DateTimeOffset(2026, 1, tag, 0, 0, 0, TimeSpan.Zero),
		Bezeichnung = bezeichnung,
		Kategorie = kategorie,
		Betrag = 10,
		Person = "Claudia Geheim",
		PrivatPerson = "Max Privat",
		Notiz = "vertrauliche Notiz",
	};

	private static KategorieVorschlag.Handler Handler(Modell modell, IReadOnlyDictionary<string, string?>? settings = null, params AbrechnungEntity[] seed)
	{
		IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>
		{
			["DecisionEndpoint"] = "https://modell.example/",
			["DecisionApiKey"] = "schluessel",
			["DecisionDeployment"] = "decision",
		}).Build();
		return new(new InMemoryAbrechnungStore(seed), new DecisionClient(new HttpClient(modell), configuration), NullLogger<KategorieVorschlag.Handler>.Instance);
	}

	private static Task<KategorieVorschlag.Result> Frage(KategorieVorschlag.Handler handler, string bezeichnung = "Heuballen") =>
		handler.HandleAsync(new KategorieVorschlag.Command(bezeichnung), TestContext.Current.CancellationToken);

	[Fact]
	public async Task Die_gewaehlte_Kategorie_wird_mit_ihrer_Wahrscheinlichkeit_vorgeschlagen()
	{
		Modell modell = new(_ => "Futter");

		var result = await Frage(Handler(modell, null, Ausgabe("Heu", "Futter")));

		Assert.Equal(new KategorieVorschlag.Result("Futter", 0.9), result);
		Assert.Equal("https://modell.example/providers/microsoft/v1/systemone", modell.Uri);
		Assert.Equal("schluessel", modell.ApiKey);
		Assert.Equal("decision", modell.Body.GetProperty("model").GetString());
		Assert.Equal("Heuballen", modell.Body.GetProperty("state").GetString());
		Assert.Equal("choice", modell.Frage.GetProperty("type").GetString());
	}

	[Fact]
	public async Task Nur_Bezeichnungen_und_Kategorien_der_Ausgaben_gehen_an_das_Modell()
	{
		Modell modell = new(_ => "Futter");
		AbrechnungEntity einnahme = Ausgabe("Fuehrung", "Einnahmenkategorie");
		einnahme.Art = "einnahme";

		await Frage(Handler(modell, null,
			Ausgabe("Alt", "Futter", 1), Ausgabe("Heu", "Futter", 2), Ausgabe("Heu", "Futter", 3),
			Ausgabe("Stroh", "Futter", 4), Ausgabe("Kraftfutter", "Futter", 5),
			Ausgabe("Impfung", "Tierarzt"), Ausgabe("Ohne", null), einnahme));

		JsonElement criteria = modell.Frage.GetProperty("criteria");
		Assert.Equal(3, criteria.EnumerateObject().Count());
		Assert.Equal("Beispiele: Kraftfutter; Stroh; Heu", criteria.GetProperty("Futter").GetString());
		Assert.Equal("Beispiele: Impfung", criteria.GetProperty("Tierarzt").GetString());
		Assert.DoesNotContain("Geheim", modell.Raw);
		Assert.DoesNotContain("Privat", modell.Raw);
		Assert.DoesNotContain("vertraulich", modell.Raw);
	}

	[Fact]
	public async Task Keine_passende_Kategorie_ergibt_null_auch_wenn_eine_Kategorie_so_heisst()
	{
		Modell modell = new(criteria => criteria[^1]);

		var result = await Frage(Handler(modell, null, Ausgabe("Heu", "Keine davon")));

		Assert.Null(result.Kategorie);
		Assert.Equal(2, modell.Frage.GetProperty("criteria").EnumerateObject().Count());
		Assert.Equal("Beispiele: Heu", modell.Frage.GetProperty("criteria").GetProperty("Keine davon").GetString());
	}

	[Fact]
	public async Task Hoechstens_255_Optionen_die_haeufigsten_Kategorien_zuerst()
	{
		Modell modell = new(_ => "Oft");
		AbrechnungEntity[] seed = [.. Enumerable.Range(0, 300).Select(i => Ausgabe("x", $"K{i}")), Ausgabe("a", "Oft"), Ausgabe("b", "Oft")];

		var result = await Frage(Handler(modell, null, seed));

		Assert.Equal("Oft", result.Kategorie);
		Assert.Equal(255, modell.Frage.GetProperty("criteria").EnumerateObject().Count());
	}

	[Fact]
	public async Task Ohne_Kategorien_oder_Bezeichnung_wird_das_Modell_nicht_gefragt()
	{
		Modell modell = new(_ => "Futter");

		Assert.Null((await Frage(Handler(modell))).Kategorie);
		Assert.Null((await Frage(Handler(modell, null, Ausgabe("Heu", "Futter")), "  ")).Kategorie);
		Assert.Null(modell.Uri);
	}

	[Fact]
	public async Task Ohne_Einstellungen_gibt_es_keinen_Vorschlag()
	{
		Modell modell = new(_ => "Futter");

		var result = await Frage(Handler(modell, new Dictionary<string, string?> { ["DecisionApiKey"] = "" }, Ausgabe("Heu", "Futter")));

		Assert.Null(result.Kategorie);
		Assert.Null(modell.Uri);
	}

	[Theory]
	[InlineData(HttpStatusCode.InternalServerError, "{}")]
	[InlineData(HttpStatusCode.OK, "kein json")]
	[InlineData(HttpStatusCode.OK, "{}")]
	[InlineData(HttpStatusCode.OK, """{"answers":{"kategorie":{"choice":"Erfunden","probabilities":{"Erfunden":1}}}}""")]
	public async Task Ein_Modellfehler_ergibt_keinen_Vorschlag(HttpStatusCode status, string antwort)
	{
		Modell modell = new(_ => "Futter") { Status = status, Antwort = antwort };

		var result = await Frage(Handler(modell, null, Ausgabe("Heu", "Futter")));

		Assert.Equal(new KategorieVorschlag.Result(null, 0), result);
	}

	[Fact]
	public async Task Ein_nicht_erreichbares_Modell_ergibt_keinen_Vorschlag()
	{
		Modell modell = new(_ => throw new HttpRequestException("weg"));

		var result = await Frage(Handler(modell, null, Ausgabe("Heu", "Futter")));

		Assert.Null(result.Kategorie);
	}

	private sealed class Modell(Func<string[], string> wahl) : HttpMessageHandler
	{
		public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;
		public string? Antwort { get; init; }
		public string? Uri { get; private set; }
		public string? ApiKey { get; private set; }
		public string Raw { get; private set; } = "";
		public JsonElement Body { get; private set; }
		public JsonElement Frage => Body.GetProperty("questions").GetProperty("kategorie");

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Uri = request.RequestUri!.ToString();
			ApiKey = request.Headers.GetValues("api-key").Single();
			// Vor dem Lesen: Foundry lehnt Anfragen ohne Content-Length mit 400 ab.
			if (request.Content!.Headers.ContentLength is null) return new HttpResponseMessage(HttpStatusCode.BadRequest);
			Raw = await request.Content.ReadAsStringAsync(cancellationToken);
			Body = JsonDocument.Parse(Raw).RootElement;
			string antwort = Antwort ?? "";
			if (Antwort is null)
			{
				string choice = wahl([.. Frage.GetProperty("criteria").EnumerateObject().Select(option => option.Name)]);
				antwort = JsonSerializer.Serialize(new
				{
					answers = new { kategorie = new { type = "choice", choice, confidence = 0.5, probabilities = new Dictionary<string, double> { [choice] = 0.9 } } },
				});
			}
			return new HttpResponseMessage(Status) { Content = new StringContent(antwort, Encoding.UTF8, "application/json") };
		}
	}
}
