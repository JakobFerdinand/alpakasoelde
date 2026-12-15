import { describe, expect, it } from 'vitest';
import { markdownUebernehmen, type Seite } from '../src/utils/seiten';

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
