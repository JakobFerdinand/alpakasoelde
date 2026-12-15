import { marked } from 'marked';

// Beschreibung und Ausflugstipps come as markdown from the dashboard editor.
// marked's built-in renderer escapes href and title, so this must only add
// the new-tab behaviour instead of touching the markup it produces.
export function seitenMarkdown(text: string) {
  return marked
    .parse(text, { async: false })
    .replace(/<a href=/g, '<a target="_blank" rel="noopener noreferrer" href=');
}
