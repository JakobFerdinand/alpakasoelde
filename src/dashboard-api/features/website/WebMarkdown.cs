using System.Text.RegularExpressions;

namespace DashboardApi.Features.Website;

// Validate both Markdown formats before saving a draft or publishing it.
internal static class WebMarkdown
{
	public static void Pruefe(string text, bool linksErlaubt, string nachricht)
	{
		if (Regex.IsMatch(text, @"<[a-zA-Z/!?]|!\[|^\s*\[.+\]:", RegexOptions.Multiline) ||
			Regex.IsMatch(text, linksErlaubt ? @"\]\s*\((?!https://)" : @"\]\s*\("))
			throw new Eingabefehler(nachricht);

		// GFM turns bare URLs into links. A URL used as an explicit HTTPS
		// link's label (e.g. Tiptap's [www.foo.de](https://www.foo.de)) isn't bare.
		const RegexOptions optionen = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
		if (linksErlaubt)
			text = Regex.Replace(text, @"\[(?:www\.|http://)[^\s\[\]]+\]\(https://[^\s()]+\)", "", optionen);
		var autolink = linksErlaubt ? @"\b(?:http://|ftp://|(?<!https://)www\.)" : @"\b(?:https?://|ftp://|www\.)";
		if (Regex.IsMatch(text, autolink, optionen)) throw new Eingabefehler(nachricht);
	}
}
