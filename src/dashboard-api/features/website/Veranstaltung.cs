using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace DashboardApi.Features.Website;

public sealed record Kontakt(string? Name, string? Phone)
{
	public Kontakt() : this(null, null) { }
}
public sealed record Titelbild(string Image, string Alt)
{
	public Titelbild() : this("", "") { }
}

public sealed record Veranstaltung : IWebInhalt<Veranstaltung>
{
	public static string Bereich => "Veranstaltungen";
	public static string Endung => ".md";
	public static string Bezeichnung => "veranstaltung";
	public static bool Erlaubt(string id) => id.Length <= 80 && Regex.IsMatch(id, @"\A[a-z0-9]+(?:-[a-z0-9]+)*\z");
	public string Schreiben(string id) => Markdown();
	public IEnumerable<string> Bilder() => Cover is null ? [] : [Cover.Image];
	public Veranstaltung MitTitelbild(string path) => this with { Cover = new Titelbild(path, Cover?.Alt ?? "") };

	public string Title { get; init; } = "";
	public string Summary { get; init; } = "";
	public string Start { get; init; } = "";
	public string? End { get; init; }
	public string? Location { get; init; }
	public string? Price { get; init; }
	public bool Registration { get; init; } = true;
	public string[] Highlights { get; init; } = [];
	public string[] Bring { get; init; } = [];
	public Kontakt? Contact { get; init; }
	public Titelbild? Cover { get; init; }
	[YamlIgnore] public string Body { get; init; } = "";

	private static readonly TimeZoneInfo Wien = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

	public static Veranstaltung Lesen(string markdown)
	{
		string[] parts = markdown.ReplaceLineEndings("\n").Split("\n---\n", 2);
		var yaml = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance)
			.WithDuplicateKeyChecking().Build();
		var v = yaml.Deserialize<Veranstaltung>(parts[0]);
		return v with
		{
			Start = Lokal(v.Start),
			End = v.End is null ? null : Lokal(v.End),
			Body = parts.Length == 2 ? parts[1].Trim() : ""
		};
	}

	private static string Lokal(string iso) =>
		TimeZoneInfo.ConvertTime(DateTimeOffset.Parse(iso, CultureInfo.InvariantCulture), Wien)
			.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);

	private static DateTimeOffset Zeitpunkt(string input)
	{
		if (!DateTime.TryParseExact(input, ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"],
			CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
			|| Wien.IsInvalidTime(local) || Wien.IsAmbiguousTime(local))
			throw new Eingabefehler("Bitte eine eindeutige Uhrzeit in Österreich angeben (Zeitumstellung beachten).");
		return new DateTimeOffset(local, Wien.GetUtcOffset(local));
	}

	// Each key stays on its own line for the pre-build sitemap reader. JSON values
	// are valid YAML flow values, including quoted dates and multiline strings.
	public string Markdown()
	{
		if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(Summary) ||
			Body is null || Highlights is null || Bring is null ||
			Highlights.Concat(Bring).Any(string.IsNullOrWhiteSpace))
			throw new Eingabefehler("Titel, Kurzbeschreibung und ausgefüllte Listenpunkte sind erforderlich.");
		if (Title.Contains('<') || Summary.Contains('<') || Location?.Contains('<') == true)
			throw new Eingabefehler("Bitte nur Text und einfache Markdown-Formatierung ohne HTML, Links oder Bilder verwenden.");
		WebMarkdown.Pruefe(Body, false,
			"Bitte nur Text und einfache Markdown-Formatierung ohne HTML, Links oder Bilder verwenden.");
		if (Cover is not null && (string.IsNullOrWhiteSpace(Cover.Alt) ||
			!Regex.IsMatch(Cover.Image ?? "", @"\A\.\./\.\./images/(?:[\w-]+/)*[\w-]+\.(?:jpe?g|png|webp)\z", RegexOptions.IgnoreCase)))
			throw new Eingabefehler("Bitte ein gültiges Titelbild mit Bildbeschreibung angeben.");
		var start = Zeitpunkt(Start);
		DateTimeOffset? end = string.IsNullOrWhiteSpace(End) ? null : Zeitpunkt(End);
		if (end <= start) throw new Eingabefehler("Das Ende muss nach dem Beginn liegen.");
		var fields = new Dictionary<string, object?>
		{
			["title"] = Title, ["summary"] = Summary,
			["start"] = start.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
			["end"] = end?.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
			["location"] = Location, ["price"] = Price, ["registration"] = Registration,
			["highlights"] = Highlights, ["bring"] = Bring, ["cover"] = Cover,
			["contact"] = Contact
		};
		var options = new JsonSerializerOptions(Shared.JsonSerialization.Options)
		{
			DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
			Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
		};
		var lines = fields.Where(p => p.Value is not (null or "" or string[] { Length: 0 }))
			.Select(p => $"{p.Key}: {JsonSerializer.Serialize(p.Value, options)}");
		return $"---\n{string.Join('\n', lines)}\n---\n\n{Body.Trim()}\n";
	}
}

public sealed class Eingabefehler(string message) : Exception(message);
