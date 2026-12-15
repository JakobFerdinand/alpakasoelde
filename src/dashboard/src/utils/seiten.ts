export const endpoint = '/api/website/seiten';

export type Bild = {
  src: string;
  alt: string;
  position: number;
  title?: string;
  text?: string;
  label?: string;
};

export type Seite = {
  title: string;
  description: string;
  seo: string;
  hero: Bild;
  heading: string;
  paragraphs?: string[];
  beschreibung?: string;
  button?: string;
  details?: { label: string; text: string }[];
  tipHeading?: string;
  tips?: { before: string; link: string; url: string; after: string }[];
  ausflugstipps?: string;
  eyebrow: string;
  slides: Bild[];
  closing?: Bild;
};

// Drafts and revisions saved before the markdown fields existed store the
// Beschreibung as paragraphs plus a structured Wanderungsdetails list and the
// Ausflugstipps as structured tip links. Only call this for alpaka-wanderungen;
// produkte keeps its paragraphs.
export function markdownUebernehmen(seite: Seite): boolean {
  let geaendert = false;
  if (seite.paragraphs?.length) {
    seite.beschreibung ??= seite.paragraphs.join('\n\n');
    delete seite.paragraphs;
    geaendert = true;
  }
  if (seite.details?.length) {
    const liste = seite.details
      .map((d) => `- **${d.label}:** ${d.text.replace(/\n+/g, ' ')}`)
      .join('\n');
    seite.beschreibung = seite.beschreibung ? `${seite.beschreibung}\n\n${liste}` : liste;
    delete seite.details;
    geaendert = true;
  }
  if (seite.tips?.length) {
    seite.ausflugstipps ??= seite.tips
      .map(
        (t) =>
          `${t.before} [${t.link}](${t.url})${t.after.startsWith('.') ? t.after : ` ${t.after}`}`,
      )
      .join('\n\n');
    delete seite.tips;
    geaendert = true;
  }
  return geaendert;
}

// Original photos live in the public repository. New photos stay in the
// private draft container until publication, even when previewing a revision.
export function bildUrl(src: string) {
  return src.startsWith('../../images/seiten/')
    ? `${endpoint}?bild=${encodeURIComponent(src)}`
    : `https://raw.githubusercontent.com/JakobFerdinand/alpakasoelde/main/src/website/src/${src.slice(6)}`;
}
