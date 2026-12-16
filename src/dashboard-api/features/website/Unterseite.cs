using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DashboardApi.Shared;

namespace DashboardApi.Features.Website;

// Each content type owns its Git paths, serialization and editable image references.
public interface IWebInhalt<T>
{
	static abstract string Bereich { get; }
	static abstract string Endung { get; }
	static abstract string Bezeichnung { get; }
	static abstract bool Erlaubt(string id);
	static abstract T Lesen(string text);
	string Schreiben(string id);
	IEnumerable<string> Bilder();
	T MitTitelbild(string path) => throw new Eingabefehler("Bitte Bilder einzeln hochladen.");
}

public sealed record Seitenfoto(string Src, string Alt, int Position, string? Label = null, string? Title = null, string? Text = null);
public sealed record Detail(string Label, string Text);
public sealed record Ausflugstipp(string Before, string Link, string Url, string After);

// Details and Tips are only read for old drafts and revisions.
public sealed record Unterseite(string Title, string Description, string Seo, Seitenfoto Hero,
	string Heading, string[]? Paragraphs, string Eyebrow, Seitenfoto[] Slides,
	Seitenfoto? Closing = null, string? Button = null, Detail[]? Details = null,
	string? TipHeading = null, Ausflugstipp[]? Tips = null,
	string? Beschreibung = null, string? Ausflugstipps = null) : IWebInhalt<Unterseite>
{
	public static string Bereich => "Seiten";
	public static string Endung => ".json";
	public static string Bezeichnung => "seite";
	public static bool Erlaubt(string id) => id is "alpaka-wanderungen" or "produkte" or "wollverarbeitung";

	private static readonly JsonSerializerOptions Json = new(JsonSerialization.Options)
	{
		WriteIndented = true,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
		UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
	};

	public static Unterseite Lesen(string text) => JsonSerializer.Deserialize<Unterseite>(text, Json)
		?? throw new JsonException("Leere Unterseite.");

	private IEnumerable<Seitenfoto> Fotos()
	{
		yield return Hero;
		foreach (var slide in Slides) yield return slide;
		if (Closing is not null) yield return Closing;
	}

	public IEnumerable<string> Bilder() => Fotos().Select(f => f.Src);

	public string Schreiben(string id)
	{
		static bool Fehlt(params string?[] values) => values.Any(string.IsNullOrWhiteSpace);
		if (!Erlaubt(id) || Fehlt(Title, Description, Seo, Heading, Eyebrow))
			throw new Eingabefehler("Bitte alle Überschriften und Beschreibungen angeben.");
		if (Slides is not { Length: >= 2 } || (id != "produkte" && Closing is null) ||
			Fotos().Any(f => f is null || Fehlt(f.Src, f.Alt) || f.Position is < 0 or > 100 ||
				!Regex.IsMatch(f.Src, @"\A\.\./\.\./images/(?:impressions|produkte|wanderungen|workshops|seiten)/[\w-]+\.jpe?g\z")))
			throw new Eingabefehler("Bitte mindestens zwei Galeriebilder und für jedes Foto einen gültigen Ausschnitt und eine Bildbeschreibung angeben.");
		if (Details is not null || Tips is not null)
			throw new Eingabefehler("Bitte die alten Details und Ausflugstipps im Seiteneditor übernehmen.");
		if (id == "alpaka-wanderungen")
		{
			if (Paragraphs is not null)
				throw new Eingabefehler("Bitte die Absätze in die Beschreibung übernehmen.");
			if (Fehlt(Button, TipHeading))
				throw new Eingabefehler("Bitte den Buchungsbutton und die Überschrift der Ausflugstipps angeben.");
			if (Fehlt(Beschreibung, Ausflugstipps))
				throw new Eingabefehler("Bitte Beschreibung und Ausflugstipps eingeben.");
			PruefeMarkdown(Beschreibung!);
			PruefeMarkdown(Ausflugstipps!);
		}
		else
		{
			if (Beschreibung is not null || Ausflugstipps is not null || TipHeading is not null || Button is not null)
				throw new Eingabefehler("Markdown, Ausflugstipps und Buchungsbutton sind nur für Wanderungen vorgesehen.");
			if (Paragraphs is not { Length: > 0 } || Paragraphs.Any(string.IsNullOrWhiteSpace))
				throw new Eingabefehler("Bitte mindestens einen Absatz angeben und leere Absätze entfernen.");
			if (id == "produkte" && Slides.Any(s => Fehlt(s.Title, s.Label)))
				throw new Eingabefehler("Bitte für jedes Produkt Titel und Kategorie angeben.");
		}
		return JsonSerializer.Serialize(this, Json) + "\n";
	}

	// Markdown wie der Veranstaltungstext: keine HTML-Tags, keine Bilder, keine
	// Referenzlinks und nur https-Links, denn die Seiten rendern ihn ungefiltert.
	private static void PruefeMarkdown(string text) =>
		WebMarkdown.Pruefe(text, true,
			"Bitte nur Text, Listen und einfache Markdown-Formatierung verwenden; Links nur mit https:// angeben.");
}
