using System.Text.RegularExpressions;

namespace DashboardApi.Features.Website;

// Both the Veranstaltung body and the Unterseite markdown fields are rendered
// by the website without sanitization, so neither may carry HTML (only real
// tag openings like "<b" or "</"), images or reference links; links, where
// allowed, must use https.
internal static class WebMarkdown
{
	public static void Pruefe(string text, bool linksErlaubt, string nachricht)
	{
		var unsicher = Regex.IsMatch(text, @"<[a-zA-Z/!?]|!\[|^\s*\[.+\]:", RegexOptions.Multiline) ||
			Regex.IsMatch(text, linksErlaubt ? @"\]\s*\((?!https://)" : @"\]\s*\(");
		if (unsicher) throw new Eingabefehler(nachricht);
	}
}
