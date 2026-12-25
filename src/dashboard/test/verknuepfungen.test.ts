import { EINS, ZWEI } from './fixtures/personen';
import { describe, expect, test } from 'vitest';
import { eintrag } from './fixtures/eintrag';
import {
  kassenbuchZeilen,
  passendeKassenbewegungen,
  sammelKandidaten,
  sortiereBuchungen,
} from '../src/utils/verknuepfungen';

describe('Bestehende Kassenbewegungen zuordnen', () => {
  test.each([
    ['ausgabe', 'bareinlage'],
    ['einnahme', 'barentnahme'],
  ] as const)(
    '%s findet freie %s aus allen Jahren mit passendem Betrag und passender Person',
    (art, kassenArt) => {
      const basis = { art: kassenArt, betrag: 2000, datum: '2025-01-01' };
      const daten = [
        eintrag({ ...basis, id: 'alt' }),
        eintrag({ ...basis, id: 'neu', datum: '2026-01-01' }),
        eintrag({ ...basis, id: 'verwendet', gegenbuchungId: 'andere' }),
        eintrag({ ...basis, id: 'andere-person', person: ZWEI }),
        eintrag({ ...basis, id: 'anderer-betrag', betrag: 1900 }),
        eintrag({
          ...basis,
          id: 'falsche-art',
          art: kassenArt === 'bareinlage' ? 'barentnahme' : 'bareinlage',
        }),
        eintrag({ ...basis, id: 'gutschein', quelle: 'gutschein' }),
      ];
      expect(passendeKassenbewegungen(daten, art, EINS, 2000).map((b) => b.id)).toEqual([
        'neu',
        'alt',
      ]);
      expect(passendeKassenbewegungen(daten, art, ZWEI, 2000).map((b) => b.id)).toEqual([
        'andere-person',
      ]);
    },
  );

  test('trennt Käufer und Privatperson und behält die Verknüpfung', () => {
    const buchung = eintrag({
      art: 'einnahme',
      person: 'Kundin',
      privatPerson: ZWEI,
      gegenbuchungId: 'entnahme',
    });
    expect(buchung).toMatchObject({
      person: 'Kundin',
      privatPerson: ZWEI,
      gegenbuchungId: 'entnahme',
    });
    expect(eintrag({ gegenbuchungId: 'einlage', privatPerson: EINS })).toMatchObject({
      gegenbuchungId: 'einlage',
      privatPerson: EINS,
    });
  });
});

describe('Reihenfolge und zusammenhängende Buchungen', () => {
  const basis = { art: 'einnahme' as const, datum: '2026-12-12', betrag: 50 };
  const ids = (daten: ReturnType<typeof eintrag>[]) =>
    kassenbuchZeilen(daten).map((z) => z.eintrag.id);

  test('Datum kommt vor Käufer, Käufer vor Produkt; leere Käufer zuletzt, Gutscheine eingeschlossen', () => {
    const daten = [
      eintrag({ ...basis, id: 'ohne', person: ' ', bezeichnung: 'A' }),
      eintrag({ ...basis, id: 'z', person: 'Zoe', bezeichnung: 'A' }),
      eintrag({ ...basis, id: 'g:1', quelle: 'gutschein', person: 'Änne', bezeichnung: 'Z' }),
      eintrag({ ...basis, id: 'anna', person: 'anna', bezeichnung: 'Z' }),
      eintrag({ ...basis, id: 'frueher', datum: '2026-12-11', person: 'Zoe' }),
      eintrag({ ...basis, id: 'spaeter', datum: '2026-12-13', person: 'Anna' }),
    ];
    const vorher = structuredClone(daten);
    expect(sortiereBuchungen(daten).map((b) => b.id)).toEqual([
      'frueher',
      'anna',
      'g:1',
      'z',
      'ohne',
      'spaeter',
    ]);
    expect(daten).toEqual(vorher);
  });

  test.each(['buchung', 'gutschein'] as const)(
    'Einnahme aus %s bestimmt Datum/Käufer, Entnahme folgt direkt',
    (quelle) => {
      const daten = [
        eintrag({
          ...basis,
          id: 'kasse-b',
          art: 'barentnahme',
          person: EINS,
          datum: '2026-01-01',
          gegenbuchungId: 'b',
        }),
        eintrag({ ...basis, id: 'b', quelle, person: 'Berta', gegenbuchungId: 'kasse-b' }),
        eintrag({ ...basis, id: 'c', person: 'Clara' }),
        eintrag({
          ...basis,
          id: 'kasse-a',
          art: 'barentnahme',
          person: ZWEI,
          gegenbuchungId: 'a',
        }),
        eintrag({ ...basis, id: 'a', person: 'Anna', gegenbuchungId: 'kasse-a' }),
      ];
      expect(ids(daten)).toEqual(['a', 'kasse-a', 'b', 'kasse-b', 'c']);
      expect(ids([...daten].reverse())).toEqual(ids(daten));
      expect(
        kassenbuchZeilen(daten)
          .filter((z) => z.gegenbuchung)
          .map((z) => z.eintrag.id),
      ).toEqual(['kasse-a', 'kasse-b']);
    },
  );

  test('Ausgabe steht vor ihrer Bareinlage, auch bei unterschiedlichem Datum', () => {
    const einlage = eintrag({
      ...basis,
      id: 'einlage',
      art: 'bareinlage',
      gegenbuchungId: 'decken',
    });
    const decken = eintrag({
      ...basis,
      id: 'decken',
      art: 'ausgabe',
      datum: '2026-12-13',
      gegenbuchungId: 'einlage',
    });
    const vorher = eintrag({ ...basis, id: 'vorher', art: 'ausgabe' });
    expect(ids([einlage, decken, vorher])).toEqual(['vorher', 'decken', 'einlage']);
  });

  test.each(['basis', 'kasse'])(
    'Jahresauswahl nur %s ergänzt den Partner einmalig als Kontext',
    (auswahlId) => {
      const daten = [
        eintrag({ ...basis, id: 'basis', quelle: 'gutschein', gegenbuchungId: 'kasse' }),
        eintrag({
          ...basis,
          id: 'kasse',
          art: 'barentnahme',
          datum: '2025-12-31',
          gegenbuchungId: 'basis',
        }),
        eintrag({ ...basis, id: 'fremd', datum: '2024-01-01' }),
      ];
      const auswahl = daten.filter((b) => b.id === auswahlId);
      const zeilen = kassenbuchZeilen(auswahl, daten);
      expect(zeilen.map((z) => z.eintrag.id)).toEqual(['basis', 'kasse']);
      expect(zeilen.filter((z) => !z.nurKontext).map((z) => z.eintrag.id)).toEqual([auswahlId]);
      expect(kassenbuchZeilen(daten.slice(0, 2), daten)).toHaveLength(2);
      expect(kassenbuchZeilen([], daten)).toEqual([]);
      // Monatsdetails holen keinen Partner außerhalb ihres Zeitraums hinzu.
      expect(kassenbuchZeilen(auswahl).map((z) => z.eintrag.id)).toEqual([auswahlId]);
    },
  );

  test('Nur gegenseitige passende Verknüpfungen gruppieren, gleiche Beträge allein nicht', () => {
    const daten = [
      eintrag({ ...basis, id: 'a', gegenbuchungId: 'b' }),
      eintrag({ ...basis, id: 'b', art: 'barentnahme' }),
      eintrag({ ...basis, id: 'c', gegenbuchungId: 'd' }),
      eintrag({ ...basis, id: 'd', art: 'bareinlage', gegenbuchungId: 'c' }),
      eintrag({ ...basis, id: 'e', gegenbuchungId: 'fehlt' }),
      eintrag({ ...basis, id: 'f', gegenbuchungId: 'f' }),
    ];
    const zeilen = kassenbuchZeilen(daten);
    expect(zeilen).toHaveLength(daten.length);
    expect(new Set(zeilen.map((z) => z.eintrag.id)).size).toBe(daten.length);
    expect(zeilen.every((z) => !z.verbunden && !z.gegenbuchung)).toBe(true);
  });
});

describe('Sammelverknüpfung', () => {
  const einnahme = {
    art: 'einnahme' as const,
    gegenbuchungId: 'k',
    datum: '2026-12-13',
    betrag: 10,
  };
  const daten = [
    eintrag({ id: 'k', art: 'barentnahme', gegenbuchungId: 'a;b', datum: '2026-12-15' }),
    eintrag({ ...einnahme, id: 'b', datum: '2026-12-15' }),
    eintrag({ ...einnahme, id: 'a' }),
  ];

  test('steht als eine Gruppe im Kassenbuch, die Kassenbewegung zuletzt', () => {
    const zeilen = kassenbuchZeilen(daten);
    expect(zeilen.map((zeile) => zeile.eintrag.id)).toEqual(['a', 'b', 'k']);
    expect(zeilen.every((zeile) => zeile.verbunden)).toBe(true);
  });

  test('bietet freie und bereits zugehörige Buchungen an', () => {
    const frei = eintrag({ id: 'frei', art: 'einnahme', betrag: 5 });
    const fremd = eintrag({ id: 'fremd', art: 'einnahme', gegenbuchungId: 'andere' });
    const offen = eintrag({ id: 'offen', art: 'einnahme', bezahlt: false });
    expect(
      sammelKandidaten([...daten, frei, fremd, offen], daten[0])
        .map((b) => b.id)
        .sort(),
    ).toEqual(['a', 'b', 'frei']);
  });
});
