import { describe, expect, it } from 'vitest';
import { leererEntwurf } from '../src/utils/buchungsregeln';
import {
  kategorieAnfrage,
  kategorieSetzen,
  vorschlagUebernehmen,
  vorschlagVerwerfen,
} from '../src/utils/kategorieVorschlag';

const ausgabe = (bezeichnung = 'Heuballen') => ({ ...leererEntwurf('ausgabe'), bezeichnung });
const antwort = { kategorie: 'Futter', wahrscheinlichkeit: 0.9 };

describe('kategorieAnfrage', () => {
  it('asks for an expense with a Bezeichnung and an empty Kategorie', () => {
    expect(kategorieAnfrage(ausgabe(' Heuballen '))).toBe('Heuballen');
  });
  it('does not ask otherwise', () => {
    expect(kategorieAnfrage(ausgabe('  '))).toBeNull();
    expect(kategorieAnfrage({ ...ausgabe(), art: 'einnahme' })).toBeNull();
    expect(kategorieAnfrage({ ...ausgabe(), art: 'barentnahme' })).toBeNull();
    expect(kategorieAnfrage({ ...ausgabe(), kategorie: 'Tierarzt' })).toBeNull();
  });
});

describe('vorschlagUebernehmen', () => {
  it('preselects and marks a confident suggestion', () => {
    const entwurf = ausgabe();
    vorschlagUebernehmen(entwurf, 'Heuballen', { kategorie: 'Futter', wahrscheinlichkeit: 0.8 });
    expect(entwurf.kategorie).toBe('Futter');
    expect(entwurf.kategorieIstVorschlag).toBe(true);
  });
  it('ignores unsure or empty answers', () => {
    const entwurf = ausgabe();
    vorschlagUebernehmen(entwurf, 'Heuballen', { kategorie: 'Futter', wahrscheinlichkeit: 0.79 });
    vorschlagUebernehmen(entwurf, 'Heuballen', { kategorie: null, wahrscheinlichkeit: 1 });
    vorschlagUebernehmen(entwurf, 'Heuballen', undefined);
    expect(entwurf.kategorie).toBe('');
    expect(entwurf.kategorieIstVorschlag).toBeFalsy();
  });
  it('drops stale answers', () => {
    for (const entwurf of [
      ausgabe('Stroh'),
      { ...ausgabe(), art: 'einnahme' as const },
      { ...ausgabe(), kategorie: 'Tierarzt' },
      leererEntwurf('ausgabe'),
    ]) {
      const vorher = entwurf.kategorie;
      vorschlagUebernehmen(entwurf, 'Heuballen', antwort);
      expect(entwurf.kategorie).toBe(vorher);
    }
  });
});

describe('vorschlagVerwerfen', () => {
  it('clears what the app filled in', () => {
    const entwurf = ausgabe();
    vorschlagUebernehmen(entwurf, 'Heuballen', antwort);
    vorschlagVerwerfen(entwurf);
    expect(entwurf.kategorie).toBe('');
    expect(entwurf.kategorieIstVorschlag).toBe(false);
  });
  it('keeps what the user typed, also over a suggestion', () => {
    const entwurf = ausgabe();
    vorschlagUebernehmen(entwurf, 'Heuballen', antwort);
    kategorieSetzen(entwurf, 'Weiteres');
    vorschlagVerwerfen(entwurf);
    expect(entwurf.kategorie).toBe('Weiteres');
    expect(entwurf.kategorieIstVorschlag).toBe(false);
  });
});
