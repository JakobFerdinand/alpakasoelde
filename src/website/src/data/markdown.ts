import { Marked } from 'marked';

const markdown = new Marked({
  renderer: {
    link({ href, tokens }) {
      // Delegate HTTPS links to marked's escaping renderer, including GFM autolinks.
      return /^https:\/\//i.test(href) ? false : this.parser.parseInline(tokens);
    },
    html({ text }) {
      return text.replaceAll('<', '&lt;');
    },
    image() {
      return '';
    },
  },
});

// Beschreibung und Ausflugstipps come as markdown from the dashboard editor.
// marked's built-in renderer escapes href and title, so this must only add
// the new-tab behaviour instead of touching the markup it produces.
export function seitenMarkdown(text: string) {
  return markdown
    .parse(text, { async: false })
    .replace(/<a href=/g, '<a target="_blank" rel="noopener noreferrer" href=');
}
