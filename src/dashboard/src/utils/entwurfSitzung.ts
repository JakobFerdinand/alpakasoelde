/**
 * Lifecycle of one editorial draft, shared by the Seiten and Veranstaltungen
 * editors: the list of Stände, the open one with its unsaved-changes flag,
 * save and publish against `{id, basis, version}` and photo handling. No
 * Svelte: the page renders `zustand`, keeps the editable content it receives
 * through `onGeoeffnet` and reports edits with `aendern`. Stände are never
 * mutated, so the page holds them as `$state.raw`.
 */

import type { ApiResult } from './api';
import type { Stand } from './redaktion';

export interface EntwurfZustand<T> {
  liste: Stand<T>[];
  /** The open Stand; `undefined` on the overview. */
  stand: Stand<T> | undefined;
  geaendert: boolean;
  /** A request or photo is being processed; the page locks its inputs. */
  beschaeftigt: boolean;
  /** The list has been loaded at least once. */
  bereit: boolean;
  veroeffentlichbar: boolean;
  fehler: string;
  meldung: string;
}

export interface EntwurfSitzungOptionen<T> {
  endpoint: string;
  /** Same signature as `apiRequest`; tests pass a fake. */
  request: <R>(path: string, options?: RequestInit) => Promise<ApiResult<R>>;
  bestaetigen: (frage: string) => boolean;
  /** Turns a chosen file into a JPEG data URL. */
  foto: (datei: File) => Promise<string>;
  fotoFehler: string;
  /** Message after a successful publish. */
  uebermittelt: string;
  sortiere?: (liste: Stand<T>[]) => Stand<T>[];
  /** May migrate the content to be edited; returns whether it now counts as unsaved. */
  vorbereiten?: (inhalt: T, ausVersion: boolean) => boolean;
  /** Another Stand was opened (`undefined`: overview). `inhalt` is the page's own copy. */
  onGeoeffnet: (inhalt: T | undefined, stand: Stand<T> | undefined) => void;
  /** Name of the open draft in the publish confirmation. */
  name: () => string;
  /** The open draft as it is saved; `id` is also used to publish. */
  entwurf: () => { id: string; inhalt: T; bild?: string };
  /** `zustand` was replaced. */
  onChange: () => void;
}

export interface EntwurfSitzung<T> {
  readonly zustand: EntwurfZustand<T>;
  /** Reloads the list and reopens `id`, or shows the overview. */
  laden(id?: string): Promise<void>;
  /** Opens a Stand, optionally with another version of its content as unsaved draft. */
  oeffnen(stand?: Stand<T>, version?: T): void;
  aendern(): void;
  /** Saves the draft, or publishes the saved one; then reloads it. */
  speichern(veroeffentlichen: boolean): Promise<void>;
  /** Reads a photo that stays local until the draft is saved. */
  fotoWaehlen(datei: File, uebernehmen: (dataUrl: string) => void): Promise<void>;
  /** Uploads a photo right away and hands over its `src`. */
  fotoHochladen(datei: File, uebernehmen: (src: string) => void | Promise<void>): Promise<void>;
}

const JSON_HEADER = { 'Content-Type': 'application/json' };

export const erstelleEntwurfSitzung = <T>(
  optionen: EntwurfSitzungOptionen<T>,
): EntwurfSitzung<T> => {
  const { endpoint, request } = optionen;
  let zustand: EntwurfZustand<T> = {
    liste: [],
    stand: undefined,
    geaendert: false,
    beschaeftigt: true,
    bereit: false,
    veroeffentlichbar: false,
    fehler: '',
    meldung: '',
  };

  const setzen = (aenderung: Partial<EntwurfZustand<T>>) => {
    const neu = { ...zustand, ...aenderung };
    neu.veroeffentlichbar =
      !neu.beschaeftigt &&
      !neu.geaendert &&
      ['Entwurf', 'Übertragung offen'].includes(neu.stand?.status ?? '');
    zustand = neu;
    optionen.onChange();
  };

  function aendern() {
    if (!zustand.geaendert) setzen({ geaendert: true });
  }

  function oeffnen(stand?: Stand<T>, version?: T) {
    if (zustand.geaendert && !optionen.bestaetigen('Ungespeicherte Eingaben verwerfen?')) return;
    const inhalt = stand && structuredClone(version ?? stand.inhalt);
    const ausVersion = version !== undefined;
    const geaendert = !!inhalt && (optionen.vorbereiten?.(inhalt, ausVersion) ?? ausVersion);
    optionen.onGeoeffnet(inhalt, stand);
    setzen({ stand, geaendert, fehler: '', meldung: '' });
  }

  async function laden(id?: string, meldung = '') {
    setzen({ beschaeftigt: true, fehler: '' });
    const res = await request<Stand<T>[]>(endpoint);
    if (res.ok) {
      const liste = optionen.sortiere?.(res.data) ?? res.data;
      setzen({ bereit: true, liste });
      oeffnen(liste.find((s) => s.id === id));
      setzen({ meldung });
    } else if (res.kind !== 'aborted') setzen({ fehler: res.message });
    setzen({ beschaeftigt: false });
  }

  /** Sends a write; reports its error and resolves to `null` when it failed. */
  async function senden<R>(
    path: string,
    method: string,
    body: unknown,
  ): Promise<{ data: R } | null> {
    const res = await request<R>(path, {
      method,
      headers: JSON_HEADER,
      body: JSON.stringify(body),
    });
    if (res.ok) return res;
    if (res.kind !== 'aborted') setzen({ fehler: res.message });
    return null;
  }

  async function speichern(veroeffentlichen: boolean) {
    const { stand, beschaeftigt, geaendert } = zustand;
    if (!stand || beschaeftigt) return;
    const { id, inhalt, bild } = optionen.entwurf();
    if (
      veroeffentlichen &&
      (geaendert ||
        !optionen.bestaetigen(`„${optionen.name()}“ auf alpakasoelde.at veröffentlichen?`))
    )
      return;
    setzen({ beschaeftigt: true, fehler: '', meldung: '' });
    const { basis, version } = stand;
    const res = await senden(endpoint, veroeffentlichen ? 'POST' : 'PUT', {
      id,
      basis,
      version,
      ...(veroeffentlichen ? {} : { inhalt, bild }),
    });
    if (!res) return setzen({ beschaeftigt: false });
    setzen({ geaendert: false });
    await laden(
      id,
      veroeffentlichen ? optionen.uebermittelt : 'Entwurf für euch beide gespeichert.',
    );
  }

  /** Locks the page while a photo is processed; unreadable files get `fotoFehler`. */
  async function mitFoto(datei: File, verarbeiten: (dataUrl: string) => Promise<void>) {
    setzen({ beschaeftigt: true, fehler: '' });
    try {
      await verarbeiten(await optionen.foto(datei));
    } catch {
      setzen({ fehler: optionen.fotoFehler });
    } finally {
      setzen({ beschaeftigt: false });
    }
  }

  const fotoWaehlen = (datei: File, uebernehmen: (dataUrl: string) => void) =>
    mitFoto(datei, async (dataUrl) => {
      uebernehmen(dataUrl);
      aendern();
    });

  const fotoHochladen = (datei: File, uebernehmen: (src: string) => void | Promise<void>) => {
    setzen({ meldung: '' });
    return mitFoto(datei, async (dataUrl) => {
      const res = await senden<{ src: string }>(`${endpoint}?upload=1`, 'PUT', {
        bild: dataUrl.split(',')[1],
      });
      if (!res) return;
      await uebernehmen(res.data.src);
      aendern();
    });
  };

  return {
    get zustand() {
      return zustand;
    },
    laden: (id) => laden(id),
    oeffnen,
    aendern,
    speichern,
    fotoWaehlen,
    fotoHochladen,
  };
};
