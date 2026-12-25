import { afterEach, beforeEach, describe, expect, test, vi } from 'vitest';
import type { AbrechnungEintrag } from '../src/utils/abrechnung';
import type { ApiResult } from '../src/utils/api';
import {
  erstelleBuchungsEditor,
  leererEditorZustand,
  type BuchungsEditorOptionen,
} from '../src/utils/buchungsEditor';
import { regelMeldungen } from '../src/utils/buchungsregeln';
import type { Produkt } from '../src/utils/produkte';
import { eintrag } from './fixtures/eintrag';
import { EINS } from './fixtures/personen';

const fuehrung: Produkt = {
  id: 'p1',
  name: 'Führung',
  preis: 12.5,
  sortimentAus: null,
} as Produkt;

const aufbau = (
  eintraege: AbrechnungEintrag[] = [],
  abweichend: Partial<BuchungsEditorOptionen> = {},
) => {
  const zustand = leererEditorZustand();
  const fakes = {
    speichern: vi.fn<BuchungsEditorOptionen['speichern']>(async () => null),
    loeschen: vi.fn<BuchungsEditorOptionen['loeschen']>(async () => null),
    gutscheinSpeichern: vi.fn<BuchungsEditorOptionen['gutscheinSpeichern']>(async () => ({
      id: 'g:7',
    })),
    gutscheinVerknuepfen: vi.fn<BuchungsEditorOptionen['gutscheinVerknuepfen']>(async () => null),
    sammelVerknuepfen: vi.fn<BuchungsEditorOptionen['sammelVerknuepfen']>(async () => null),
    produktAnlegen: vi.fn<BuchungsEditorOptionen['produktAnlegen']>(async () => null),
    jahrWechseln: vi.fn(),
    erfasst: vi.fn(),
  };
  const editor = erstelleBuchungsEditor({
    zustand,
    jahr: () => 2026,
    alleEintraege: () => eintraege,
    produkte: () => [fuehrung],
    request: async () => ({ ok: false, kind: 'network', message: 'offline' }),
    kategorieImFokus: () => false,
    ...fakes,
    ...abweichend,
  });
  return { zustand, editor, ...fakes };
};

beforeEach(() => {
  vi.useFakeTimers();
  vi.setSystemTime(new Date('2026-05-04T12:00:00'));
});
afterEach(() => vi.useRealTimers());

describe('entry sheet', () => {
  test('asks for the missing fields before saving', async () => {
    const { zustand, editor, speichern } = aufbau();
    editor.sheetOeffnen();
    await editor.sheetSpeichern();
    expect(zustand.formFehler).toBe('Bitte Anzahl und Einzelpreis eintragen.');

    editor.artChipWaehlen('ausgabe');
    await editor.sheetSpeichern();
    expect(zustand.formFehler).toBe('Bitte den Betrag eintragen.');

    zustand.erfassung.datum = '';
    await editor.sheetSpeichern();
    expect(zustand.formFehler).toBe('Bitte ein Datum angeben.');

    zustand.erfassung.datum = '2026-05-04';
    zustand.erfassung.betrag = '5';
    await editor.sheetSpeichern();
    expect(zustand.formFehler).toBe(regelMeldungen.bezeichnung);
    expect(speichern).not.toHaveBeenCalled();
  });

  test('saves, keeps date and direction for the next booking and asks for an unknown product', async () => {
    const { zustand, editor, speichern, erfasst, produktAnlegen } = aufbau();
    editor.sheetOeffnen();
    Object.assign(zustand.erfassung, {
      datum: '2026-04-01',
      bezeichnung: ' Wolle ',
      anzahl: '2',
      einzelpreis: '3,50',
    });
    await editor.sheetSpeichern();

    expect(speichern).toHaveBeenCalledWith(
      expect.objectContaining({ art: 'einnahme', bezeichnung: 'Wolle', betrag: 7 }),
    );
    expect(zustand.erfassung).toMatchObject({
      art: 'einnahme',
      datum: '2026-04-01',
      bezeichnung: '',
      einzelpreis: '',
    });
    expect(zustand.sheetZuletzt).toMatch(/^Gespeichert: Wolle \(.*7,00.*\)$/);
    expect(zustand.sheetOffen).toBe(true);
    expect(erfasst).toHaveBeenCalledOnce();
    expect(zustand.produktFrage).toEqual({ name: 'Wolle', preis: 3.5 });

    await editor.produktAnlegen();
    expect(produktAnlegen).toHaveBeenCalledWith({ name: 'Wolle', preis: 3.5 });
    expect(zustand.produktFrage).toBeNull();
  });

  test('does not ask for known products and keeps the draft on a rejected save', async () => {
    const speichern = vi.fn(async (): Promise<string | null> => 'Nein.');
    const { zustand, editor } = aufbau([], { speichern });
    editor.sheetOeffnen();
    Object.assign(zustand.erfassung, { bezeichnung: 'führung', einzelpreis: '5' });
    await editor.sheetSpeichern();
    expect(zustand).toMatchObject({ formFehler: 'Nein.', senden: false });
    expect(zustand.erfassung.bezeichnung).toBe('führung');

    speichern.mockResolvedValue(null);
    await editor.sheetSpeichern();
    expect(zustand.produktFrage).toBeNull();
    expect(zustand.formFehler).toBe('');
  });

  test('Leeren keeps the direction and resets the date to today', () => {
    const { zustand, editor } = aufbau();
    editor.artChipWaehlen('barentnahme');
    zustand.erfassung.datum = '2026-01-01';
    editor.erfassungLeeren();
    expect(zustand.erfassung).toMatchObject({
      art: 'ausgabe',
      datum: '2026-05-04',
      bezeichnung: '',
    });
  });
});

describe('Art switching', () => {
  test('changing the direction drops the system name and the link wish', () => {
    const { zustand, editor } = aufbau();
    editor.artChipWaehlen('bareinlage');
    expect(zustand.erfassung).toMatchObject({ art: 'bareinlage', bezeichnung: 'Bareinlage' });

    zustand.erfassung.privatPerson = EINS;
    zustand.erfassung.gegenbuchungAuswahl = 'neu';
    editor.richtungWaehlen('ausgabe');
    expect(zustand.erfassung).toMatchObject({
      art: 'ausgabe',
      bezeichnung: '',
      privatPerson: '',
      gegenbuchungAuswahl: '',
    });
  });

  test('the Einnahme chip leaves a Kassenbewegung', () => {
    const { zustand, editor } = aufbau();
    editor.artChipWaehlen('bareinlage');
    editor.artChipWaehlen('einnahme');
    expect(zustand.erfassung).toMatchObject({ art: 'einnahme', bezeichnung: '' });
  });

  test('choosing a system product turns the draft into a Kassenbewegung', () => {
    const { zustand, editor } = aufbau();
    zustand.erfassung.person = 'Anna';
    editor.bezeichnungWaehlen(zustand.erfassung, 'Bareinlage');
    expect(zustand.erfassung).toMatchObject({ art: 'bareinlage', person: '' });
    editor.bezeichnungWaehlen(zustand.erfassung, 'Heu');
    expect(zustand.erfassung.art).toBe('einnahme');
  });

  test('switching to Ausgabe leaves the Gutschein form, Einnahme keeps it', () => {
    const { zustand, editor } = aufbau();
    zustand.erfassung.datum = '2026-02-02';
    editor.artChipWaehlen('gutschein');
    expect(zustand.gutschein).toMatchObject({ bezeichnung: 'Gutschein', datum: '2026-02-02' });
    editor.richtungWaehlen('einnahme');
    expect(zustand.gutschein).not.toBeNull();
    editor.richtungWaehlen('ausgabe');
    expect(zustand.gutschein).toBeNull();
    expect(zustand.erfassung.art).toBe('ausgabe');
  });

  test('prefills the price of a chosen product', () => {
    const { zustand, editor } = aufbau();
    editor.bezeichnungWaehlen(zustand.erfassung, 'Führung');
    editor.preiseVorschlagen();
    expect(zustand.erfassung.einzelpreis).toBe('12,50');
  });
});

describe('new Gutschein', () => {
  const ausfuellen = (zustand: ReturnType<typeof aufbau>['zustand']) =>
    Object.assign(zustand.gutschein!, { person: ' Anna ', betrag: '50' });

  test('requires a buyer and a positive amount', async () => {
    const { zustand, editor, gutscheinSpeichern } = aufbau();
    editor.artChipWaehlen('gutschein');
    await editor.sheetSpeichern();
    expect(zustand.formFehler).toBe('Bitte den Käufer angeben.');
    zustand.gutschein!.person = 'Anna';
    await editor.sheetSpeichern();
    expect(zustand.formFehler).toBe(regelMeldungen.gutscheinBetrag);
    expect(gutscheinSpeichern).not.toHaveBeenCalled();
  });

  test('closes the sheet after saving', async () => {
    const { zustand, editor, gutscheinSpeichern } = aufbau();
    editor.sheetOeffnen();
    editor.artChipWaehlen('gutschein');
    ausfuellen(zustand);
    await editor.sheetSpeichern();
    expect(gutscheinSpeichern).toHaveBeenCalledWith({
      datum: '2026-05-04',
      betrag: 50,
      verkauftAn: 'Anna',
      kassenVerknuepfung: undefined,
    });
    expect(zustand).toMatchObject({ sheetOffen: false, gutschein: null });
  });

  test('after a failed link, saving again only retries the link', async () => {
    const gutscheinSpeichern = vi.fn(async () => ({ id: 'g:7', fehler: 'Zuordnung fehlt.' }));
    const { zustand, editor, gutscheinVerknuepfen, jahrWechseln } = aufbau([], {
      gutscheinSpeichern,
    });
    editor.sheetOeffnen();
    editor.artChipWaehlen('gutschein');
    ausfuellen(zustand);
    zustand.gutschein!.privatPerson = EINS;
    zustand.gutschein!.gegenbuchungAuswahl = 'neu';
    await editor.sheetSpeichern();
    expect(zustand).toMatchObject({
      gutschein: null,
      bearbeiteId: 'g:7',
      formFehler: 'Zuordnung fehlt.',
      senden: false,
    });
    expect(jahrWechseln).toHaveBeenCalledWith(2026);

    await editor.zeileSpeichern();
    expect(gutscheinVerknuepfen).toHaveBeenCalledWith('g:7', { person: EINS, buchungId: null });
    expect(gutscheinSpeichern).toHaveBeenCalledOnce();
    expect(zustand.bearbeiteId).toBeNull();
  });
});

describe('row editor', () => {
  const kasse = eintrag({
    id: 'k',
    art: 'barentnahme',
    datum: '2026-03-01',
    bezeichnung: 'Barentnahme',
    person: EINS,
    betrag: 30,
  });
  const einnahme = eintrag({ id: 'e', datum: '2026-03-01', bezeichnung: 'Wolle', betrag: 20 });

  test('checks the sum of a Sammelverknüpfung before writing anything', async () => {
    const { zustand, editor, speichern, sammelVerknuepfen } = aufbau([kasse, einnahme]);
    editor.zeileBearbeiten(kasse);
    zustand.bearbeitungsEntwurf.sammelIds = ['e'];
    await editor.zeileSpeichern();
    expect(zustand.formFehler).toBe(regelMeldungen.sammelSumme);
    expect(speichern).not.toHaveBeenCalled();

    zustand.bearbeitungsEntwurf.betrag = '20';
    await editor.zeileSpeichern();
    expect(speichern).toHaveBeenCalledWith(expect.objectContaining({ betrag: 20 }), 'k');
    expect(sammelVerknuepfen).toHaveBeenCalledWith('k', ['e']);
    expect(zustand.bearbeiteId).toBeNull();
  });

  test('stays open with the message when the save is rejected', async () => {
    const { zustand, editor, sammelVerknuepfen } = aufbau([kasse], {
      speichern: async () => 'Nein.',
    });
    editor.zeileBearbeiten(kasse);
    await editor.zeileSpeichern();
    expect(zustand).toMatchObject({ bearbeiteId: 'k', formFehler: 'Nein.' });
    expect(sammelVerknuepfen).not.toHaveBeenCalled();
  });

  test('asks for an unknown product after changing an Einnahme', async () => {
    const { zustand, editor } = aufbau([einnahme]);
    editor.zeileBearbeiten({ ...einnahme, einzelpreis: 20 });
    await editor.zeileSpeichern();
    expect(zustand.produktFrage).toEqual({ name: 'Wolle', preis: 20 });
  });
});

describe('cell edit', () => {
  const ausgabe = eintrag({
    id: 'a',
    art: 'ausgabe',
    datum: '2026-03-01',
    bezeichnung: 'Heu',
    kategorie: 'Futter',
    betrag: 10,
    einzelpreis: 0,
  });

  test.each([
    ['datum', 'morgen', 'Das Datum konnte nicht gelesen werden — z. B. 412 für 4.12.'],
    ['bezeichnung', '  ', 'Die Bezeichnung darf nicht leer sein.'],
    ['betrag', '-1', regelMeldungen.ausgabeBetrag],
  ] as const)('stays open on invalid %s', async (feld, wert, meldung) => {
    const { zustand, editor, speichern } = aufbau([ausgabe]);
    editor.zelleOeffnen(ausgabe, feld);
    zustand.zelle!.wert = wert;
    await editor.zelleSpeichern();
    expect(zustand.zelle).toEqual({ id: 'a', feld, wert });
    expect(zustand.formFehler).toBe(meldung);
    expect(speichern).not.toHaveBeenCalled();
  });

  test('closes an unchanged cell without saving', async () => {
    const { zustand, editor, speichern } = aufbau([ausgabe]);
    editor.zelleOeffnen(ausgabe, 'betrag');
    await editor.zelleSpeichern();
    expect(zustand.zelle).toBeNull();
    expect(speichern).not.toHaveBeenCalled();
  });

  test('saves the whole booking once and closes', async () => {
    const { zustand, editor, speichern } = aufbau([ausgabe]);
    editor.zelleOeffnen(ausgabe, 'datum');
    zustand.zelle!.wert = '412';
    await Promise.all([editor.zelleSpeichern(), editor.zelleSpeichern()]);
    expect(speichern).toHaveBeenCalledExactlyOnceWith(
      expect.objectContaining({ datum: '2026-12-04', bezeichnung: 'Heu' }),
      'a',
    );
    expect(zustand).toMatchObject({ zelle: null, zelleSenden: false, formFehler: '' });
  });

  test('stays open with the input when the server rejects the save', async () => {
    const speichern = vi.fn(async (): Promise<string | null> => 'Nein.');
    const { zustand, editor } = aufbau([ausgabe], { speichern });
    editor.zelleOeffnen(ausgabe, 'betrag');
    zustand.zelle!.wert = '25';
    await editor.zelleSpeichern();
    expect(zustand).toMatchObject({
      zelle: { id: 'a', feld: 'betrag', wert: '25' },
      zelleSenden: false,
      formFehler: 'Nein.',
    });

    speichern.mockResolvedValue(null);
    await editor.zelleSpeichern();
    expect(zustand).toMatchObject({ zelle: null, formFehler: '' });
  });

  test('returns to the rejected cell when the one opened meanwhile is untouched when the save is rejected', async () => {
    const { zustand, editor } = aufbau([ausgabe], { speichern: async () => 'Nein.' });
    editor.zelleOeffnen(ausgabe, 'betrag');
    zustand.zelle!.wert = '25';
    const speichern = editor.zelleSpeichern();
    editor.zelleOeffnen(ausgabe, 'datum');
    await speichern;
    expect(zustand.zelle).toMatchObject({ feld: 'betrag', wert: '25' });
    expect(zustand.formFehler).toBe('Nein.');
  });

  test('keeps typing in a cell opened meanwhile when the save is rejected', async () => {
    const { zustand, editor } = aufbau([ausgabe], { speichern: async () => 'Nein.' });
    editor.zelleOeffnen(ausgabe, 'betrag');
    zustand.zelle!.wert = '25';
    const speichern = editor.zelleSpeichern();
    editor.zelleOeffnen(ausgabe, 'datum');
    zustand.zelle!.wert = '412';
    await speichern;
    expect(zustand.zelle).toMatchObject({ feld: 'datum' });
    expect(zustand.formFehler).toBe('Nein.');
  });

  test('recomputes the amount from Anzahl and Einzelpreis', async () => {
    const verkauf = eintrag({
      id: 'v',
      datum: '2026-03-01',
      bezeichnung: 'Wolle',
      einzelpreis: 4,
      betrag: 4,
    });
    const { zustand, editor, speichern } = aufbau([verkauf]);
    editor.zelleOeffnen(verkauf, 'anzahl');
    zustand.zelle!.wert = '3';
    await editor.zelleSpeichern();
    expect(speichern).toHaveBeenCalledWith(expect.objectContaining({ anzahl: 3, betrag: 12 }), 'v');
  });

  test('opens the row editor to pick a person when the booking becomes a Kassenbewegung', async () => {
    const { zustand, editor, speichern } = aufbau([ausgabe]);
    editor.zelleOeffnen(ausgabe, 'bezeichnung');
    zustand.zelle!.wert = 'Barentnahme';
    await editor.zelleSpeichern();
    expect(zustand).toMatchObject({
      zelle: null,
      bearbeiteId: 'a',
      formFehler: regelMeldungen.kassenPerson,
    });
    expect(zustand.bearbeitungsEntwurf).toMatchObject({ art: 'barentnahme', person: '' });
    expect(speichern).not.toHaveBeenCalled();
  });

  test('edits the linked booking instead of the amount of its Kassenbewegung', () => {
    const partner = { ...ausgabe, gegenbuchungId: 'k' };
    const bewegung = eintrag({
      id: 'k',
      art: 'bareinlage',
      datum: '2026-03-01',
      gegenbuchungId: 'a',
    });
    const { zustand, editor } = aufbau([partner, bewegung]);
    editor.zelleOeffnen(bewegung, 'betrag');
    expect(zustand).toMatchObject({ zelle: null, bearbeiteId: 'a' });
  });
});

describe('deleting', () => {
  test('needs a second click and takes the linked booking along', async () => {
    const { zustand, editor, loeschen } = aufbau([eintrag({ id: 'a', gegenbuchungId: 'k' })]);
    await editor.loeschen('a');
    expect(loeschen).not.toHaveBeenCalled();
    expect(zustand.loeschBestaetigung).toBe('a');
    await editor.loeschen('a');
    expect(loeschen).toHaveBeenCalledWith('a', true);
    expect(zustand.loeschBestaetigung).toBeNull();
  });
});

describe('category suggestion', () => {
  const antwort: ApiResult<unknown> = {
    ok: true,
    data: { kategorie: 'Futter', wahrscheinlichkeit: 0.9 },
  };

  const mitAusgabe = () => {
    const request = vi.fn(async () => antwort);
    const fixture = aufbau([], { request: request as BuchungsEditorOptionen['request'] });
    fixture.editor.sheetOeffnen();
    fixture.editor.artChipWaehlen('ausgabe');
    fixture.zustand.erfassung.bezeichnung = 'Heuballen';
    return { ...fixture, request };
  };

  test('fills in the Kategorie after a typing pause and drops it on the next change', async () => {
    const { zustand, editor, request } = mitAusgabe();
    editor.kategorieVorschlagen();
    expect(request).not.toHaveBeenCalled();
    await vi.advanceTimersByTimeAsync(600);
    expect(zustand.erfassung.kategorie).toBe('Futter');

    zustand.erfassung.bezeichnung = '';
    editor.kategorieVorschlagen();
    expect(zustand.erfassung.kategorie).toBe('');
  });

  test('asks nothing once cancelled and keeps a typed Kategorie', async () => {
    const { zustand, editor, request } = mitAusgabe();
    editor.kategorieVorschlagen()!();
    await vi.advanceTimersByTimeAsync(600);
    expect(request).not.toHaveBeenCalled();

    editor.kategorieVorschlagen();
    editor.kategorieEingeben(zustand.erfassung, '');
    await vi.advanceTimersByTimeAsync(600);
    expect(zustand.erfassung.kategorie).toBe('');
  });
});
