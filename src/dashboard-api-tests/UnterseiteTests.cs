using DashboardApi.Features.Website;

namespace DashboardApi.Tests;

public sealed class UnterseiteTests
{
	private static readonly Seitenfoto Foto = new("../../images/wanderungen/Wanderung.jpg", "Weide", 50);

	private static Unterseite Wanderungen(string beschreibung, string ausflugstipps) => new(
		"Alpaka-Wanderungen", "Einleitung", "Beschreibung", Foto, "Details", null, "Galerie",
		[Foto, Foto with { Src = "../../images/wanderungen/Wanderung2.jpg" }], Closing: Foto,
		Button: "Jetzt Alpaka-Tour buchen", TipHeading: "Ausflugstipps",
		Beschreibung: beschreibung, Ausflugstipps: ausflugstipps);

	[Fact]
	public void Wanderungen_speichern_Markdown_mit_Https_Link_und_Liste()
	{
		var seite = Wanderungen(
			"Ein **schöner** Ausflug.\n\n- **Dauer:** ca. 2 Stunden\n- Preis",
			"Erst die [Burgschänke](https://www.burg-frauenstein.com/), dann nach Hause.");
		var json = seite.Schreiben("alpaka-wanderungen");
		Assert.DoesNotContain("paragraphs", json);
		Assert.DoesNotContain("\"details\"", json);
		Assert.DoesNotContain("tips\"", json);
		var gelesen = Unterseite.Lesen(json);
		Assert.Equal(seite.Beschreibung, gelesen.Beschreibung);
		Assert.Equal(seite.Ausflugstipps, gelesen.Ausflugstipps);
	}

	[Fact]
	public void Wanderungen_lehnen_Html_und_Unsichere_Links_ab()
	{
		var seite = Wanderungen("Text", "Tipp mit [Link](http://www.example.com/).");
		Assert.Throws<Eingabefehler>(() => seite.Schreiben("alpaka-wanderungen"));
		Assert.Throws<Eingabefehler>(() => Wanderungen("Text", "Tipp mit <b>HTML</b>.")
			.Schreiben("alpaka-wanderungen"));
		Assert.Throws<Eingabefehler>(() => Wanderungen("Text", "Bild ![Alpaka](https://www.example.com/a.jpg).")
			.Schreiben("alpaka-wanderungen"));
		Assert.Throws<Eingabefehler>(() => Wanderungen("", "Text").Schreiben("alpaka-wanderungen"));
	}

	[Fact]
	public void Wanderungen_erlauben_Spitze_Klammer_als_Text_und_Anfuehrungszeichen_im_Link()
	{
		var seite = Wanderungen("Kinder unter < 5 kg wandern kostenlos.",
			"Erst die [Burgschänke](https://www.burg-frauenstein.com/?tag=\"wanderung\") besuchen.");
		// Das Ausschöpfen der Anführungszeichen überlässt die Validierung dem
		// Rendern: marked encodiert sie, der Test dafür liegt in der Website.
		seite.Schreiben("alpaka-wanderungen");
	}

	[Fact]
	public void Produkte_verlangen_weiterhin_Absaetze()
	{
		var seite = new Unterseite("Produkte", "Einleitung", "Beschreibung", Foto, "Hofladen", null,
			"Galerie", [Foto, Foto with { Src = "../../images/produkte/Strickgabel.jpeg" }]);
		Assert.Throws<Eingabefehler>(() => seite.Schreiben("produkte"));
	}

	[Fact]
	public void Alte_Entwuerfe_mit_Absaetzen_und_Tipps_bleiben_lesbar()
	{
		const string json = """
			{
				"title": "Alpaka-Wanderungen",
				"description": "Einleitung",
				"seo": "Beschreibung",
				"hero": { "src": "../../images/wanderungen/Wanderung.jpg", "alt": "Weide", "position": 50 },
				"heading": "Details",
				"paragraphs": ["Bei einer gemütlichen Runde lernen die Gäste die Tiere kennen."],
				"button": "Jetzt Alpaka-Tour buchen",
				"tipHeading": "Ausflugstipps",
				"tips": [{ "before": "Erst die", "link": "Burgschänke", "url": "https://www.burg-frauenstein.com/", "after": "." }],
				"eyebrow": "Galerie",
				"slides": [
					{ "src": "../../images/wanderungen/Wanderung.jpg", "alt": "Weide", "position": 50 },
					{ "src": "../../images/wanderungen/Wanderung2.jpg", "alt": "Wiese", "position": 50 }
				],
				"closing": { "src": "../../images/wanderungen/Wanderung.jpg", "alt": "Weide", "position": 50 }
			}
			""";
		var seite = Unterseite.Lesen(json);
		Assert.Equal("Bei einer gemütlichen Runde lernen die Gäste die Tiere kennen.", Assert.Single(seite.Paragraphs!));
		Assert.Equal("Burgschänke", Assert.Single(seite.Tips!).Link);
	}
}
