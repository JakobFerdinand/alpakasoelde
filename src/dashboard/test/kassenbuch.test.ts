import { describe, expect, test } from 'vitest';
import {
  artNachBezeichnung,
  istEinnahme,
  istKassenPerson,
  istSystemprodukt,
  produktVorschlagen,
  type PreisEntwurf,
} from '../src/utils/kassenbuch';
import type { Produkt } from '../src/utils/produkte';

const produkte: Produkt[] = [
  { id: 'wolle', name: 'Wolle', preis: 12, sortimentAus: null },
  { id: 'socken', name: 'Socken', preis: 25.5, sortimentAus: null },
  { id: 'alt', name: 'Altes Produkt', preis: 9, sortimentAus: '2026-01-01' },
];

const entwurf = (): PreisEntwurf => ({
  art: 'einnahme',
  bezeichnung: 'Wolle',
  einzelpreis: '',
  preisProduktId: null,
});

describe('Produktpreise im Kassenbuch', () => {
  test('schlägt den Preis vor und behält danach jede manuelle Eingabe', () => {
    const buchung = entwurf();
    produktVorschlagen(buchung, produkte);
    expect(buchung.einzelpreis).toBe('12,00');

    for (const eingabe of ['', '8', '8,', '8,75']) {
      buchung.einzelpreis = eingabe;
      produktVorschlagen(buchung, produkte);
      produktVorschlagen(buchung, produkte);
      expect(buchung.einzelpreis).toBe(eingabe);
    }
  });

  test('öffnet einen gespeicherten Sonderpreis ohne ihn zu ersetzen', () => {
    const buchung = { ...entwurf(), einzelpreis: '7,50', preisProduktId: 'wolle' };
    produktVorschlagen(buchung, produkte);
    expect(buchung.einzelpreis).toBe('7,50');
  });

  test('schlägt bei einem anderen Produkt dessen Preis erneut vor', () => {
    const buchung = { ...entwurf(), einzelpreis: '7,50', preisProduktId: 'wolle' };
    buchung.bezeichnung = ' SOCKEN ';
    produktVorschlagen(buchung, produkte);
    expect(buchung.einzelpreis).toBe('25,50');
  });

  test('erkennt dieselbe Produktauswahl nach dem Leeren erneut', () => {
    const buchung = { ...entwurf(), einzelpreis: '7,50', preisProduktId: 'wolle' };
    buchung.bezeichnung = '';
    produktVorschlagen(buchung, produkte);
    expect(buchung.einzelpreis).toBe('7,50');
    buchung.bezeichnung = 'Wolle';
    produktVorschlagen(buchung, produkte);
    expect(buchung.einzelpreis).toBe('12,00');
  });

  test.each(['ausgabe', 'bareinlage', 'barentnahme'] as const)(
    'setzt für %s keinen Produktpreis und behält die Buchungsart',
    (art) => {
      const buchung: PreisEntwurf = {
        ...entwurf(),
        art,
        einzelpreis: '7,50',
        preisProduktId: 'wolle',
      };
      produktVorschlagen(buchung, produkte);
      expect(buchung.einzelpreis).toBe('7,50');
      expect(buchung.art).toBe(art);
      buchung.art = 'einnahme';
      produktVorschlagen(buchung, produkte);
      expect(buchung.einzelpreis).toBe('12,00');
    },
  );

  test('verwendet keinen Preis für Produkte außerhalb des Sortiments', () => {
    const buchung = { ...entwurf(), bezeichnung: 'Altes Produkt', einzelpreis: '7,50' };
    produktVorschlagen(buchung, produkte);
    expect(buchung.einzelpreis).toBe('7,50');
  });
});

describe('Systemprodukte im Kassenbuch', () => {
  test('verlangt eine der beiden gültigen Personen', () => {
    expect(istKassenPerson('Marlene Diermair')).toBe(true);
    expect(istKassenPerson('Jakob Wegenschimmel')).toBe(true);
    expect(istKassenPerson(null)).toBe(false);
    expect(istKassenPerson('')).toBe(false);
    expect(istKassenPerson('Marlene')).toBe(false);
  });
  test.each([
    ['einnahme', 'Bareinlage', 'bareinlage'],
    ['ausgabe', 'Barentnahme', 'barentnahme'],
    ['einnahme', 'Barentnahme', 'einnahme'],
    ['ausgabe', 'Bareinlage', 'ausgabe'],
  ] as const)('ordnet %s mit %s als %s ein', (art, bezeichnung, erwartet) => {
    expect(artNachBezeichnung(art, '', bezeichnung)).toBe(erwartet);
  });

  test.each([
    ['bareinlage', 'Bareinlage', 'Wolle', 'einnahme'],
    ['barentnahme', 'Barentnahme', 'Futter', 'ausgabe'],
  ] as const)('kehrt von %s zur normalen Buchung zurück', (art, vorher, name, erwartet) => {
    expect(artNachBezeichnung(art, vorher, name)).toBe(erwartet);
  });

  test.each(['bareinlage', 'barentnahme'] as const)(
    'behält bestehende %s mit freier Bezeichnung bei',
    (art) => {
      expect(artNachBezeichnung(art, 'Bank', 'Bankautomat')).toBe(art);
    },
  );

  test('erkennt Systemnamen unabhängig von Großschreibung und Leerzeichen', () => {
    expect(istSystemprodukt(' bareinLAGE ')).toBe(true);
    expect(istSystemprodukt(' BarENTNAHME ')).toBe(true);
    expect(istSystemprodukt('Wolle')).toBe(false);
    expect(artNachBezeichnung('ausgabe', '', ' barENTNAHME ')).toBe('barentnahme');
  });

  test('ordnet Kassenbewegungen der richtigen Richtung zu', () => {
    expect(istEinnahme('bareinlage')).toBe(true);
    expect(istEinnahme('barentnahme')).toBe(false);
  });
});
