import { describe, expect, it } from 'vitest';
import {
  entwurfVorbereiten,
  httpsLink,
  markdownUebernehmen,
  type Seite,
} from '../src/utils/seiten';

const seite: Seite = {
  title: 'Alpaka-Wanderungen',
  description: 'Einleitung',
  seo: 'Beschreibung',
  hero: { src: 'x.jpg', alt: 'Foto', position: 50 },
  heading: 'Details',
  paragraphs: ['Erster Absatz.', 'Zweiter Absatz.'],
  details: [
    { label: 'Dauer', text: 'ca. 2 Stunden' },
    { label: 'Hinweis', text: 'Hunde können\nleider nicht mitwandern' },
  ],
  tipHeading: 'Ausflugstipps',
  tips: [
    {
      before: 'Erst die',
      link: 'Burgschänke',
      url: 'https://www.burg-frauenstein.com/',
      after: '.',
    },
  ],
  eyebrow: 'Galerie',
  slides: [],
};

it('migriert auch einen bereits als geändert geltenden Stand aus dem Verlauf', () => {
  const version = structuredClone(seite);
  expect(entwurfVorbereiten(version, true)).toBe(true);
  expect(version.beschreibung).toContain('- **Dauer:**');
  expect(version.ausflugstipps).toContain('[Burgschänke]');
  expect(entwurfVorbereiten(version, false)).toBe(false);
  expect(entwurfVorbereiten(version, true)).toBe(true);
});

it('übernimmt reine Absatzseiten einmalig und erhält die Absatzgrenzen', () => {
  const alt = structuredClone(seite);
  delete alt.tips;
  delete alt.details;
  delete alt.tipHeading;
  expect(entwurfVorbereiten(alt, false)).toBe(true);
  expect(alt.beschreibung).toBe('Erster Absatz.\n\nZweiter Absatz.');
  expect(alt.paragraphs).toBeUndefined();
  expect(entwurfVorbereiten(alt, false)).toBe(false);
});

it('ergänzt HTTPS vor der Validierung des Linkziels', () => {
  for (const url of [' www.foo.de ', 'http://www.foo.de', 'https://www.foo.de'])
    expect(httpsLink(url)).toBe('https://www.foo.de');
  for (const url of ['', 'https://', 'foo bar', 'ftp://foo.de', 'javascript:alert(1)'])
    expect(httpsLink(url)).toBeUndefined();
});

describe('markdownUebernehmen', () => {
  it('wandelt Absätze, Wanderungsdetails und Tipps in einen Markdown-Block um', () => {
    const alt = structuredClone(seite);
    expect(markdownUebernehmen(alt)).toBe(true);
    expect(alt.beschreibung).toBe(
      'Erster Absatz.\n\nZweiter Absatz.\n\n- **Dauer:** ca. 2 Stunden\n- **Hinweis:** Hunde können leider nicht mitwandern',
    );
    expect(alt.ausflugstipps).toBe('Erst die [Burgschänke](https://www.burg-frauenstein.com/).');
    expect(alt.paragraphs).toBeUndefined();
    expect(alt.details).toBeUndefined();
    expect(alt.tips).toBeUndefined();
  });

  it('passt eine Seite ohne Altbestände unverändert an', () => {
    const neu: Seite = { ...seite, beschreibung: 'Text', ausflugstipps: 'Tipp' };
    delete neu.paragraphs;
    delete neu.details;
    delete neu.tips;
    expect(markdownUebernehmen(neu)).toBe(false);
    expect(neu.beschreibung).toBe('Text');
  });

  it('bildet auch ohne Absätze eine Liste aus den Wanderungsdetails', () => {
    const ohneAbsaetze = structuredClone(seite);
    delete (ohneAbsaetze as Partial<Seite>).paragraphs;
    delete (ohneAbsaetze as Partial<Seite>).tips;
    expect(markdownUebernehmen(ohneAbsaetze)).toBe(true);
    expect(ohneAbsaetze.beschreibung).toBe(
      '- **Dauer:** ca. 2 Stunden\n- **Hinweis:** Hunde können leider nicht mitwandern',
    );
  });
});
