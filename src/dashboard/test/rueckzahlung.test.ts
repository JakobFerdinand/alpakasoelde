import { describe, expect, test } from 'vitest';
import { normalizeAbrechnungEintrag, type AbrechnungEintragRaw } from '../src/utils/abrechnung';
import { rueckzahlungsrechnung, rueckzahlungsStichtag } from '../src/utils/rueckzahlung';

const eintrag = (werte: AbrechnungEintragRaw) =>
  normalizeAbrechnungEintrag({ datum: '2026-12-13', ...werte });

describe('Stichtag der Rückzahlungsrechnung', () => {
  test('begrenzt vergangene Jahre auf deren Jahresende, sonst auf heute', () => {
    const jetzt = new Date('2026-12-13T08:00:00Z');
    expect(rueckzahlungsStichtag(2025, jetzt)).toBe('2025-12-31');
    expect(rueckzahlungsStichtag(2026, jetzt)).toBe('2026-12-13');
    expect(rueckzahlungsStichtag(2027, jetzt)).toBe('2026-12-13');
  });

  test('verwendet auch am Jahreswechsel den Tag in Österreich', () => {
    const jetzt = new Date('2026-12-31T23:30:00Z');
    expect(rueckzahlungsStichtag(2026, jetzt)).toBe('2026-12-31');
    expect(rueckzahlungsStichtag(2027, jetzt)).toBe('2027-01-01');
  });
});

describe('Jahresübergreifende Rückzahlungsrechnung', () => {
  test('überträgt Bestand und offene Einlagen aus Vorjahren und rechnet spätere Entnahmen an', () => {
    const buchungen = [
      eintrag({ art: 'einnahme', datum: '2024-06-01', betrag: 600 }),
      eintrag({ art: 'ausgabe', datum: '2024-06-02', betrag: 100 }),
      eintrag({ id: 'm1', art: 'bareinlage', datum: '2025-12-31', betrag: 2000 }),
      eintrag({ id: 'm2', art: 'barentnahme', betrag: 500 }),
      eintrag({ art: 'bareinlage', person: 'Jakob Wegenschimmel', betrag: 300 }),
      eintrag({ art: 'barentnahme', person: 'Jakob Wegenschimmel', betrag: 50 }),
      eintrag({ art: 'einnahme', betrag: 400 }),
      eintrag({ art: 'ausgabe', betrag: 1800 }),
      eintrag({ art: 'bareinlage', datum: '2027-01-01', betrag: 9999 }),
    ];
    const rechnung = rueckzahlungsrechnung(buchungen, '2026-12-13');
    expect(rechnung).toMatchObject({
      bestand: 850,
      offeneEinlagen: 1750,
      verbleibend: -900,
      fehlbetrag: 900,
    });
    expect(rechnung.personen[0]).toMatchObject({
      person: 'Marlene Diermair',
      bareinlagen: 2000,
      barentnahmen: 500,
      nochEingelegt: 1500,
    });
    expect(rechnung.personen[0].buchungen.map((b) => b.id)).toEqual(['m1', 'm2']);
    expect(rechnung.personen[1]).toMatchObject({ nochEingelegt: 250 });

    expect(rueckzahlungsrechnung(buchungen, '2025-12-31')).toMatchObject({
      bestand: 2500,
      offeneEinlagen: 2000,
      verbleibend: 500,
      fehlbetrag: 0,
    });
  });

  test('berücksichtigt nur bezahlte Buchungen bis einschließlich Stichtag, auch Gutscheine', () => {
    const rechnung = rueckzahlungsrechnung(
      [
        eintrag({ art: 'einnahme', betrag: 40 }),
        eintrag({ art: 'einnahme', quelle: 'gutschein', id: 'g:1', betrag: 60 }),
        eintrag({ art: 'ausgabe', betrag: 20 }),
        eintrag({ art: 'einnahme', betrag: 500, bezahlt: false }),
        eintrag({ art: 'ausgabe', betrag: 100, bezahlt: false }),
        eintrag({ art: 'bareinlage', betrag: 100, bezahlt: false }),
        eintrag({ art: 'barentnahme', betrag: 50, bezahlt: false }),
        eintrag({ art: 'einnahme', betrag: 1000, datum: '2026-12-14' }),
        eintrag({ art: 'ausgabe', betrag: 500, datum: '2027-01-01' }),
        eintrag({ art: 'bareinlage', betrag: 1000, datum: '2026-12-14' }),
        eintrag({ art: 'barentnahme', betrag: 500, datum: '2026-12-14' }),
        eintrag({ art: 'einnahme', betrag: 200, datum: '' }),
      ],
      '2026-12-13',
    );
    expect(rechnung).toMatchObject({
      bestand: 80,
      offeneEinlagen: 0,
      verbleibend: 80,
      fehlbetrag: 0,
    });
  });

  test('zeigt privat bezahlte Decken als Aufwand und noch offene Einlage ohne doppelten Bestand', () => {
    const rechnung = rueckzahlungsrechnung(
      [
        eintrag({ art: 'bareinlage', betrag: 2000 }),
        eintrag({ art: 'ausgabe', betrag: 2000, bezeichnung: 'Decken' }),
      ],
      '2026-12-13',
    );
    expect(rechnung).toMatchObject({
      bestand: 0,
      offeneEinlagen: 2000,
      verbleibend: -2000,
      fehlbetrag: 2000,
    });
  });

  test('verrechnet Überentnahmen einer Person nicht mit Einlagen der anderen', () => {
    const rechnung = rueckzahlungsrechnung(
      [
        eintrag({ art: 'bareinlage', betrag: 100 }),
        eintrag({ art: 'barentnahme', betrag: 150 }),
        eintrag({ art: 'bareinlage', person: 'Jakob Wegenschimmel', betrag: 200 }),
      ],
      '2026-12-13',
    );
    expect(rechnung).toMatchObject({
      bestand: 150,
      offeneEinlagen: 200,
      verbleibend: -50,
      fehlbetrag: 50,
    });
    expect(rechnung.personen[0]).toMatchObject({ saldo: -50, nochEingelegt: 0, mehrEntnommen: 50 });
    expect(rechnung.personen[1]).toMatchObject({
      saldo: 200,
      nochEingelegt: 200,
      mehrEntnommen: 0,
    });
  });

  test('vollständig zurückgezahlte Einlagen erzeugen durch Rundungsreste keinen Fehlbetrag', () => {
    const rechnung = rueckzahlungsrechnung(
      [
        eintrag({ art: 'bareinlage', betrag: 0.1 }),
        eintrag({ art: 'bareinlage', betrag: 0.2 }),
        eintrag({ art: 'barentnahme', betrag: 0.3 }),
        eintrag({ art: 'einnahme', betrag: 10.1 }),
        eintrag({ art: 'ausgabe', betrag: 10.1 }),
      ],
      '2026-12-13',
    );
    expect(rechnung).toMatchObject({
      bestand: 0,
      offeneEinlagen: 0,
      verbleibend: 0,
      fehlbetrag: 0,
    });
    expect(rechnung.personen[0]).toMatchObject({ saldo: 0, nochEingelegt: 0, mehrEntnommen: 0 });
  });

  test('zeigt ohne Buchungen beide Personen und keine offenen Einlagen', () => {
    const rechnung = rueckzahlungsrechnung([], '2026-12-13');
    expect(rechnung).toMatchObject({
      bestand: 0,
      offeneEinlagen: 0,
      verbleibend: 0,
      fehlbetrag: 0,
    });
    expect(
      rechnung.personen.map((person) => ({ name: person.person, offen: person.nochEingelegt })),
    ).toEqual([
      { name: 'Marlene Diermair', offen: 0 },
      { name: 'Jakob Wegenschimmel', offen: 0 },
    ]);
  });
});
