using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DashboardApi.Features.Website;

namespace DashboardApi.Tests;

public sealed class VeranstaltungenTests
{
	private static readonly Autor Anna = new("Anna", "123+anna@users.noreply.github.com");
	private static readonly Autor Max = new("Max", "456+max@users.noreply.github.com");
	private static readonly AppConfig App = new("test", 1, "", new("cms[bot]", "bot@example.com"),
		new() { ["id-1"] = Anna, ["id-2"] = Max });

	[Fact]
	public void Zuordnung_braucht_Github_Rolle_und_bekannte_SWA_Id()
	{
		static string Header(string id, string rolle) => Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(
			new { identityProvider = "github", userId = id, userDetails = "Max", userRoles = new[] { rolle } }));
		Assert.Equal(Anna, WebsiteEditor.Benutzer(Header("id-1", "collaborator"), App));
		Assert.Null(WebsiteEditor.Benutzer(Header("id-1", "authenticated"), App));
		Assert.Null(WebsiteEditor.Benutzer(Header("unknown", "admin"), App));
		Assert.Null(WebsiteEditor.Benutzer(null, App));
	}

	[Fact]
	public void Veranstaltung_erlaubt_Vergleiche_aber_keine_Autolinks()
	{
		var termin = new Veranstaltung { Title = "Hof", Summary = "Besuch", Start = "2027-07-01T10:00", Body = "Gewicht < 5 kg" };
		Assert.Contains("Gewicht < 5 kg", termin.Markdown());
		foreach (var body in new[] { "www.foo.de", "https://foo.de", "http://foo.de", "<b>Text</b>" })
			Assert.Throws<Eingabefehler>(() => (termin with { Body = body }).Markdown());
	}

	[Fact]
	public void Markdown_erhaelt_Listen_Kontakt_Bild_und_Wiener_Zeit()
	{
		var eventData = Veranstaltung.Lesen("""
			---
			title: "Hof: Sommer & Winter"
			summary: "Gemeinsam am Hof"
			start: "2027-07-01T10:00:00+02:00"
			end: "2027-12-01T10:00:00+01:00"
			registration: false
			highlights:
			  - "Wolle"
			contact:
			  phone: "+43 123"
			cover:
			  image: "../../images/hero.jpg"
			  alt: "Weide"
			---

			**Willkommen!**
			""");
		var markdown = eventData.Markdown();
		Assert.Contains("start: \"2027-07-01T10:00:00+02:00\"", markdown);
		Assert.Contains("end: \"2027-12-01T10:00:00+01:00\"", markdown);
		var parsed = Veranstaltung.Lesen(markdown);
		Assert.Equal("Wolle", Assert.Single(parsed.Highlights));
		Assert.Equal("+43 123", parsed.Contact?.Phone);
		Assert.Equal("Weide", parsed.Cover?.Alt);
		Assert.False(parsed.Registration);
		Assert.Equal("**Willkommen!**", parsed.Body);
		Assert.Throws<Eingabefehler>(() => (parsed with { End = parsed.Start }).Markdown());
		Assert.Throws<Eingabefehler>(() => (parsed with { Start = "2027-03-28T02:30" }).Markdown());
	}

	[Fact]
	public async Task GitHub_erhaelt_einen_Commit_fuer_Bild_und_Markdown_ohne_Force_Push()
	{
		var ct = TestContext.Current.CancellationToken;
		var transport = new GitHubTransport();
		using var http = new HttpClient(transport) { BaseAddress = new Uri("https://api.github.com/") };
		var git = new WebsiteGit<Veranstaltung>(http);
		var stand = new Stand<Veranstaltung>("parent", "base", []);
		string sha = await git.Commit(stand, "hoffest", "Text", [[1, 2]], Max, App.Bot, [Max, Anna, Anna], ct);
		await git.Push(sha, ct);

		Assert.Equal(2, transport.Requests["trees"].GetProperty("tree").GetArrayLength());
		var commit = transport.Requests["commits"];
		Assert.Equal(Max.Email, commit.GetProperty("author").GetProperty("email").GetString());
		Assert.Equal(App.Bot.Name, commit.GetProperty("committer").GetProperty("name").GetString());
		Assert.Equal("parent", commit.GetProperty("parents")[0].GetString());
		Assert.Equal("trees", commit.GetProperty("tree").GetString());
		Assert.Equal("commits", transport.Requests["main"].GetProperty("sha").GetString());
		Assert.False(transport.Requests["main"].GetProperty("force").GetBoolean());
	}

	private sealed class GitHubTransport : HttpMessageHandler
	{
		public Dictionary<string, JsonElement> Requests { get; } = [];
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
		{
			string route = req.RequestUri!.Segments.Last();
			Requests.Add(route, await req.Content!.ReadFromJsonAsync<JsonElement>(ct));
			return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { sha = route }) };
		}
	}

	[Fact]
	public async Task Gemeinsamer_Entwurf_publiziert_einmal_mit_eindeutigen_Coautoren()
	{
		var ct = TestContext.Current.CancellationToken;
		var store = new Speicher<Veranstaltung>();
		var git = new Git<Veranstaltung>();
		var handler = new WebsiteEditor.Handler<Veranstaltung>(store, git);
		var data = new Veranstaltung { Title = "Hoffest", Start = "2027-05-01T12:00", Summary = "Einladung" };
		var cmd = new WebsiteEditor.Command<Veranstaltung>("hoffest", 0, null, data, null);
		await handler.Schreiben(cmd, false, App, Anna, ct);
		await Assert.ThrowsAsync<WebsiteEditor.Konflikt>(() => handler.Schreiben(cmd, false, App, Max, ct));
		await handler.Schreiben(cmd with { Version = 1, Inhalt = data with { Price = "frei" } }, false, App, Anna, ct);
		Assert.Empty(git.Pushes);
		var publish = cmd with { Version = 2, Inhalt = null };
		await handler.Schreiben(publish, true, App, Max, ct);
		Assert.Equal(Max, git.Author);
		Assert.Equal(App.Bot, git.Bot);
		Assert.Equal("content(website): veröffentliche veranstaltung hoffest\n\nCo-authored-by: Anna <123+anna@users.noreply.github.com>", git.Message);
		await Assert.ThrowsAsync<WebsiteEditor.Konflikt>(() => handler.Schreiben(publish, true, App, Max, ct));
		Assert.Equal("commit", Assert.Single(git.Pushes));
		Assert.True(store.Rows.Last().Bestaetigt);
	}

	[Fact]
	public async Task Seiten_sind_fest_vorgegeben_und_veroeffentlichen_neue_Fotos_einmal()
	{
		var ct = TestContext.Current.CancellationToken;
		var store = new Speicher<Unterseite>();
		var git = new Git<Unterseite>();
		var handler = new WebsiteEditor.Handler<Unterseite>(store, git);
		var foto = new Seitenfoto("../../images/produkte/Polster.jpg", "Polster", 50, "Hofladen", "Polster");
		var seite = new Unterseite("Produkte", "Einleitung", "Beschreibung", foto, "Hofladen",
			null, "Galerie", [foto, foto with { Src = "../../images/produkte/Strickgabel.jpeg" }], Beschreibung: "**Text**");
		git.Dateien.Add("produkte", new Datei<Unterseite>("v1", seite));
		var neu = foto with { Src = $"../../images/seiten/{new string('a',64)}.jpg" };
		var cmd = new WebsiteEditor.Command<Unterseite>("produkte", 0, "v1",
			seite with { Hero = neu, Slides = [neu, foto] }, null);
		await Assert.ThrowsAsync<Eingabefehler>(() => handler.Schreiben(cmd with { Id = "andere" }, false, App, Anna, ct));
		await Assert.ThrowsAsync<WebsiteEditor.Konflikt>(() => handler.Schreiben(cmd with { Basis = "alt" }, false, App, Anna, ct));
		await Assert.ThrowsAsync<Eingabefehler>(() => handler.Schreiben(cmd with
		{
			Inhalt = seite with { Hero = foto with { Src = "../../images/produkte/fremd.jpg" } }
		}, false, App, Anna, ct));
		await handler.Schreiben(cmd, false, App, Anna, ct);
		var gespeichert = Assert.Single(await handler.Liste(App, ct));
		Assert.Equal("Entwurf", gespeichert.Status);
		Assert.Equal(neu, Unterseite.Lesen(gespeichert.Inhalt.Schreiben("produkte")).Slides[0]);
		await handler.Schreiben(cmd with { Version = 1, Inhalt = null }, true, App, Max, ct);
		Assert.Equal(1, git.Bilder);
		Assert.Single(git.Pushes);
		Assert.Contains("seite produkte", git.Message);
		Assert.Contains("Co-authored-by: Anna", git.Message);
	}

	private sealed class Speicher<T> : IEntwuerfe<T>
	{
		public List<Revision<T>> Rows { get; } = [];
		public Task<List<Revision<T>>> Lesen(CancellationToken ct) => Task.FromResult(Rows);
		public Task Anhaengen(Revision<T> revision, CancellationToken ct)
		{
			Rows.Add(revision);
			return Task.CompletedTask;
		}
		public Task Bestaetigen(Revision<T> revision, CancellationToken ct)
		{
			Rows[^1] = revision with { Bestaetigt = true };
			return Task.CompletedTask;
		}
		public Task<string> BildSpeichern(byte[] jpeg, CancellationToken ct) => throw new NotSupportedException();
		public Task<bool> BildVorhanden(string path, CancellationToken ct) => Task.FromResult(true);
		public Task<byte[]> BildLesen(string path, CancellationToken ct) => Task.FromResult(new byte[] { 1, 2 });
	}

	private sealed class Git<T> : IWebsiteGit<T> where T : IWebInhalt<T>
	{
		public Autor? Author;
		public Autor? Bot;
		public string? Message;
		public List<string> Pushes { get; } = [];
		public Dictionary<string, Datei<T>> Dateien { get; } = [];
		public int Bilder;
		public Task<Stand<T>> Lesen(AppConfig app, CancellationToken ct) => Task.FromResult(new Stand<T>("head", "tree", Dateien));
		public Task<string> Commit(Stand<T> stand, string id, string text, IEnumerable<byte[]> bilder, Autor autor, Autor bot,
			IEnumerable<Autor> mitarbeiter, CancellationToken ct)
		{
			Author = autor;
			Bot = bot;
			Bilder = bilder.Count();
			Message = WebsiteGit<T>.Nachricht(id, autor, mitarbeiter);
			return Task.FromResult("commit");
		}
		public Task Push(string sha, CancellationToken ct)
		{
			Pushes.Add(sha);
			return Task.CompletedTask;
		}
		public Task<bool> Enthalten(string sha, string head, CancellationToken ct) => Task.FromResult(Pushes.Contains(sha));
		public Task<string> Status(string sha, CancellationToken ct) => Task.FromResult("Online");
	}
}
