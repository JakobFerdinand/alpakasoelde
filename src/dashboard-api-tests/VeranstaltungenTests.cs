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
		Assert.Equal(Anna, Veranstaltungen.Benutzer(Header("id-1", "collaborator"), App));
		Assert.Null(Veranstaltungen.Benutzer(Header("id-1", "authenticated"), App));
		Assert.Null(Veranstaltungen.Benutzer(Header("unknown", "admin"), App));
		Assert.Null(Veranstaltungen.Benutzer(null, App));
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
		var git = new WebsiteGit(http);
		var stand = new Stand("parent", "base", []);
		string sha = await git.Commit(stand, "hoffest", "Text", [1, 2], Max, App.Bot, [Max, Anna, Anna], ct);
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
		var store = new Speicher();
		var git = new Git();
		var handler = new Veranstaltungen.Handler(store, git);
		var data = new Veranstaltung { Title = "Hoffest", Start = "2027-05-01T12:00", Summary = "Einladung" };
		var cmd = new Veranstaltungen.Command("hoffest", 0, null, data, null);
		await handler.Schreiben(cmd, false, App, Anna, ct);
		await Assert.ThrowsAsync<Veranstaltungen.Konflikt>(() => handler.Schreiben(cmd, false, App, Max, ct));
		await handler.Schreiben(cmd with { Version = 1, Inhalt = data with { Price = "frei" } }, false, App, Anna, ct);
		Assert.Empty(git.Pushes);
		var publish = cmd with { Version = 2, Inhalt = null };
		await handler.Schreiben(publish, true, App, Max, ct);
		Assert.Equal(Max, git.Author);
		Assert.Equal(App.Bot, git.Bot);
		Assert.Equal("content(website): veröffentliche veranstaltung hoffest\n\nCo-authored-by: Anna <123+anna@users.noreply.github.com>", git.Message);
		await Assert.ThrowsAsync<Veranstaltungen.Konflikt>(() => handler.Schreiben(publish, true, App, Max, ct));
		Assert.Equal("commit", Assert.Single(git.Pushes));
		Assert.True(store.Rows.Last().Bestaetigt);
	}

	private sealed class Speicher : IEntwuerfe
	{
		public List<Revision> Rows { get; } = [];
		public Task<List<Revision>> Lesen(CancellationToken ct) => Task.FromResult(Rows);
		public Task Anhaengen(Revision revision, CancellationToken ct)
		{
			Rows.Add(revision);
			return Task.CompletedTask;
		}
		public Task Bestaetigen(Revision revision, CancellationToken ct)
		{
			Rows[^1] = revision with { Bestaetigt = true };
			return Task.CompletedTask;
		}
		public Task<string> BildSpeichern(byte[] jpeg, CancellationToken ct) => throw new NotSupportedException();
		public Task<byte[]> BildLesen(string path, CancellationToken ct) => throw new NotSupportedException();
	}

	private sealed class Git : IWebsiteGit
	{
		public Autor? Author;
		public Autor? Bot;
		public string? Message;
		public List<string> Pushes { get; } = [];
		public Task<Stand> Lesen(AppConfig app, CancellationToken ct) => Task.FromResult(new Stand("head", "tree", []));
		public Task<string> Commit(Stand stand, string id, string markdown, byte[]? bild, Autor autor, Autor bot,
			IEnumerable<Autor> mitarbeiter, CancellationToken ct)
		{
			Author = autor;
			Bot = bot;
			Message = WebsiteGit.Nachricht(id, autor, mitarbeiter);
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
