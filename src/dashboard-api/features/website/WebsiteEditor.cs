using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Azure;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Website;

public sealed class WebsiteEditor(WebsiteEditor.Handler<Veranstaltung> veranstaltungen,
	WebsiteEditor.Handler<Unterseite> seiten, ILogger<WebsiteEditor> logger)
{
	public sealed record Command<T>(string Id, int Version, string? Basis, T? Inhalt, byte[]? Bild);
	public sealed record Eintrag<T>(int Version, T Inhalt, string Von, DateTimeOffset Am, string? Commit, string Aktion);
	public sealed record Result<T>(string Id, int Version, string? Basis, T Inhalt, string Status,
		List<Eintrag<T>> Verlauf, T? GitStand);
	private sealed record Principal(string IdentityProvider, string UserId, string[] UserRoles);

	internal static Autor? Benutzer(string? header, AppConfig app)
	{
		if (string.IsNullOrEmpty(header)) return null;
		try
		{
			var user = JsonSerializer.Deserialize<Principal>(Convert.FromBase64String(header), JsonSerialization.Options);
			return user is { IdentityProvider: "github", UserId.Length: > 0, UserRoles: not null } &&
				user.UserRoles.Any(r => r is "admin" or "collaborator")
				? app.Users.GetValueOrDefault(user.UserId) : null;
		}
		catch (Exception e) when (e is FormatException or JsonException) { return null; }
	}

	[Function("website-veranstaltungen")]
	public Task<HttpResponseData> Veranstaltungen(
		[HttpTrigger(AuthorizationLevel.Function, "get", "put", "post", Route = "website/veranstaltungen")] HttpRequestData req)
		=> Run(req, veranstaltungen);

	[Function("website-seiten")]
	public Task<HttpResponseData> Seiten(
		[HttpTrigger(AuthorizationLevel.Function, "get", "put", "post", Route = "website/seiten")] HttpRequestData req)
		=> Run(req, seiten);

	private async Task<HttpResponseData> Run<T>(HttpRequestData req, Handler<T> handler) where T : class, IWebInhalt<T>
	{
		var ct = req.FunctionContext.CancellationToken;
		Task<HttpResponseData> Fehler(HttpStatusCode code, string text) =>
			ProblemDetailsResponses.CreateAsync(req, code, code.ToString(), text);
		try
		{
			string? config = Environment.GetEnvironmentVariable(EnvironmentVariables.WebsiteGitHubApp);
			if (string.IsNullOrWhiteSpace(config))
				return await Fehler(HttpStatusCode.ServiceUnavailable, "Die GitHub App für die Website ist noch nicht eingerichtet.");
			var app = JsonSerializer.Deserialize<AppConfig>(config, JsonSerialization.Options)!;
			var autor = Benutzer(req.Headers.TryGetValues("x-ms-client-principal", out var headers) ? headers.FirstOrDefault() : null, app);
			if (autor is null) return await Fehler(HttpStatusCode.Forbidden, "Für dieses Konto ist kein Website-Zugriff eingerichtet.");
			var response = req.CreateResponse(HttpStatusCode.OK);
			response.Headers.Add("Cache-Control", "private, no-store");
			if (req.Method == "GET")
			{
				if (req.Query["bild"] is string path)
				{
					response.Headers.Add("Content-Type", "image/jpeg");
					response.Headers.Add("X-Content-Type-Options", "nosniff");
					await response.WriteBytesAsync(await handler.Bild(path, ct), ct);
				}
				else await response.WriteAsJsonAsync(await handler.Liste(app, ct), ct);
			}
			else
			{
				var (cmd, invalid) = await JsonBodyReader.ReadAsync<Command<T>>(req, $"website-{T.Bereich}", logger, ct);
				if (invalid is not null) return invalid;
				if (cmd is null) throw new Eingabefehler("Inhalt fehlt.");
				if (req.Method == "PUT" && req.Query["upload"] == "1" && cmd.Bild is not null)
				{
					await response.WriteAsJsonAsync(new { src = await handler.Upload(cmd.Bild, ct) }, ct);
					return response;
				}
				await handler.Schreiben(cmd, req.Method == "POST", app, autor, ct);
				await response.WriteAsJsonAsync(new { gespeichert = true }, ct);
			}
			return response;
		}
		catch (Eingabefehler e) { return await Fehler(HttpStatusCode.BadRequest, e.Message); }
		catch (Exception e) when (e is Konflikt or RequestFailedException { Status: 409 } ||
			e is HttpRequestException { StatusCode: HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity })
		{
			return await Fehler(HttpStatusCode.Conflict, "Der Stand hat sich geändert oder GitHub hat die Veröffentlichung abgelehnt. Bitte neu laden und vergleichen.");
		}
		catch (Exception e) when (!ct.IsCancellationRequested)
		{
			logger.LogError("Website-Zugriff fehlgeschlagen: {Typ}, HTTP {Status}", e.GetType().Name, (e as HttpRequestException)?.StatusCode);
			return await Fehler(HttpStatusCode.BadGateway, "Website-Stand konnte nicht bestätigt werden. Bitte neu laden und die Verbindung prüfen.");
		}
	}

	internal sealed class Konflikt : Exception;

	public sealed class Handler<T>(IEntwuerfe<T> store, IWebsiteGit<T> git) where T : class, IWebInhalt<T>
	{
		private static readonly Regex BildMuster = new(@"\A\.\./\.\./images/" + T.Bereich.ToLowerInvariant() + @"/[a-f0-9]{64}\.jpg\z");

		public Task<string> Upload(byte[] bild, CancellationToken ct)
		{
			if (bild is not [0xff, 0xd8, 0xff, .., 0xff, 0xd9] || bild.Length > 2_000_000)
				throw new Eingabefehler("Bitte ein JPEG bis 2 MB auswählen.");
			return store.BildSpeichern(bild, ct);
		}

		public Task<byte[]> Bild(string path, CancellationToken ct) =>
			BildMuster.IsMatch(path) ? store.BildLesen(path, ct) : throw new Eingabefehler("Unbekanntes Bild.");

		// Record the intended commit before moving main. If the function stopped
		// between GitHub and Azure, reconcile against the branch on the next read.
		private async Task<List<Revision<T>>> Verlauf(IEnumerable<Revision<T>> rows, string head, CancellationToken ct)
		{
			var history = rows.OrderByDescending(r => r.Version).ToList();
			if (history.FirstOrDefault() is { Commit: not null, Bestaetigt: false } pending &&
				await git.Enthalten(pending.Commit, head, ct))
			{
				await store.Bestaetigen(pending, ct);
				history[0] = pending with { Bestaetigt = true };
			}
			return history;
		}

		public async Task<List<Result<T>>> Liste(AppConfig app, CancellationToken ct)
		{
			var stand = await git.Lesen(app, ct);
			var rows = (await store.Lesen(ct)).ToLookup(r => r.Id);
			List<Result<T>> list = [];
			foreach (string id in stand.Dateien.Keys.Union(rows.Select(g => g.Key)))
			{
				var history = await Verlauf(rows[id], stand.Head, ct);
				var last = history.FirstOrDefault();
				var datei = stand.Dateien.GetValueOrDefault(id);
				bool entwurf = last is { Bestaetigt: false };
				if (!entwurf && datei is null) continue;
				bool konflikt = entwurf && last!.Basis != datei?.Sha;
				string status = last switch
				{
					_ when konflikt => "Git-Änderung prüfen",
					null => "In Git",
					{ Bestaetigt: true } => await git.Status(last.Commit!, ct),
					{ Commit: null } => "Entwurf",
					_ => "Übertragung offen"
				};
				list.Add(new Result<T>(id, last?.Version ?? 0, datei?.Sha,
					entwurf ? last!.Inhalt : datei!.Inhalt, status,
					history.Select(r => new Eintrag<T>(r.Version, r.Inhalt, r.Von.Name, r.Am, r.Bestaetigt ? r.Commit : null,
						r.Bestaetigt ? "Veröffentlicht" : r.Commit is null ? "Entwurf gespeichert" : "Übertragung gestartet")).ToList(),
					konflikt ? datei?.Inhalt : null));
			}
			return list;
		}

		public async Task Schreiben(Command<T> cmd, bool publish, AppConfig app, Autor autor, CancellationToken ct)
		{
			if (cmd.Id is null || !T.Erlaubt(cmd.Id)) throw new Eingabefehler("Ungültige Adresse.");
			var stand = await git.Lesen(app, ct);
			var history = await Verlauf((await store.Lesen(ct)).Where(r => r.Id == cmd.Id), stand.Head, ct);
			var last = history.FirstOrDefault();
			var datei = stand.Dateien.GetValueOrDefault(cmd.Id);
			var vorhanden = datei?.Inhalt.Bilder().ToHashSet() ?? [];
			if (cmd.Version != (last?.Version ?? 0) || cmd.Basis != datei?.Sha ||
				publish && last is { Bestaetigt: false } && last.Basis != cmd.Basis ||
				last is { Bestaetigt: false, Commit: not null } && last.Am > DateTimeOffset.UtcNow.AddMinutes(-2))
				throw new Konflikt();
			if (!publish)
			{
				var inhalt = cmd.Inhalt ?? throw new Eingabefehler("Inhalt fehlt.");
				if (cmd.Bild is not null)
				{
					string path = await Upload(cmd.Bild, ct);
					inhalt = inhalt.MitTitelbild(path);
					vorhanden.Add(path);
				}
				inhalt.Schreiben(cmd.Id);
				vorhanden.UnionWith(history.SelectMany(r => r.Inhalt.Bilder()));
				foreach (string path in inhalt.Bilder().Except(vorhanden))
					if (!BildMuster.IsMatch(path) || !await store.BildVorhanden(path, ct))
						throw new Eingabefehler("Bitte das Bild erneut auswählen.");
				await store.Anhaengen(new Revision<T>(cmd.Id, cmd.Version + 1, cmd.Basis, inhalt, autor, DateTimeOffset.UtcNow), ct);
				return;
			}

			if (last is not { Bestaetigt: false }) throw new Eingabefehler("Bitte zuerst den Entwurf speichern.");
			var beteiligte = history.TakeWhile(r => !r.Bestaetigt).Where(r => r.Commit is null)
				.Select(r => r.Von);
			var bilder = new List<byte[]>();
			foreach (string path in last.Inhalt.Bilder().Except(vorhanden).Where(path => BildMuster.IsMatch(path)))
				bilder.Add(await Bild(path, ct));
			string sha = await git.Commit(stand, cmd.Id, last.Inhalt.Schreiben(cmd.Id), bilder, autor, app.Bot, beteiligte, ct);
			var revision = last with { Version = cmd.Version + 1, Von = autor, Am = DateTimeOffset.UtcNow, Commit = sha };
			await store.Anhaengen(revision, ct);
			await git.Push(sha, ct);
			await store.Bestaetigen(revision, ct);
		}
	}
}
