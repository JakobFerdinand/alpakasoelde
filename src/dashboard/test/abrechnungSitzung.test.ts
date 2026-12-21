import { describe, expect, test, vi } from 'vitest';
import type { ApiResult } from '../src/utils/api';
import type { AbrechnungBuchung, AbrechnungEintrag } from '../src/utils/abrechnung';
import { erstelleAbrechnungSitzung } from '../src/utils/abrechnungSitzung';

const eintrag = (id: string, datum: string, extra: Partial<AbrechnungEintrag> = {}) =>
  ({
    id,
    quelle: 'buchung',
    art: 'ausgabe',
    datum,
    bezeichnung: `Buchung ${id}`,
    kategorie: null,
    person: null,
    notiz: null,
    alpakaIds: [],
    anzahl: 1,
    einzelpreis: 0,
    betrag: 10,
    bezahlt: true,
    gegenbuchungId: null,
    privatPerson: null,
    ...extra,
  }) satisfies AbrechnungEintrag;

const buchung = (extra: Partial<AbrechnungBuchung> = {}): AbrechnungBuchung => ({
  art: 'ausgabe',
  datum: '2026-03-01',
  bezeichnung: 'Heu',
  betrag: 20,
  ...extra,
});

const ok = <T>(data: T): ApiResult<T> => ({ ok: true, data });
const fehlschlag = (message: string): ApiResult<never> => ({
  ok: false,
  kind: 'status',
  status: 400,
  message,
});
const netzwerk = (): ApiResult<never> => ({ ok: false, kind: 'network', message: 'offline' });

type Anfrage = { pfad: string; methode: string; body?: unknown };

/** Fake API: handlers per "METHODE pfad"; unbekannte Anfragen scheitern im Netzwerk. */
const aufbau = (
  handler: Record<string, (anfrage: Anfrage) => ApiResult<unknown>>,
  optionen: { dev?: boolean; jahr?: number } = {},
) => {
  const anfragen: Anfrage[] = [];
  const request = vi.fn(async (pfad: string, init?: RequestInit) => {
    const methode = init?.method ?? 'GET';
    const anfrage: Anfrage = {
      pfad,
      methode,
      body: typeof init?.body === 'string' ? JSON.parse(init.body) : undefined,
    };
    anfragen.push(anfrage);
    const antwort = handler[`${methode} ${pfad}`]?.(anfrage) ?? netzwerk();
    // wie apiRequest: ohne Antwort gilt der German-Fallback der Anfrage
    return (
      !antwort.ok && antwort.kind === 'network' && (init as { fallback?: string })?.fallback
        ? { ...antwort, message: (init as { fallback: string }).fallback }
        : antwort
    ) as ApiResult<never>;
  });
  const stati: { text: string; istFehler: boolean }[] = [];
  let aenderungen = 0;
  const jahre = vi.fn();
  const sitzung = erstelleAbrechnungSitzung({
    request,
    dev: optionen.dev ?? false,
    jahr: () => optionen.jahr ?? 2026,
    onChange: () => aenderungen++,
    onStatus: (text, istFehler) => stati.push({ text, istFehler }),
    onJahre: jahre,
  });
  return {
    sitzung,
    anfragen,
    stati,
    jahre,
    letzterStatus: () => stati.at(-1),
    aenderungen: () => aenderungen,
  };
};

const LISTE = '/api/abrechnung?jahr=alle';

describe('laden', () => {
  test('sortiert die geladene Liste', async () => {
    const t = aufbau({
      [`GET ${LISTE}`]: () => ok([eintrag('b', '2026-05-01'), eintrag('a', '2026-01-01')]),
    });
    expect(await t.sitzung.laden()).toBeNull();
    expect(t.sitzung.eintraege?.map((e) => e.id)).toEqual(['a', 'b']);
  });

  test('meldet einen Fehler und lässt die Liste leer (Production)', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const t = aufbau({});
    expect(await t.sitzung.laden()).toBe('Die Abrechnung konnte nicht geladen werden.');
    expect(t.sitzung.eintraege).toBeNull();
  });

  test('Dev ohne API: Beispieldaten und Hinweis', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const t = aufbau({}, { dev: true });
    expect(await t.sitzung.laden()).toBeNull();
    expect(t.sitzung.eintraege?.length).toBeGreaterThan(0);
    expect(t.letzterStatus()?.text).toMatch(/Beispieldaten/);
  });

  test('ein neuerer Ladevorgang macht den älteren wirkungslos', async () => {
    let zaehler = 0;
    const t = aufbau({
      [`GET ${LISTE}`]: () => ok([eintrag(`x${++zaehler}`, '2026-01-01')]),
    });
    await Promise.all([t.sitzung.laden(), t.sitzung.laden()]);
    expect(t.sitzung.eintraege?.map((e) => e.id)).toEqual(['x2']);
  });
});

describe('speichern', () => {
  const start = [eintrag('a', '2026-01-01'), eintrag('c', '2026-06-01')];
  const mitListe = (h: Record<string, (a: Anfrage) => ApiResult<unknown>>, o = {}) =>
    aufbau({ [`GET ${LISTE}`]: () => ok(start), ...h }, o);

  test('neue Buchung wird lokal einsortiert, ohne Neuladen; Jahre werden aktualisiert', async () => {
    const t = mitListe({
      'POST /api/abrechnung': () => ok(eintrag('b', '2026-03-01', { bezeichnung: 'Heu' })),
    });
    await t.sitzung.laden();
    expect(await t.sitzung.speichern(buchung())).toBeNull();
    expect(t.sitzung.eintraege?.map((e) => e.id)).toEqual(['a', 'b', 'c']);
    expect(t.anfragen.filter((a) => a.pfad === LISTE)).toHaveLength(1);
    expect(t.jahre).toHaveBeenCalledOnce();
    expect(t.letzterStatus()).toEqual({
      text: 'Buchung "Heu" wurde gespeichert.',
      istFehler: false,
    });
  });

  test('Änderung ersetzt den Eintrag lokal per PUT', async () => {
    const t = mitListe({
      'PUT /api/abrechnung/a': () => ok(eintrag('a', '2026-09-01', { betrag: 99 })),
    });
    await t.sitzung.laden();
    expect(await t.sitzung.speichern(buchung(), 'a')).toBeNull();
    expect(t.sitzung.eintraege?.map((e) => e.id)).toEqual(['c', 'a']);
    expect(t.sitzung.eintraege?.[1].betrag).toBe(99);
    expect(t.anfragen.filter((a) => a.pfad === LISTE)).toHaveLength(1);
    expect(t.letzterStatus()?.text).toBe('Buchung wurde aktualisiert.');
  });

  test('Ablehnung der API wird als Fehlermeldung zurückgegeben, Liste bleibt', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const t = mitListe({ 'POST /api/abrechnung': () => fehlschlag('Betrag fehlt.') });
    await t.sitzung.laden();
    expect(await t.sitzung.speichern(buchung())).toBe('Betrag fehlt.');
    expect(t.sitzung.eintraege).toHaveLength(2);
  });

  test('Speichern mit neuer Verknüpfung lädt die ganze Liste neu (ADR 0005)', async () => {
    const nachher = [
      ...start,
      eintrag('b', '2026-03-01', { gegenbuchungId: 'z' }),
      eintrag('z', '2026-03-01'),
    ];
    let geladen = 0;
    const t = aufbau({
      [`GET ${LISTE}`]: () => ok(++geladen === 1 ? start : nachher),
      'POST /api/abrechnung': () => ok(eintrag('b', '2026-03-01', { gegenbuchungId: 'z' })),
    });
    await t.sitzung.laden();
    t.anfragen.length = 0;
    const verknuepfung = { person: 'Marlene Diermair' as const };
    expect(await t.sitzung.speichern(buchung({ kassenVerknuepfung: verknuepfung }))).toBeNull();
    expect(t.anfragen.map((a) => a.pfad)).toEqual(['/api/abrechnung', LISTE]);
    expect(t.sitzung.eintraege).toHaveLength(4);
    expect(t.jahre).toHaveBeenCalled();
  });

  test('Ändern einer bereits verknüpften Buchung lädt ebenfalls neu', async () => {
    const verknuepft = [
      eintrag('a', '2026-01-01', { gegenbuchungId: 'z' }),
      eintrag('z', '2026-01-01'),
    ];
    const t = aufbau({
      [`GET ${LISTE}`]: () => ok(verknuepft),
      'PUT /api/abrechnung/a': () => ok(eintrag('a', '2026-01-01', { gegenbuchungId: null })),
    });
    await t.sitzung.laden();
    t.anfragen.length = 0;
    await t.sitzung.speichern(buchung(), 'a');
    expect(t.anfragen.map((a) => a.pfad)).toEqual(['/api/abrechnung/a', LISTE]);
  });

  test('fehlgeschlagenes Neuladen nach verknüpftem Speichern verwirft die Liste statt Salden zu zeigen', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    let ladevorgang = 0;
    const t = aufbau({
      [`GET ${LISTE}`]: () => (++ladevorgang === 1 ? ok(start) : netzwerk()),
      'POST /api/abrechnung': () => ok(eintrag('b', '2026-03-01', { gegenbuchungId: 'z' })),
    });
    await t.sitzung.laden();
    expect(await t.sitzung.speichern(buchung())).toBeNull();
    expect(t.sitzung.eintraege).toBeNull();
    expect(t.letzterStatus()).toEqual({
      text: 'Buchungen gespeichert. Bitte die Abrechnung erneut laden.',
      istFehler: true,
    });
  });

  test('Dev ohne API: unverknüpfte Buchung bleibt lokal', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const t = mitListe({}, { dev: true });
    await t.sitzung.laden();
    expect(await t.sitzung.speichern(buchung())).toBeNull();
    expect(t.sitzung.eintraege).toHaveLength(3);
    expect(t.letzterStatus()?.text).toMatch(/Nur lokal/);
    expect(t.letzterStatus()?.istFehler).toBe(true);
  });

  test('Dev ohne API: verknüpfte Buchung wird nicht lokal vorgetäuscht', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const t = mitListe({}, { dev: true });
    await t.sitzung.laden();
    expect(
      await t.sitzung.speichern(buchung({ kassenVerknuepfung: { person: 'Marlene Diermair' } })),
    ).toBe('Die Buchung konnte nicht gespeichert werden.');
    expect(t.sitzung.eintraege).toHaveLength(2);
  });

  test('ohne Dev gibt es keinen lokalen Fallback', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const t = mitListe({});
    await t.sitzung.laden();
    expect(await t.sitzung.speichern(buchung())).toBe(
      'Die Buchung konnte nicht gespeichert werden.',
    );
    expect(t.sitzung.eintraege).toHaveLength(2);
  });
});

describe('loeschen', () => {
  test('entfernt eine unverknüpfte Buchung lokal ohne Neuladen', async () => {
    const t = aufbau({
      [`GET ${LISTE}`]: () => ok([eintrag('a', '2026-01-01'), eintrag('b', '2026-02-01')]),
      'DELETE /api/abrechnung/a': () => ok(undefined),
    });
    await t.sitzung.laden();
    expect(await t.sitzung.loeschen('a')).toBeNull();
    expect(t.sitzung.eintraege?.map((e) => e.id)).toEqual(['b']);
    expect(t.anfragen.filter((a) => a.pfad === LISTE)).toHaveLength(1);
    expect(t.letzterStatus()?.text).toBe('Buchung wurde gelöscht.');
  });

  test('verknüpftes Paar: gemeinsames Löschen und volles Neuladen (ADR 0005)', async () => {
    let geladen = 0;
    const t = aufbau({
      [`GET ${LISTE}`]: () =>
        ok(
          ++geladen === 1
            ? [
                eintrag('a', '2026-01-01', { gegenbuchungId: 'z' }),
                eintrag('z', '2026-01-01', { gegenbuchungId: 'a' }),
              ]
            : [],
        ),
      'DELETE /api/abrechnung/a?mitGegenbuchung=true': () => ok(undefined),
    });
    await t.sitzung.laden();
    expect(await t.sitzung.loeschen('a', true)).toBeNull();
    expect(t.sitzung.eintraege).toEqual([]);
  });

  test('fehlgeschlagenes Neuladen nach gemeinsamem Löschen verwirft die Liste', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    let geladen = 0;
    const t = aufbau({
      [`GET ${LISTE}`]: () =>
        ++geladen === 1 ? ok([eintrag('a', '2026-01-01', { gegenbuchungId: 'z' })]) : netzwerk(),
      'DELETE /api/abrechnung/a?mitGegenbuchung=true': () => ok(undefined),
    });
    await t.sitzung.laden();
    expect(await t.sitzung.loeschen('a', true)).toBeNull();
    expect(t.sitzung.eintraege).toBeNull();
    expect(t.letzterStatus()?.text).toBe('Buchungen gelöscht. Bitte die Abrechnung erneut laden.');
  });

  test('Ablehnung wird als Meldung zurückgegeben', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const t = aufbau({
      [`GET ${LISTE}`]: () => ok([eintrag('a', '2026-01-01')]),
      'DELETE /api/abrechnung/a': () => fehlschlag('Verknüpft.'),
    });
    await t.sitzung.laden();
    expect(await t.sitzung.loeschen('a')).toBe('Verknüpft.');
    expect(t.sitzung.eintraege).toHaveLength(1);
  });

  test('Dev ohne API: lokal löschen, aber nicht bei verknüpften Buchungen', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const t = aufbau(
      {
        [`GET ${LISTE}`]: () =>
          ok([eintrag('a', '2026-01-01'), eintrag('v', '2026-01-02', { gegenbuchungId: 'z' })]),
      },
      { dev: true },
    );
    await t.sitzung.laden();
    expect(await t.sitzung.loeschen('a')).toBeNull();
    expect(t.sitzung.eintraege?.map((e) => e.id)).toEqual(['v']);
    expect(await t.sitzung.loeschen('v', true)).toBe('Die Buchung konnte nicht gelöscht werden.');
    expect(t.sitzung.eintraege).toHaveLength(1);
  });
});

describe('Gutschein', () => {
  const gutschein = { datum: '2026-04-01', betrag: 50, verkauftAn: 'Anna' };
  const verknuepfung = { person: 'Marlene Diermair' as const };
  const gutscheinAntwort = () => ok({ gutscheinnummer: 'G-7' });

  test('ohne Verknüpfung: legt an und lädt die Liste neu', async () => {
    let geladen = 0;
    const t = aufbau({
      [`GET ${LISTE}`]: () =>
        ok(++geladen === 1 ? [] : [eintrag('g:G-7', '2026-04-01', { quelle: 'gutschein' })]),
      'POST /api/gutscheine': (a) => {
        expect(a.body).toEqual({
          kaufdatum: '2026-04-01',
          betrag: 50,
          eingeloestAm: null,
          verkauftAn: 'Anna',
        });
        return gutscheinAntwort();
      },
    });
    await t.sitzung.laden();
    expect(await t.sitzung.gutscheinSpeichern(gutschein)).toEqual({ id: 'g:G-7' });
    expect(t.sitzung.eintraege?.map((e) => e.id)).toEqual(['g:G-7']);
    expect(t.letzterStatus()).toEqual({
      text: 'Gutschein G-7 wurde gespeichert.',
      istFehler: false,
    });
    expect(t.jahre).toHaveBeenCalled();
  });

  test('mit Verknüpfung: erst Gutschein, dann Barentnahme, dann Neuladen', async () => {
    const t = aufbau({
      [`GET ${LISTE}`]: () => ok([]),
      'POST /api/gutscheine': gutscheinAntwort,
      'PUT /api/gutscheine/G-7/barentnahme': (a) => {
        expect(a.body).toEqual(verknuepfung);
        return ok(undefined);
      },
    });
    await t.sitzung.laden();
    t.anfragen.length = 0;
    expect(
      await t.sitzung.gutscheinSpeichern({ ...gutschein, kassenVerknuepfung: verknuepfung }),
    ).toEqual({
      id: 'g:G-7',
    });
    expect(t.anfragen.map((a) => `${a.methode} ${a.pfad}`)).toEqual([
      'POST /api/gutscheine',
      'PUT /api/gutscheine/G-7/barentnahme',
      `GET ${LISTE}`,
    ]);
    expect(t.letzterStatus()?.text).toBe('Gutschein G-7 wurde gespeichert.');
  });

  test('Gutschein-Anlage scheitert: Fehler, keine Verknüpfung versucht', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const t = aufbau({ 'POST /api/gutscheine': () => fehlschlag('Ungültig.') });
    expect(
      await t.sitzung.gutscheinSpeichern({ ...gutschein, kassenVerknuepfung: verknuepfung }),
    ).toEqual({
      fehler: 'Ungültig.',
    });
    expect(t.anfragen).toHaveLength(1);
  });

  test('Verknüpfung scheitert: Gutschein bleibt, Id wird gemeldet, Liste neu geladen; Wiederholung legt keinen zweiten an', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    let verknuepfungsversuche = 0;
    const t = aufbau({
      [`GET ${LISTE}`]: () => ok([eintrag('g:G-7', '2026-04-01', { quelle: 'gutschein' })]),
      'POST /api/gutscheine': gutscheinAntwort,
      'PUT /api/gutscheine/G-7/barentnahme': () =>
        ++verknuepfungsversuche === 1 ? fehlschlag('Betrag stimmt nicht.') : ok(undefined),
    });
    const ergebnis = await t.sitzung.gutscheinSpeichern({
      ...gutschein,
      kassenVerknuepfung: verknuepfung,
    });
    expect(ergebnis).toEqual({
      id: 'g:G-7',
      fehler:
        'Gutschein G-7 wurde gespeichert. Die Barentnahme konnte nicht zugeordnet werden: Betrag stimmt nicht.',
    });
    expect(t.sitzung.eintraege?.map((e) => e.id)).toEqual(['g:G-7']);
    expect(t.letzterStatus()?.istFehler).toBe(true);

    expect(await t.sitzung.gutscheinVerknuepfen('g:G-7', verknuepfung)).toBeNull();
    expect(
      t.anfragen.filter((a) => a.methode === 'POST' && a.pfad === '/api/gutscheine'),
    ).toHaveLength(1);
    expect(t.anfragen.filter((a) => a.pfad === '/api/gutscheine/G-7/barentnahme')).toHaveLength(2);
    expect(t.letzterStatus()).toEqual({
      text: 'Gutschein-Verknüpfung wurde aktualisiert.',
      istFehler: false,
    });
  });

  test('Verknüpfung scheitert und Neuladen scheitert ebenfalls: Liste wird verworfen', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    let geladen = 0;
    const t = aufbau({
      [`GET ${LISTE}`]: () => (++geladen === 1 ? ok([]) : netzwerk()),
      'POST /api/gutscheine': gutscheinAntwort,
      'PUT /api/gutscheine/G-7/barentnahme': () => fehlschlag('Nein.'),
    });
    await t.sitzung.laden();
    const ergebnis = await t.sitzung.gutscheinSpeichern({
      ...gutschein,
      kassenVerknuepfung: verknuepfung,
    });
    expect(ergebnis.id).toBe('g:G-7');
    expect(t.sitzung.eintraege).toBeNull();
  });

  test('ohne Verknüpfung und fehlgeschlagenes Neuladen: Hinweis zum erneuten Laden', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    let geladen = 0;
    const t = aufbau({
      [`GET ${LISTE}`]: () => (++geladen === 1 ? ok([]) : netzwerk()),
      'POST /api/gutscheine': gutscheinAntwort,
    });
    await t.sitzung.laden();
    expect(await t.sitzung.gutscheinSpeichern(gutschein)).toEqual({ id: 'g:G-7' });
    expect(t.sitzung.eintraege).toBeNull();
    expect(t.letzterStatus()).toEqual({
      text: 'Gutschein G-7 gespeichert. Bitte die Abrechnung erneut laden.',
      istFehler: true,
    });
  });

  test('gutscheinVerknuepfen: Ablehnung wird als Meldung zurückgegeben', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const t = aufbau({ 'PUT /api/gutscheine/G-7/barentnahme': () => fehlschlag('Nein.') });
    expect(await t.sitzung.gutscheinVerknuepfen('g:G-7', verknuepfung)).toBe('Nein.');
  });
});
