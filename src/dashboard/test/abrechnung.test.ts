import { describe, expect, test } from 'vitest';
import {
  ausgabenSumme,
  buchungVonEintrag,
  einnahmenSumme,
  monatsSummen,
  normalizeAbrechnungEintrag,
  type AbrechnungEintragRaw,
} from '../src/utils/abrechnung';

describe('buchungVonEintrag', () => {
  test('rundet eine Zeile über die Buchung in dieselbe Zeile zurück', () => {
    const eintrag = normalizeAbrechnungEintrag({
      id: 'x',
      quelle: 'buchung',
      art: 'einnahme',
      datum: '2026-07-05',
      bezeichnung: 'Führung',
      person: 'Familie Huber',
      notiz: null,
      alpakaIds: [],
      anzahl: 2,
      einzelpreis: 12,
      betrag: 24,
      bezahlt: false,
    });
    const buchung = buchungVonEintrag(eintrag);
    expect(buchung).toEqual({
      art: 'einnahme',
      datum: '2026-07-05',
      bezeichnung: 'Führung',
      kategorie: null,
      person: 'Familie Huber',
      notiz: null,
      alpakaIds: [],
      anzahl: 2,
      einzelpreis: 12,
      betrag: 24,
      bezahlt: false,
    });
    // Die API rund-trippt: PUT der Buchung liefert dieselbe Zeile zurück.
    expect(normalizeAbrechnungEintrag({ id: 'x', ...buchung } as AbrechnungEintragRaw)).toEqual(
      eintrag,
    );
  });

  test('behält Ausgabe-Felder inklusive Tierbezug', () => {
    const eintrag = normalizeAbrechnungEintrag({
      id: 'y',
      art: 'ausgabe',
      datum: '2026-07-10',
      bezeichnung: 'Hufpflege',
      kategorie: 'Tierarzt',
      notiz: 'Regelmäßig',
      alpakaIds: ['a1'],
      betrag: 60,
    });
    expect(buchungVonEintrag(eintrag)).toMatchObject({
      art: 'ausgabe',
      kategorie: 'Tierarzt',
      notiz: 'Regelmäßig',
      alpakaIds: ['a1'],
      betrag: 60,
    });
  });

  test.each(['bareinlage', 'barentnahme'] as const)(
    'rund-trippt eine %s ohne Kategorie und Tierbezug',
    (art) => {
      const eintrag = normalizeAbrechnungEintrag({
        id: 'k1',
        art,
        datum: '2026-07-12',
        bezeichnung: 'Kasse aufgefüllt',
        notiz: 'Von der Bank',
        anzahl: 1,
        einzelpreis: 200,
        betrag: 200,
      });
      const buchung = buchungVonEintrag(eintrag);
      expect(buchung).toEqual({
        art,
        datum: '2026-07-12',
        bezeichnung: 'Kasse aufgefüllt',
        kategorie: null,
        person: null,
        notiz: 'Von der Bank',
        alpakaIds: [],
        anzahl: 1,
        einzelpreis: 200,
        betrag: 200,
        bezahlt: true,
      });
      expect(normalizeAbrechnungEintrag({ id: 'k1', ...buchung } as AbrechnungEintragRaw)).toEqual(
        eintrag,
      );
    },
  );
});

describe('Summen mit Kassenbewegungen', () => {
  test('Bareinlage zählt zu den Einnahmen, Barentnahme zu den Ausgaben', () => {
    const eintraege = ['einnahme', 'bareinlage', 'ausgabe', 'barentnahme'].map((art) =>
      normalizeAbrechnungEintrag({ art, betrag: 10 }),
    );
    expect(einnahmenSumme(eintraege)).toBe(20);
    expect(ausgabenSumme(eintraege)).toBe(20);
  });

  test('die Monatssummen ordnen Bareinlage und Barentnahme richtig zu', () => {
    const monate = monatsSummen([
      normalizeAbrechnungEintrag({ art: 'bareinlage', datum: '2026-03-05', betrag: 100 }),
      normalizeAbrechnungEintrag({ art: 'barentnahme', datum: '2026-03-20', betrag: 40 }),
    ]);
    expect(monate[2]).toEqual({ einnahmen: 100, ausgaben: 40 });
  });
});
