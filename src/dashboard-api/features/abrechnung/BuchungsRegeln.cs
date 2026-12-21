using System.Reflection;
using System.Text.Json;

namespace DashboardApi.Features.Abrechnung;

/// <summary>
/// Der Regelkatalog der Buchungen (Kassen-Personen und deutscher Wortlaut jeder Regel),
/// geladen aus <c>buchungsregeln.json</c>. Das Dashboard importiert dieselbe Datei für
/// seine sofortige Rückmeldung, darum gibt es den Wortlaut nur dort.
/// </summary>
public static class BuchungsRegeln
{
	private sealed record Katalog(string[] Personen, Dictionary<string, string> Meldungen);

	private static readonly Katalog Daten = Lade();

	public static IReadOnlyList<string> Personen => Daten.Personen;

	public static IReadOnlyCollection<string> Regeln => Daten.Meldungen.Keys;

	/// <summary>Der Wortlaut einer Regel; eine unbekannte Regel ist ein Programmierfehler.</summary>
	public static string Meldung(string regel) => Daten.Meldungen[regel];

	private static Katalog Lade()
	{
		using Stream stream = typeof(BuchungsRegeln).Assembly.GetManifestResourceStream("buchungsregeln.json")
			?? throw new InvalidOperationException("Der Regelkatalog buchungsregeln.json ist nicht eingebettet.");
		return JsonSerializer.Deserialize<Katalog>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
			?? throw new InvalidOperationException("Der Regelkatalog buchungsregeln.json ist leer.");
	}
}
