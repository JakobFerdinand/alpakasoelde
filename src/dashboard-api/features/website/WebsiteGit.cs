using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DashboardApi.Shared;

namespace DashboardApi.Features.Website;

public sealed record Autor(string Name, string Email);
public sealed record AppConfig(string ClientId, long InstallationId, string PrivateKey, Autor Bot,
	Dictionary<string, Autor> Users);
public sealed record Datei<T>(string Sha, T Inhalt);
public sealed record Stand<T>(string Head, string Tree, Dictionary<string, Datei<T>> Dateien);

public interface IWebsiteGit<T>
{
	Task<Stand<T>> Lesen(AppConfig app, CancellationToken ct);
	Task<string> Commit(Stand<T> stand, string id, string text, IEnumerable<byte[]> bilder, Autor autor, Autor bot,
		IEnumerable<Autor> mitarbeiter, CancellationToken ct);
	Task Push(string sha, CancellationToken ct);
	Task<bool> Enthalten(string sha, string head, CancellationToken ct);
	Task<string> Status(string sha, CancellationToken ct);
}

public sealed class WebsiteGit<T>(HttpClient http) : IWebsiteGit<T> where T : IWebInhalt<T>
{
	private const string Repo = "repos/JakobFerdinand/alpakasoelde/";
	private static readonly string Bereich = T.Bereich.ToLowerInvariant();
	private static readonly string Ordner = $"src/website/src/content/{Bereich}";

	private async Task<JsonElement> Request(HttpMethod method, string url, object? body, CancellationToken ct)
	{
		using var request = new HttpRequestMessage(method, url);
		if (body is not null) request.Content = JsonContent.Create(body);
		using var response = await http.SendAsync(request, ct);
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadFromJsonAsync<JsonElement>(ct);
	}

	private static string Jwt(AppConfig app)
	{
		long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
		string header = System.Buffers.Text.Base64Url.EncodeToString("""{"alg":"RS256","typ":"JWT"}"""u8);
		string payload = System.Buffers.Text.Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(
			new { iss = app.ClientId, iat = now - 60, exp = now + 540 }));
		using var rsa = RSA.Create();
		rsa.ImportFromPem(app.PrivateKey);
		byte[] signature = rsa.SignData(Encoding.ASCII.GetBytes($"{header}.{payload}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
		return $"{header}.{payload}.{System.Buffers.Text.Base64Url.EncodeToString(signature)}";
	}

	public async Task<Stand<T>> Lesen(AppConfig app, CancellationToken ct)
	{
		http.BaseAddress = new Uri("https://api.github.com/");
		http.DefaultRequestHeaders.UserAgent.ParseAdd("alpakasoelde-cms/1.0");
		http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Jwt(app));
		var token = await Request(HttpMethod.Post, $"app/installations/{app.InstallationId}/access_tokens",
			new { repositories = new[] { "alpakasoelde" }, permissions = new { contents = "write", actions = "read" } }, ct);
		http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.GetProperty("token").GetString());
		var head = await Request(HttpMethod.Get, Repo + "git/commits/" +
			(await Request(HttpMethod.Get, Repo + "git/ref/heads/main", null, ct)).GetProperty("object").GetProperty("sha").GetString(), null, ct);
		string sha = Sha(head);
		var files = await Request(HttpMethod.Get, $"{Repo}contents/{Ordner}?ref={sha}", null, ct);
		var dateien = new Dictionary<string, Datei<T>>();
		foreach (var file in files.EnumerateArray())
		{
			string name = file.GetProperty("name").GetString()!;
			if (!name.EndsWith(T.Endung, StringComparison.Ordinal)) continue;
			string id = Path.GetFileNameWithoutExtension(name);
			if (!T.Erlaubt(id)) continue;
			string blob = Sha(file);
			var data = await Request(HttpMethod.Get, Repo + "git/blobs/" + blob, null, ct);
			string text = Encoding.UTF8.GetString(Convert.FromBase64String(data.GetProperty("content").GetString()!));
			dateien.Add(id, new Datei<T>(blob, T.Lesen(text)));
		}
		return new Stand<T>(sha, Sha(head.GetProperty("tree")), dateien);
	}

	private static string Sha(JsonElement obj) => obj.GetProperty("sha").GetString()!;

	internal static string Nachricht(string id, Autor autor, IEnumerable<Autor> mitarbeiter)
	{
		var trailers = mitarbeiter.Where(a => !a.Email.Equals(autor.Email, StringComparison.OrdinalIgnoreCase))
			.DistinctBy(a => a.Email, StringComparer.OrdinalIgnoreCase)
			.Select(a => $"Co-authored-by: {a.Name} <{a.Email}>");
		return $"content(website): veröffentliche {T.Bezeichnung} {id}\n\n{string.Join('\n', trailers)}".TrimEnd();
	}

	public async Task<string> Commit(Stand<T> stand, string id, string text, IEnumerable<byte[]> bilder, Autor autor, Autor bot,
		IEnumerable<Autor> mitarbeiter, CancellationToken ct)
	{
		if (!T.Erlaubt(id)) throw new Eingabefehler("Ungültige Adresse.");
		List<object> changes = [new { path = $"{Ordner}/{id}{T.Endung}", mode = "100644", type = "blob", content = text }];
		foreach (byte[] bild in bilder)
		{
			var blob = await Request(HttpMethod.Post, Repo + "git/blobs", new { content = Convert.ToBase64String(bild), encoding = "base64" }, ct);
			string name = Convert.ToHexStringLower(SHA256.HashData(bild));
			changes.Add(new { path = $"src/website/src/images/{Bereich}/{name}.jpg", mode = "100644", type = "blob", sha = Sha(blob) });
		}
		var tree = await Request(HttpMethod.Post, Repo + "git/trees", new { base_tree = stand.Tree, tree = changes }, ct);
		if (Sha(tree) == stand.Tree) throw new Eingabefehler("Es gibt keine Änderungen zu veröffentlichen.");
		var commit = await Request(HttpMethod.Post, Repo + "git/commits", new
		{
			message = Nachricht(id, autor, mitarbeiter), tree = Sha(tree), parents = new[] { stand.Head },
			author = autor, committer = bot
		}, ct);
		return Sha(commit);
	}

	public async Task Push(string sha, CancellationToken ct) =>
		await Request(HttpMethod.Patch, Repo + "git/refs/heads/main", new { sha, force = false }, ct);

	public async Task<bool> Enthalten(string sha, string head, CancellationToken ct)
	{
		var result = await Request(HttpMethod.Get, $"{Repo}compare/{sha}...{head}?per_page=1", null, ct);
		return result.GetProperty("status").GetString() is "ahead" or "identical";
	}

	public async Task<string> Status(string sha, CancellationToken ct)
	{
		var result = await Request(HttpMethod.Get,
			$"{Repo}actions/workflows/build-and-deploy-website.yml/runs?event=push&head_sha={sha}&per_page=1", null, ct);
		var runs = result.GetProperty("workflow_runs");
		if (runs.GetArrayLength() == 0) return "Status offen";
		return runs[0].GetProperty("conclusion").GetString() switch
		{
			"success" => "Online", null => "Wird veröffentlicht", _ => "Deployment fehlgeschlagen"
		};
	}
}
