import { describe, expect, test } from 'vitest';
import { normalizeAbrechnungEintrag as eintrag } from '../src/utils/abrechnung';
import { passendeKassenbewegungen } from '../src/utils/verknuepfungen';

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
        eintrag({ ...basis, id: 'andere-person', person: 'Jakob Wegenschimmel' }),
        eintrag({ ...basis, id: 'anderer-betrag', betrag: 1900 }),
        eintrag({
          ...basis,
          id: 'falsche-art',
          art: kassenArt === 'bareinlage' ? 'barentnahme' : 'bareinlage',
        }),
        eintrag({ ...basis, id: 'gutschein', quelle: 'gutschein' }),
      ];
      expect(
        passendeKassenbewegungen(daten, art, 'Marlene Diermair', 2000).map((b) => b.id),
      ).toEqual(['neu', 'alt']);
      expect(
        passendeKassenbewegungen(daten, art, 'Jakob Wegenschimmel', 2000).map((b) => b.id),
      ).toEqual(['andere-person']);
    },
  );

  test('normalisiert die Zuordnung unabhängig von API-Schreibweise und trennt Käufer und Privatperson', () => {
    const buchung = eintrag({
      Art: 'einnahme',
      Person: 'Kundin',
      PrivatPerson: 'Jakob Wegenschimmel',
      GegenbuchungId: 'entnahme',
    });
    expect(buchung).toMatchObject({
      person: 'Kundin',
      privatPerson: 'Jakob Wegenschimmel',
      gegenbuchungId: 'entnahme',
    });
    expect(eintrag({ gegenbuchungId: 'einlage', privatPerson: 'Marlene Diermair' })).toMatchObject({
      gegenbuchungId: 'einlage',
      privatPerson: 'Marlene Diermair',
    });
  });
});
