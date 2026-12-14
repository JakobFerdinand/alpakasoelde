import { describe, expect, test } from 'vitest';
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
  KASSEN_PERSONEN,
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
    expect(validiereBuchung({ ...kasse, person: 'Marlene Diermair' })).toStrictEqual([]);
    expect(
      validiereBuchung({ ...kasse, person: 'Marlene Diermair', betrag: '0' }).map((v) => v.regel),
    ).toContain('kassenBetrag');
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
      entwurf({ privatPerson: 'Marlene Diermair', gegenbuchungAuswahl: 'neu', ...aenderungen });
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
        person: ' Jakob Wegenschimmel ',
        betrag: '25,5',
        notiz: 'Kiosk',
      }),
    );
    expect(buchung).toStrictEqual({
      art: 'barentnahme',
      datum: '2026-05-04',
      bezeichnung: 'Barentnahme',
      person: 'Jakob Wegenschimmel',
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
      verknuepfungVonEntwurf(
        entwurf({ privatPerson: 'Marlene Diermair', gegenbuchungAuswahl: 'neu' }),
      ),
    ).toStrictEqual({ person: 'Marlene Diermair', buchungId: null });
    expect(
      verknuepfungVonEntwurf(
        entwurf({ privatPerson: 'Marlene Diermair', gegenbuchungAuswahl: 'kv-1' }),
      ),
    ).toStrictEqual({ person: 'Marlene Diermair', buchungId: 'kv-1' });
    // Eine Kassenbewegung selbst kann nicht verknüpft werden.
    expect(
      verknuepfungVonEntwurf(
        entwurf({ art: 'bareinlage', bezeichnung: 'Bareinlage', privatPerson: 'Marlene Diermair' }),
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
  test('kennt genau die beiden gültigen Personen', () => {
    expect([...KASSEN_PERSONEN]).toStrictEqual(['Marlene Diermair', 'Jakob Wegenschimmel']);
  });

  test('erkennt gültige Personen getrimmt', () => {
    expect(istKassenPerson(' Marlene Diermair ')).toBe(true);
    expect(istKassenPerson('Jakob Wegenschimmel')).toBe(true);
    expect(istKassenPerson(null)).toBe(false);
    expect(istKassenPerson('')).toBe(false);
    expect(istKassenPerson('Marlene')).toBe(false);
  });

  test('ordnet Altbestand ohne Person beim Lesen Marlene Diermair zu', () => {
    expect(kassenPerson('bareinlage', null)).toBe('Marlene Diermair');
    expect(kassenPerson('barentnahme', ' ')).toBe('Marlene Diermair');
    expect(kassenPerson('barentnahme', 'Jakob Wegenschimmel')).toBe('Jakob Wegenschimmel');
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
      privatPerson: 'Marlene Diermair',
    });
    expect(entwurfVonEintrag(zeile)).toStrictEqual(
      entwurf({
        art: 'bareinlage',
        datum: '2024-03-01',
        bezeichnung: 'Bareinlage',
        person: 'Marlene Diermair',
        notiz: 'Start',
        anzahl: '1',
        betrag: '500',
        einzelpreis: '0',
        gegenbuchungId: 'kv-9',
        privatPerson: 'Marlene Diermair',
        gegenbuchungAuswahl: 'kv-9',
      }),
    );
  });
});

describe('Parität mit der Server-Validierung', () => {
  // Server-Katalog, transkribiert aus src/dashboard-api/features/abrechnung/
  // (AbrechnungValidierung.cs, KassenVerknuepfungen.cs, KassenPersonen.cs).
  // Die Meldungen werden als Daten gelesen — kein geteilter Code.
  // `client === server` heißt: der Client übernimmt den Server-Wortlaut;
  // sonst behält der Client seinen eigenen Text (UX bleibt).
  const serverRegeln = [
    {
      regel: 'einnahmeAnzahl',
      server: 'Die Anzahl muss größer als 0 sein.',
      client: 'Die Anzahl muss größer als 0 sein.',
    },
    {
      regel: 'einnahmeEinzelpreis',
      server: 'Der Einzelpreis muss größer als 0 sein.',
      client: 'Der Einzelpreis muss größer als 0 sein.',
    },
    {
      regel: 'kassenBetrag',
      server: 'Der Betrag muss größer als 0 sein.',
      client: 'Der Betrag muss größer als 0 sein.',
    },
    {
      regel: 'kassenPerson',
      server: 'Bitte Marlene Diermair oder Jakob Wegenschimmel als Person auswählen.',
      client: 'Bitte eine Person auswählen.',
    },
    {
      regel: 'ausgabeBetrag',
      server: 'Der Betrag darf nicht negativ sein.',
      client: 'Der Betrag darf nicht negativ sein.',
    },
    {
      regel: 'ausgabeEreignis',
      server: 'Eine Ausgabe ohne Betrag muss mindestens ein Alpaka zugeordnet bekommen.',
      client: 'Bei Betrag 0 bitte mindestens ein Alpaka auswählen.',
    },
    {
      regel: 'ausgabeKategorie',
      server: 'Die Kategorie darf nicht leer sein.',
      client: 'Bitte eine Kategorie angeben.',
    },
    {
      regel: 'verknuepfungOffeneEinnahme',
      server: 'Eine offene Einnahme kann noch nicht mit einer Barentnahme verknüpft werden.',
      client: 'Eine offene Einnahme kann noch nicht mit einer Barentnahme verknüpft werden.',
    },
    {
      regel: 'verknuepfungBetrag',
      server: 'Für eine Verknüpfung muss der Betrag größer als 0 sein.',
      client: 'Für eine Verknüpfung muss der Betrag größer als 0 sein.',
    },
  ] as const;

  // Reine Eingabe-Führung ohne Server-Gegenstück.
  const nurClientRegeln = [
    'datum',
    'bezeichnung',
    'verknuepfungPerson',
    'verknuepfungAuswahl',
    'gutscheinBetrag',
  ] as const;

  test('deckt jede Server-Regel mit einer Client-Regel ab und umgekehrt', () => {
    expect([...Object.keys(regelMeldungen)].sort()).toStrictEqual(
      [...serverRegeln.map(({ regel }) => regel), ...nurClientRegeln].sort(),
    );
  });

  test.each(serverRegeln)('hält bei „$regel“ den gepinnten Wortlaut', ({ regel, client }) => {
    expect(regelMeldungen[regel]).toBe(client);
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
