import type { Stand } from './redaktion';

export const endpoint = '/api/website/veranstaltungen';

export type Inhalt = {
  title: string;
  summary: string;
  start: string;
  end: string | null;
  location: string | null;
  price: string | null;
  registration: boolean;
  highlights: string[];
  bring: string[];
  contact: { name: string | null; phone: string | null } | null;
  cover: { image: string; alt: string } | null;
  body: string;
};

export type Veranstaltung = Stand<Inhalt>;

export function neu(): Veranstaltung {
  return {
    id: '',
    version: 0,
    basis: null,
    status: 'Neu',
    verlauf: [],
    inhalt: {
      title: '',
      summary: '',
      start: '',
      end: null,
      location: null,
      price: null,
      registration: true,
      highlights: [],
      bring: [],
      contact: null,
      cover: null,
      body: '',
    },
  };
}

export const adresse = (title: string) =>
  title
    .toLowerCase()
    .replaceAll('ä', 'ae')
    .replaceAll('ö', 'oe')
    .replaceAll('ü', 'ue')
    .replaceAll('ß', 'ss')
    .replace(/[^a-z0-9]+/g, '-')
    .slice(0, 80)
    .replace(/^-|-$/g, '');
