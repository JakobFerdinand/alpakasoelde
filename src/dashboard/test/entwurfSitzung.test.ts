import { describe, expect, test, vi } from 'vitest';
import type { ApiResult } from '../src/utils/api';
import type { Stand } from '../src/utils/redaktion';
import { erstelleEntwurfSitzung, type EntwurfSitzungOptionen } from '../src/utils/entwurfSitzung';

type Text = { title: string };

const stand = (id: string, extra: Partial<Stand<Text>> = {}): Stand<Text> => ({
  id,
  version: 3,
  basis: 'sha1',
  status: 'Entwurf',
  inhalt: { title: `Titel ${id}` },
  verlauf: [],
  ...extra,
});

const ok = <T>(data: T): ApiResult<T> => ({ ok: true, data });
const fehlschlag = (message: string): ApiResult<never> => ({
  ok: false,
  kind: 'status',
  status: 409,
  message,
});

type Anfrage = { pfad: string; methode: string; body?: unknown };

/** Fake API: Antworten per "METHODE pfad", Standard ist eine leere Liste bzw. ok. */
const aufbau = (
  antworten: Record<string, ApiResult<unknown>> = {},
  optionen: Partial<EntwurfSitzungOptionen<Text>> = {},
) => {
  const anfragen: Anfrage[] = [];
  const request = vi.fn(async (pfad: string, init?: RequestInit) => {
    const methode = init?.method ?? 'GET';
    anfragen.push({
      pfad,
      methode,
      body: typeof init?.body === 'string' ? JSON.parse(init.body) : undefined,
    });
    return (antworten[`${methode} ${pfad}`] ??
      ok(methode === 'GET' ? [stand('a'), stand('b')] : {})) as ApiResult<never>;
  });
  let inhalt: Text | undefined;
  const bestaetigen = vi.fn((_frage: string) => true);
  const sitzung = erstelleEntwurfSitzung<Text>({
    endpoint: '/api/x',
    request,
    bestaetigen,
    foto: async () => 'data:image/jpeg;base64,QUJD',
    fotoFehler: 'Foto kaputt.',
    uebermittelt: 'Übermittelt.',
    name: () => inhalt?.title ?? '',
    entwurf: () => ({ id: sitzung.zustand.stand!.id || 'neu', inhalt: inhalt! }),
    onGeoeffnet: (neu) => (inhalt = neu),
    onChange: () => {},
    ...optionen,
  });
  return { sitzung, anfragen, bestaetigen, inhalt: () => inhalt };
};

const datei = {} as File;

/** Wie auf der Seite: bearbeitet wird erst nach dem Laden. */
const geladen = async (antworten: Record<string, ApiResult<unknown>> = {}) => {
  const alles = aufbau(antworten);
  await alles.sitzung.laden();
  alles.anfragen.length = 0;
  return alles;
};

describe('laden und öffnen', () => {
  test('lädt die Liste, sortiert sie und zeigt die Übersicht', async () => {
    const { sitzung, inhalt } = aufbau(
      {},
      { sortiere: (liste) => [...liste].sort((x, y) => y.id.localeCompare(x.id)) },
    );
    expect(sitzung.zustand).toMatchObject({ beschaeftigt: true, bereit: false });
    await sitzung.laden();
    expect(sitzung.zustand.liste.map((s) => s.id)).toEqual(['b', 'a']);
    expect(sitzung.zustand).toMatchObject({ beschaeftigt: false, bereit: true, fehler: '' });
    expect(sitzung.zustand.stand).toBeUndefined();
    expect(inhalt()).toBeUndefined();
  });

  test('meldet einen Ladefehler', async () => {
    const { sitzung } = aufbau({ 'GET /api/x': fehlschlag('Kaputt.') });
    await sitzung.laden();
    expect(sitzung.zustand).toMatchObject({
      fehler: 'Kaputt.',
      bereit: false,
      beschaeftigt: false,
    });
  });

  test('bearbeitet eine Kopie des Inhalts', async () => {
    const { sitzung, inhalt } = aufbau();
    const eintrag = stand('a');
    sitzung.oeffnen(eintrag);
    inhalt()!.title = 'anders';
    expect(eintrag.inhalt.title).toBe('Titel a');
    expect(sitzung.zustand.geaendert).toBe(false);
  });

  test('eine Version aus dem Verlauf gilt als ungespeichert', () => {
    const { sitzung, inhalt } = aufbau();
    sitzung.oeffnen(stand('a'), { title: 'früher' });
    expect(inhalt()).toEqual({ title: 'früher' });
    expect(sitzung.zustand.geaendert).toBe(true);
  });

  test('vorbereiten kann einen Stand als geändert markieren', () => {
    const { sitzung, inhalt } = aufbau(
      {},
      {
        vorbereiten: (text) => {
          text.title = 'migriert';
          return true;
        },
      },
    );
    sitzung.oeffnen(stand('a'));
    expect(inhalt()).toEqual({ title: 'migriert' });
    expect(sitzung.zustand.geaendert).toBe(true);
  });

  test('fragt vor dem Verwerfen ungespeicherter Eingaben', () => {
    const { sitzung, bestaetigen } = aufbau();
    sitzung.oeffnen(stand('a'));
    sitzung.aendern();
    bestaetigen.mockReturnValueOnce(false);
    sitzung.oeffnen();
    expect(bestaetigen).toHaveBeenLastCalledWith('Ungespeicherte Eingaben verwerfen?');
    expect(sitzung.zustand.stand?.id).toBe('a');
    sitzung.oeffnen();
    expect(sitzung.zustand).toMatchObject({ stand: undefined, geaendert: false });
  });
});

describe('speichern und veröffentlichen', () => {
  test('speichert den Entwurf per PUT und lädt den Stand neu', async () => {
    const { sitzung, anfragen, bestaetigen, inhalt } = await geladen();
    sitzung.oeffnen(stand('a'));
    inhalt()!.title = 'neu';
    sitzung.aendern();
    await sitzung.speichern(false);
    expect(anfragen[0]).toEqual({
      pfad: '/api/x',
      methode: 'PUT',
      body: { id: 'a', basis: 'sha1', version: 3, inhalt: { title: 'neu' } },
    });
    expect(anfragen[1].methode).toBe('GET');
    expect(bestaetigen).not.toHaveBeenCalled();
    expect(sitzung.zustand).toMatchObject({
      geaendert: false,
      beschaeftigt: false,
      meldung: 'Entwurf für euch beide gespeichert.',
    });
    expect(sitzung.zustand.stand?.id).toBe('a');
  });

  test('veröffentlicht nach Rückfrage per POST ohne Inhalt', async () => {
    const { sitzung, anfragen, bestaetigen } = await geladen();
    sitzung.oeffnen(stand('a'));
    expect(sitzung.zustand.veroeffentlichbar).toBe(true);
    await sitzung.speichern(true);
    expect(bestaetigen).toHaveBeenCalledWith('„Titel a“ auf alpakasoelde.at veröffentlichen?');
    expect(anfragen[0]).toEqual({
      pfad: '/api/x',
      methode: 'POST',
      body: { id: 'a', basis: 'sha1', version: 3 },
    });
    expect(sitzung.zustand.meldung).toBe('Übermittelt.');
  });

  test('veröffentlicht weder ohne Zustimmung noch mit ungespeicherten Eingaben', async () => {
    const { sitzung, anfragen, bestaetigen } = await geladen();
    sitzung.oeffnen(stand('a'));
    bestaetigen.mockReturnValueOnce(false);
    await sitzung.speichern(true);
    sitzung.aendern();
    expect(sitzung.zustand.veroeffentlichbar).toBe(false);
    await sitzung.speichern(true);
    expect(anfragen).toEqual([]);
  });

  test('nur Entwürfe und offene Übertragungen sind veröffentlichbar', async () => {
    const { sitzung } = await geladen();
    for (const [status, erwartet] of [
      ['Entwurf', true],
      ['Übertragung offen', true],
      ['In Git', false],
      ['Git-Änderung prüfen', false],
    ] as const) {
      sitzung.oeffnen(stand('a', { status }));
      expect(sitzung.zustand.veroeffentlichbar).toBe(erwartet);
    }
  });

  test('behält die Eingaben bei einem Konflikt', async () => {
    const { sitzung, anfragen } = await geladen({ 'PUT /api/x': fehlschlag('Stand geändert.') });
    sitzung.oeffnen(stand('a'));
    sitzung.aendern();
    await sitzung.speichern(false);
    expect(anfragen).toHaveLength(1);
    expect(sitzung.zustand).toMatchObject({
      fehler: 'Stand geändert.',
      geaendert: true,
      beschaeftigt: false,
    });
  });
});

describe('Fotos', () => {
  test('ein lokales Foto wird ohne Anfrage übernommen', async () => {
    const { sitzung, anfragen } = aufbau();
    const uebernehmen = vi.fn();
    await sitzung.fotoWaehlen(datei, uebernehmen);
    expect(uebernehmen).toHaveBeenCalledWith('data:image/jpeg;base64,QUJD');
    expect(anfragen).toEqual([]);
    expect(sitzung.zustand).toMatchObject({ geaendert: true, beschaeftigt: false });
  });

  test('ein unlesbares Foto meldet den Fehler der Seite', async () => {
    const { sitzung } = aufbau({}, { foto: () => Promise.reject(new Error('defekt')) });
    await sitzung.fotoWaehlen(datei, vi.fn());
    expect(sitzung.zustand).toMatchObject({
      fehler: 'Foto kaputt.',
      geaendert: false,
      beschaeftigt: false,
    });
  });

  test('lädt ein Foto hoch und übergibt dessen Adresse', async () => {
    const { sitzung, anfragen } = aufbau({ 'PUT /api/x?upload=1': ok({ src: 'bild.jpg' }) });
    const uebernehmen = vi.fn();
    await sitzung.fotoHochladen(datei, uebernehmen);
    expect(anfragen[0].body).toEqual({ bild: 'QUJD' });
    expect(uebernehmen).toHaveBeenCalledWith('bild.jpg');
    expect(sitzung.zustand).toMatchObject({ geaendert: true, beschaeftigt: false });
  });

  test('ein abgelehnter Upload ändert nichts', async () => {
    const { sitzung } = aufbau({ 'PUT /api/x?upload=1': fehlschlag('Zu groß.') });
    const uebernehmen = vi.fn();
    await sitzung.fotoHochladen(datei, uebernehmen);
    expect(uebernehmen).not.toHaveBeenCalled();
    expect(sitzung.zustand).toMatchObject({
      fehler: 'Zu groß.',
      geaendert: false,
      beschaeftigt: false,
    });
  });
});
