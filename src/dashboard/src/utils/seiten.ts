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
  paragraphs: string[];
  button?: string;
  details?: { label: string; text: string }[];
  tipHeading?: string;
  tips?: { before: string; link: string; url: string; after: string }[];
  eyebrow: string;
  slides: Bild[];
  closing?: Bild;
};

// Original photos live in the public repository. New photos stay in the
// private draft container until publication, even when previewing a revision.
export function bildUrl(src: string) {
  return src.startsWith('../../images/seiten/')
    ? `${endpoint}?bild=${encodeURIComponent(src)}`
    : `https://raw.githubusercontent.com/JakobFerdinand/alpakasoelde/main/src/website/src/${src.slice(6)}`;
}
