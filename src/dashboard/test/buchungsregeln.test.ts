import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { EINS, ZWEI } from './fixtures/personen';
import { describe, expect, test } from 'vitest';
import { kassenPersonen, setzeKassenPersonen } from '../src/utils/kassenPersonen';
import {
  ausgabeBezeichnungen,
  buchungVonEntwurf,
  entwurfVonEintrag,
  einnahmeBezeichnungen,
  istKassenPerson,
  kassenArtVon,
  kategorieVorschlaege,
  kundenVorschlaege,
  kassenPerson,
  leererEntwurf,
  regelMeldungen,
  rundeBetrag,
  validiereBuchung,
  verknuepfungVonEntwurf,
  type Entwurf,
} from '../src/utils/buchungsregeln';
import type { AbrechnungEintrag } from '../src/utils/abrechnung';
import type { Produkt } from '../src/utils/produkte';
import { eintrag } from './fixtures/eintrag';

const entwurf = (aenderungen: Partial<Entwurf> = {}): Entwurf => ({
  ...leererEntwurf('einnahme'),
  datum: '2026-05-04',
  bezeichnung: 'Wolle',
  anzahl: '2',
  einzelpreis: '19,99',
  ...aenderungen,
});

describe('Buchungsregeln prüfen', () => {
  test('lässt eine gültige Einnahme durch', () => {
    expect(
      validiereBuchung(entwurf({ anzahl: '2', einzelpreis: '19,99', person: 'Anna' })),
    ).toStrictEqual([]);
  });

  test('verlangt Datum und Bezeichnung', () => {
    expect(validiereBuchung(entwurf({ datum: '' }))).toStrictEqual([
      { regel: 'datum', meldung: regelMeldungen.datum },
    ]);
    expect(validiereBuchung(entwurf({ bezeichnung: '   ' }))).toStrictEqual([
      { regel: 'bezeichnung', meldung: regelMeldungen.bezeichnung },
    ]);
  });

  test('verlangt für Einnahmen Anzahl und Einzelpreis größer als 0', () => {
    expect(
      validiereBuchung(entwurf({ anzahl: '0', einzelpreis: '19,99' })).map((v) => v.regel),
    ).toContain('einnahmeAnzahl');
    expect(
      validiereBuchung(entwurf({ anzahl: '2', einzelpreis: '0' })).map((v) => v.regel),
    ).toContain('einnahmeEinzelpreis');
    // Auch ein leeres Feld zählt als 0.
    expect(validiereBuchung(entwurf({ einzelpreis: '' })).map((v) => v.regel)).toContain(
      'einnahmeEinzelpreis',
    );
  });

  test('verlangt für Kassenbewegungen eine feste Person und einen positiven Betrag', () => {
    const kasse = entwurf({ art: 'bareinlage', bezeichnung: 'Bareinlage', betrag: '50' });
    expect(validiereBuchung(kasse)).toStrictEqual([
      { regel: 'kassenPerson', meldung: regelMeldungen.kassenPerson },
    ]);
    expect(validiereBuchung({ ...kasse, person: EINS })).toStrictEqual([]);
    expect(validiereBuchung({ ...kasse, person: EINS, betrag: '0' }).map((v) => v.regel)).toContain(
      'kassenBetrag',
    );
  });

  test('verbietet negative Ausgaben und Betrag 0 ohne Tierbezug', () => {
    const ausgabe = entwurf({ art: 'ausgabe', bezeichnung: 'Futter', kategorie: 'Futter' });
    expect(
      validiereBuchung({ ...ausgabe, betrag: '-5', alpakaIds: ['paco'] }).map((v) => v.regel),
    ).toStrictEqual(['ausgabeBetrag']);
    expect(validiereBuchung({ ...ausgabe, betrag: '0' }).map((v) => v.regel)).toStrictEqual([
      'ausgabeEreignis',
    ]);
    expect(validiereBuchung({ ...ausgabe, betrag: '0', alpakaIds: ['paco'] })).toStrictEqual([]);
  });

  test('verlangt eine Kategorie nur für Ausgaben mit Betrag größer als 0', () => {
    const ausgabe = entwurf({ art: 'ausgabe', bezeichnung: 'Futter', betrag: '30' });
    expect(validiereBuchung(ausgabe).map((v) => v.regel)).toStrictEqual(['ausgabeKategorie']);
    expect(validiereBuchung({ ...ausgabe, kategorie: ' Tierarzt ' })).toStrictEqual([]);
    expect(
      validiereBuchung({ ...ausgabe, kategorie: '', betrag: '0', alpakaIds: ['paco'] }),
    ).toStrictEqual([]);
  });

  test('verlangt für Gutscheine nur einen positiven Betrag', () => {
    const gutschein = entwurf({ art: 'einnahme', betrag: '50', anzahl: '0', einzelpreis: '' });
    expect(validiereBuchung(gutschein, 'gutschein')).toStrictEqual([]);
    expect(
      validiereBuchung({ ...gutschein, betrag: '0' }, 'gutschein').map((v) => v.regel),
    ).toStrictEqual(['gutscheinBetrag']);
  });

  test('prüft die Verknüpfungs-Voraussetzungen nur bei einer gewünschten Verknüpfung', () => {
    const verknuepft = (aenderungen: Partial<Entwurf>): Entwurf =>
      entwurf({ privatPerson: EINS, gegenbuchungAuswahl: 'neu', ...aenderungen });
    expect(
      validiereBuchung(verknuepft({ privatPerson: 'Lisa' })).map((v) => v.regel),
    ).toStrictEqual(['verknuepfungPerson']);
    expect(
      validiereBuchung(verknuepft({ gegenbuchungAuswahl: '' })).map((v) => v.regel),
    ).toStrictEqual(['verknuepfungAuswahl']);
    expect(validiereBuchung(verknuepft({ bezahlt: false })).map((v) => v.regel)).toStrictEqual([
      'verknuepfungOffeneEinnahme',
    ]);
    expect(
      validiereBuchung(
        verknuepft({
          art: 'ausgabe',
          bezeichnung: 'Futter',
          kategorie: 'Futter',
          betrag: '0',
          alpakaIds: ['paco'],
        }),
      ).map((v) => v.regel),
    ).toStrictEqual(['verknuepfungBetrag']);
    // Beim Lösen entfällt die Prüfung.
    expect(
      validiereBuchung(
        verknuepft({ bezahlt: false, verknuepfungLoesen: true, betrag: '0', alpakaIds: ['paco'] }),
      ),
    ).toStrictEqual([]);
    // Ohne Verknüpfungswunsch gibt es keine Verknüpfungsfehler.
    expect(
      validiereBuchung(entwurf({ bezahlt: false, betrag: '0', alpakaIds: ['paco'] })),
    ).toStrictEqual([]);
  });
});

describe('Buchung aus dem Entwurf bauen', () => {
  test('rechnet den Einnahmen-Betrag in Cent-Arithmetik', () => {
    expect(rundeBetrag(2, 19.99)).toBe(39.98);
    expect(rundeBetrag(3, 2.33)).toBe(6.99);
  });

  test('bildet eine Einnahme mit gerundetem Betrag ab', () => {
    const buchung = buchungVonEntwurf(entwurf({ anzahl: '2', einzelpreis: '19,99' }));
    expect(buchung).toStrictEqual({
      art: 'einnahme',
      datum: '2026-05-04',
      bezeichnung: 'Wolle',
      person: null,
      anzahl: 2,
      einzelpreis: 19.99,
      betrag: 39.98,
      bezahlt: true,
      kassenVerknuepfung: undefined,
    });
  });

  test('bildet eine Ausgabe mit optionalem Kategorie- und Tierbezug ab', () => {
    expect(
      buchungVonEntwurf(
        entwurf({ art: 'ausgabe', bezeichnung: ' Futter ', kategorie: ' Futter ' }),
      ),
    ).toStrictEqual({
      art: 'ausgabe',
      datum: '2026-05-04',
      bezeichnung: 'Futter',
      kategorie: 'Futter',
      notiz: null,
      alpakaIds: null,
      betrag: 0,
      kassenVerknuepfung: undefined,
    });
  });

  test('bildet eine Kassenbewegung mit getrimmter Person ab', () => {
    const buchung = buchungVonEntwurf(
      entwurf({
        art: 'barentnahme',
        bezeichnung: 'Barentnahme',
        person: ` ${ZWEI} `,
        betrag: '25,5',
        notiz: 'Kiosk',
      }),
    );
    expect(buchung).toStrictEqual({
      art: 'barentnahme',
      datum: '2026-05-04',
      bezeichnung: 'Barentnahme',
      person: ZWEI,
      notiz: 'Kiosk',
      betrag: 25.5,
      kassenVerknuepfung: undefined,
    });
  });

  test('übersetzt den Verknüpfungswunsch in die Payload', () => {
    expect(verknuepfungVonEntwurf(entwurf())).toBeUndefined();
    expect(
      verknuepfungVonEntwurf(entwurf({ verknuepfungLoesen: true, privatPerson: 'Lisa' })),
    ).toStrictEqual({ loesen: true });
    expect(
      verknuepfungVonEntwurf(entwurf({ privatPerson: EINS, gegenbuchungAuswahl: 'neu' })),
    ).toStrictEqual({ person: EINS, buchungId: null });
    expect(
      verknuepfungVonEntwurf(entwurf({ privatPerson: EINS, gegenbuchungAuswahl: 'kv-1' })),
    ).toStrictEqual({ person: EINS, buchungId: 'kv-1' });
    // Eine Kassenbewegung selbst kann nicht verknüpft werden.
    expect(
      verknuepfungVonEntwurf(
        entwurf({ art: 'bareinlage', bezeichnung: 'Bareinlage', privatPerson: EINS }),
      ),
    ).toBeUndefined();
  });
});

describe('KassenArt-Zuordnung (ADR 0005)', () => {
  test('ordnet Ausgabe → Bareinlage und Einnahme → Barentnahme zu', () => {
    expect(kassenArtVon('ausgabe')).toBe('bareinlage');
    expect(kassenArtVon('einnahme')).toBe('barentnahme');
  });

  test('liefert für Kassenbewegungen keine Gegenbuchungsart', () => {
    expect(kassenArtVon('bareinlage')).toBeNull();
    expect(kassenArtVon('barentnahme')).toBeNull();
  });
});

describe('KassenPersonen (ADR 0004)', () => {
  test('kennt genau die beiden gesetzten Personen', () => {
    expect([...kassenPersonen()]).toStrictEqual([EINS, ZWEI]);
  });

  test('kennt ohne Einrichtung keine Person und ordnet Altbestand niemandem zu', () => {
    setzeKassenPersonen([]);
    try {
      expect(istKassenPerson(EINS)).toBe(false);
      expect(kassenPerson('bareinlage', null)).toBeNull();
    } finally {
      setzeKassenPersonen([EINS, ZWEI]);
    }
  });

  test('erkennt gültige Personen getrimmt', () => {
    expect(istKassenPerson(` ${EINS} `)).toBe(true);
    expect(istKassenPerson(ZWEI)).toBe(true);
    expect(istKassenPerson(null)).toBe(false);
    expect(istKassenPerson('')).toBe(false);
    expect(istKassenPerson('Person')).toBe(false);
  });

  test('ordnet Altbestand ohne Person beim Lesen der ersten Person zu', () => {
    expect(kassenPerson('bareinlage', null)).toBe(EINS);
    expect(kassenPerson('barentnahme', ' ')).toBe(EINS);
    expect(kassenPerson('barentnahme', ZWEI)).toBe(ZWEI);
    expect(kassenPerson('einnahme', null)).toBeNull();
    expect(kassenPerson('ausgabe', 'Lisa')).toBe('Lisa');
  });
});

describe('Bestehende Zeile in den Entwurf übernehmen', () => {
  test('übernimmt alle Felder und füllt die Altbestand-Person', () => {
    const zeile: AbrechnungEintrag = eintrag({
      art: 'bareinlage',
      datum: '2024-03-01',
      bezeichnung: 'Bareinlage',
      person: null,
      betrag: 500,
      notiz: 'Start',
      gegenbuchungId: 'kv-9',
      privatPerson: EINS,
    });
    expect(entwurfVonEintrag(zeile)).toStrictEqual(
      entwurf({
        art: 'bareinlage',
        datum: '2024-03-01',
        bezeichnung: 'Bareinlage',
        person: EINS,
        notiz: 'Start',
        anzahl: '1',
        betrag: '500',
        einzelpreis: '0',
        gegenbuchungId: 'kv-9',
        privatPerson: EINS,
        gegenbuchungAuswahl: 'kv-9',
        sammelIds: ['kv-9'],
      }),
    );
  });
});

describe('Geteilter Regelkatalog', () => {
  const katalogPfad = resolve(
    import.meta.dirname,
    '../../dashboard-api/features/abrechnung/buchungsregeln.json',
  );
  const katalog = JSON.parse(readFileSync(katalogPfad, 'utf8'));

  test('liefert den Wortlaut aus der Datei, die auch der Server einbettet', () => {
    expect(regelMeldungen).toStrictEqual(katalog.meldungen);
    expect(katalog).not.toHaveProperty('personen');
    const csproj = readFileSync(resolve(katalogPfad, '../../../dashboard-api.csproj'), 'utf8');
    expect(csproj).toContain('<EmbeddedResource Include="features/abrechnung/buchungsregeln.json"');
  });

  test('meldet jeden Verstoß mit dem Wortlaut des Katalogs', () => {
    const verstoesse = validiereBuchung(
      { ...leererEntwurf('ausgabe'), betrag: '0', alpakaIds: [] },
      'buchung',
    );
    expect(verstoesse.map(({ meldung }) => meldung)).toContain(katalog.meldungen.ausgabeEreignis);
  });
});

describe('Vorschlagslisten bauen', () => {
  const produkte: Produkt[] = [
    { id: 'wolle', name: 'Wolle', preis: 12, sortimentAus: null },
    { id: 'alt', name: 'Altes Produkt', preis: 9, sortimentAus: '2026-01-01' },
  ];

  test('stellt für Einnahmen das Systemprodukt, das Sortiment und Bekanntes voran', () => {
    const eintraege = [
      eintrag({ art: 'einnahme', bezeichnung: 'Wolle' }),
      eintrag({ art: 'einnahme', bezeichnung: 'Café' }),
      eintrag({ art: 'einnahme', bezeichnung: 'Café' }),
      eintrag({ art: 'ausgabe', bezeichnung: 'Futter' }),
      eintrag({ art: 'bareinlage', bezeichnung: 'Bareinlage' }),
    ];
    expect(einnahmeBezeichnungen(eintraege, produkte)).toStrictEqual([
      { text: 'Bareinlage', hinweis: 'System' },
      { text: 'Wolle', hinweis: 'Produkt' },
      { text: 'Café' },
    ]);
  });

  test('stellt für Ausgaben das Systemprodukt voran und dedupliziert', () => {
    const eintraege = [
      eintrag({ art: 'ausgabe', bezeichnung: 'Barentnahme' }),
      eintrag({ art: 'ausgabe', bezeichnung: 'Futter' }),
      eintrag({ art: 'einnahme', bezeichnung: 'Café' }),
    ];
    expect(ausgabeBezeichnungen(eintraege)).toStrictEqual([
      { text: 'Barentnahme', hinweis: 'System' },
      { text: 'Futter' },
    ]);
  });

  test('verlangt eindeutige Vorschlagstexte, die Liste ist nach Text gekeyt', () => {
    const eintraege = [
      eintrag({ art: 'ausgabe', bezeichnung: 'Futter', kategorie: 'Futter' }),
      eintrag({ art: 'ausgabe', kategorie: 'Tierarzt' }),
      eintrag({ art: 'ausgabe', kategorie: 'Tierarzt' }),
      eintrag({ art: 'einnahme', bezeichnung: 'Café', person: 'Anna' }),
      eintrag({ art: 'einnahme', bezeichnung: 'Milch', person: 'Anna' }),
      eintrag({ art: 'einnahme', bezeichnung: 'Cappuccino', person: 'Berta' }),
    ];
    expect(kategorieVorschlaege(eintraege)).toStrictEqual([
      'Futter',
      'Tierarzt',
      'Produkte',
      'Utensilien',
      'Weiteres',
    ]);
    expect(kundenVorschlaege(eintraege)).toStrictEqual(['Anna', 'Berta']);
    for (const liste of [
      einnahmeBezeichnungen(eintraege, produkte),
      ausgabeBezeichnungen(eintraege),
    ]) {
      expect(new Set(liste.map(({ text }) => text)).size).toBe(liste.length);
    }
  });
});
