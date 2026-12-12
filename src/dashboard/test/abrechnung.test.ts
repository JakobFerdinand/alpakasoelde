import { describe, expect, test } from 'vitest';
import {
  ausgabenSumme,
  buchungVonEintrag,
  einnahmenSumme,
  kassenbewegungenNachPerson,
  monatsSummen,
  nachKategorie,
  nachProdukt,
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
        person: 'Marlene Diermair',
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

  test('die Monatssummen führen Kassenbewegungen getrennt von Einnahmen und Ausgaben', () => {
    const monate = monatsSummen([
      normalizeAbrechnungEintrag({ art: 'bareinlage', datum: '2026-03-05', betrag: 100 }),
      normalizeAbrechnungEintrag({ art: 'barentnahme', datum: '2026-03-20', betrag: 40 }),
      normalizeAbrechnungEintrag({ art: 'einnahme', datum: '2026-03-10', betrag: 25 }),
      normalizeAbrechnungEintrag({ art: 'ausgabe', datum: '2026-03-11', betrag: 10 }),
    ]);
    expect(monate[2]).toEqual({ einnahmen: 25, ausgaben: 10, bareinlagen: 100, barentnahmen: 40 });
    expect(monate[1]).toEqual({ einnahmen: 0, ausgaben: 0, bareinlagen: 0, barentnahmen: 0 });
  });
});

describe('Getrennte Auswertungen', () => {
  const eintraege = [
    normalizeAbrechnungEintrag({ id: 'm1', art: 'bareinlage', datum: '2026-03-01', betrag: 100 }),
    normalizeAbrechnungEintrag({ id: 'm2', art: 'barentnahme', datum: '2026-03-02', betrag: 40 }),
    normalizeAbrechnungEintrag({
      id: 'j1',
      art: 'bareinlage',
      datum: '2026-03-03',
      betrag: 200,
      person: 'Jakob Wegenschimmel',
    }),
    normalizeAbrechnungEintrag({
      id: 'j2',
      art: 'barentnahme',
      datum: '2026-03-04',
      betrag: 70,
      person: 'Jakob Wegenschimmel',
    }),
    normalizeAbrechnungEintrag({
      id: 'e',
      art: 'einnahme',
      bezeichnung: 'Wolle',
      betrag: 12,
      person: 'Marlene Diermair',
    }),
    normalizeAbrechnungEintrag({ id: 'a', art: 'ausgabe', kategorie: 'Futter', betrag: 5 }),
    normalizeAbrechnungEintrag({ id: 'g:1', quelle: 'gutschein', art: 'einnahme', betrag: 30 }),
  ];

  test('Produkt- und Kategorieauswertung enthalten keine Kassenbewegungen', () => {
    expect(nachProdukt(eintraege)).toEqual([
      { schluessel: 'Gutschein', betrag: 30 },
      { schluessel: 'Wolle', betrag: 12 },
    ]);
    expect(nachKategorie(eintraege)).toEqual([{ schluessel: 'Futter', betrag: 5 }]);
  });

  test('gruppiert ausschließlich Kassenbewegungen nach der zugeordneten Person', () => {
    const [marlene, jakob] = kassenbewegungenNachPerson([...eintraege].reverse());
    expect(marlene).toMatchObject({
      person: 'Marlene Diermair',
      bareinlagen: 100,
      barentnahmen: 40,
      saldo: 60,
    });
    expect(marlene.buchungen.map((b) => b.id)).toEqual(['m1', 'm2']);
    expect(jakob).toMatchObject({
      person: 'Jakob Wegenschimmel',
      bareinlagen: 200,
      barentnahmen: 70,
      saldo: 130,
    });
    expect(jakob.buchungen.map((b) => b.id)).toEqual(['j1', 'j2']);
  });

  test('zeigt beide Personen auch ohne Kassenbewegungen', () => {
    expect(kassenbewegungenNachPerson([]).map(({ person, saldo }) => ({ person, saldo }))).toEqual([
      { person: 'Marlene Diermair', saldo: 0 },
      { person: 'Jakob Wegenschimmel', saldo: 0 },
    ]);
  });
});

describe('Personenzuordnung bestehender Kassenbewegungen', () => {
  test.each(['bareinlage', 'barentnahme'] as const)('ordnet alte %s Marlene zu', (art) => {
    expect(normalizeAbrechnungEintrag({ art, person: null }).person).toBe('Marlene Diermair');
    expect(normalizeAbrechnungEintrag({ Art: art, Person: '  ' }).person).toBe('Marlene Diermair');
    expect(normalizeAbrechnungEintrag({ art, Person: 'Jakob Wegenschimmel' }).person).toBe(
      'Jakob Wegenschimmel',
    );
  });

  test('weist normalen Einnahmen und Ausgaben keine Person zu', () => {
    expect(normalizeAbrechnungEintrag({ art: 'einnahme' }).person).toBeNull();
    expect(normalizeAbrechnungEintrag({ art: 'ausgabe' }).person).toBeNull();
  });
});
