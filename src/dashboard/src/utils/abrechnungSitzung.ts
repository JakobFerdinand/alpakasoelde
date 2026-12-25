/**
 * Client state of the Abrechnung page: the full entry list (all years) and the
 * write operations on it. Owns the reload policy (ADR 0005: writes that touch a
 * linked pair reload the whole list instead of merging locally), the dev
 * fallback without an API and the partial-failure results of the Gutschein
 * create-then-link flow. No Svelte: the page renders `eintraege` and reports
 * changes through the callbacks; `request` is the only seam to the API.
 */

import { RequestGate, type ApiResult } from './api';
import type { AbrechnungBuchung, AbrechnungEintrag } from './abrechnung';
import { devEintraege } from './devdaten';
import type { Gutschein } from './gutschein';
import { sortiereBuchungen } from './verknuepfungen';

export type AbrechnungKassenVerknuepfung = NonNullable<AbrechnungBuchung['kassenVerknuepfung']>;

export interface GutscheinEntwurf {
  datum: string;
  betrag: number;
  verkauftAn: string;
  kassenVerknuepfung?: AbrechnungBuchung['kassenVerknuepfung'];
}

export interface AbrechnungSitzungOptionen {
  /** Same signature as `apiRequest`; tests pass a fake. */
  request: <T>(
    path: string,
    options?: RequestInit & { fallback?: string },
  ) => Promise<ApiResult<T>>;
  /** Dev build without API: failed writes stay local, failed loads show sample data. */
  dev: boolean;
  /** Currently selected year, used for the dev sample data. */
  jahr: () => number;
  /** `eintraege` was replaced. */
  onChange: () => void;
  onStatus: (text: string, istFehler: boolean) => void;
  /** The set of years with data may have changed. */
  onJahre: () => void;
}

export interface AbrechnungSitzung {
  /** All entries of all years, sorted; `null` while loading or after a failed reload. */
  readonly eintraege: AbrechnungEintrag[] | null;
  /** Loads the list; resolves to an error message for the page, or `null`. */
  laden(): Promise<string | null>;
  /** Saves a new (no `id`) or changed own entry; resolves to an error message or `null`. */
  speichern(buchung: AbrechnungBuchung, id?: string): Promise<string | null>;
  loeschen(id: string, mitGegenbuchung?: boolean): Promise<string | null>;
  /**
   * Creates a Gutschein, then links its Barentnahme. When only the link fails,
   * `id` and `fehler` are both set: retry with `gutscheinVerknuepfen`, which
   * never creates a second Gutschein.
   */
  gutscheinSpeichern(gutschein: GutscheinEntwurf): Promise<{ id?: string; fehler?: string }>;
  gutscheinVerknuepfen(
    id: string,
    verknuepfung: AbrechnungKassenVerknuepfung,
  ): Promise<string | null>;
  /** Ersetzt die zu einer Kassenbewegung gehörenden Buchungen; resolves to an error message or `null`. */
  sammelVerknuepfen(kassenId: string, buchungIds: string[]): Promise<string | null>;
  dispose(): void;
}

const JSON_HEADER = { 'Content-Type': 'application/json' };

export const erstelleAbrechnungSitzung = (
  optionen: AbrechnungSitzungOptionen,
): AbrechnungSitzung => {
  const { request, dev } = optionen;
  const gate = new RequestGate();
  let eintraege: AbrechnungEintrag[] | null = null;

  const setzen = (neu: AbrechnungEintrag[] | null) => {
    eintraege = neu;
    optionen.onChange();
  };
  const status = (text: string, istFehler = false) => optionen.onStatus(text, istFehler);

  /** Aborted requests get a fixed hint, otherwise the API message is returned. */
  const fehlermeldung = (outcome: Extract<ApiResult<unknown>, { ok: false }>): string => {
    if (outcome.kind === 'aborted') return 'Die Anfrage wurde abgebrochen.';
    console.error(outcome.message);
    return outcome.message;
  };

  /** Reloads all years; `ladefehler` is only set when the load really failed. */
  async function neuLaden(): Promise<{ geladen: boolean; ladefehler: boolean }> {
    const signal = gate.start();
    const outcome = await request<AbrechnungEintrag[]>('/api/abrechnung?jahr=alle', {
      signal,
      fallback: 'Die Abrechnung konnte nicht geladen werden.',
    });
    if (!gate.isCurrent(signal)) return { geladen: false, ladefehler: false };
    if (outcome.ok && Array.isArray(outcome.data)) {
      setzen(sortiereBuchungen(outcome.data));
      return { geladen: true, ladefehler: false };
    }
    if (outcome.ok || outcome.kind !== 'aborted') {
      console.error(outcome.ok ? 'Ungültige Abrechnungsdaten.' : outcome.message);
      if (dev) {
        setzen(devEintraege(optionen.jahr()));
        status('Beispieldaten — die API ist im Dev-Server nicht erreichbar.');
        return { geladen: true, ladefehler: false };
      }
      return { geladen: false, ladefehler: true };
    }
    return { geladen: false, ladefehler: false };
  }

  /** Reload after a write; on failure drop the list rather than show wrong balances. */
  async function neuLadenNachSchreiben(hinweis: string): Promise<boolean> {
    if ((await neuLaden()).geladen) return true;
    setzen(null);
    status(hinweis, true);
    return false;
  }

  async function laden() {
    setzen(null);
    const { ladefehler } = await neuLaden();
    return ladefehler ? 'Die Abrechnung konnte nicht geladen werden.' : null;
  }

  async function speichern(buchung: AbrechnungBuchung, id?: string): Promise<string | null> {
    const vorher = eintraege?.find((eintrag) => eintrag.id === id);
    const outcome = await request<AbrechnungEintrag>(
      id ? `/api/abrechnung/${encodeURIComponent(id)}` : '/api/abrechnung',
      {
        method: id ? 'PUT' : 'POST',
        headers: JSON_HEADER,
        body: JSON.stringify(buchung),
        fallback: 'Die Buchung konnte nicht gespeichert werden.',
      },
    );
    if (!outcome.ok) {
      if (dev && !buchung.kassenVerknuepfung && !vorher?.gegenbuchungId) {
        const lokal: AbrechnungEintrag = {
          id: id ?? crypto.randomUUID(),
          quelle: 'buchung',
          art: buchung.art,
          datum: buchung.datum,
          bezeichnung: buchung.bezeichnung,
          kategorie: buchung.kategorie ?? null,
          person: buchung.person ?? null,
          notiz: buchung.notiz ?? null,
          alpakaIds: buchung.alpakaIds ?? [],
          anzahl: buchung.anzahl ?? 1,
          einzelpreis: buchung.einzelpreis ?? 0,
          betrag: buchung.betrag ?? 0,
          bezahlt: buchung.bezahlt ?? true,
          gegenbuchungId: null,
          privatPerson: null,
        };
        setzen(
          sortiereBuchungen(
            id
              ? (eintraege ?? []).map((eintrag) => (eintrag.id === id ? lokal : eintrag))
              : [...(eintraege ?? []), lokal],
          ),
        );
        status('Nur lokal (Dev ohne API) gespeichert — die API antwortet nicht.', true);
        return null;
      }
      return fehlermeldung(outcome);
    }

    const gespeichert = outcome.data;
    if (gespeichert.gegenbuchungId || vorher?.gegenbuchungId) {
      if (
        !(await neuLadenNachSchreiben('Buchungen gespeichert. Bitte die Abrechnung erneut laden.'))
      )
        return null;
      optionen.onJahre();
    } else if (id && eintraege) {
      setzen(
        sortiereBuchungen(eintraege.map((eintrag) => (eintrag.id === id ? gespeichert : eintrag))),
      );
    } else {
      setzen(sortiereBuchungen([...(eintraege ?? []), gespeichert]));
      optionen.onJahre();
    }
    status(
      id
        ? 'Buchung wurde aktualisiert.'
        : `Buchung "${gespeichert.bezeichnung}" wurde gespeichert.`,
    );
    return null;
  }

  async function loeschen(id: string, mitGegenbuchung = false): Promise<string | null> {
    const vorher = eintraege?.find((eintrag) => eintrag.id === id);
    const outcome = await request<unknown>(
      `/api/abrechnung/${encodeURIComponent(id)}${mitGegenbuchung ? '?mitGegenbuchung=true' : ''}`,
      { method: 'DELETE', fallback: 'Die Buchung konnte nicht gelöscht werden.' },
    );
    if (!outcome.ok) {
      if (dev && !vorher?.gegenbuchungId) {
        setzen((eintraege ?? []).filter((eintrag) => eintrag.id !== id));
        status('Nur lokal (Dev ohne API) gelöscht — die API antwortet nicht.', true);
        return null;
      }
      return fehlermeldung(outcome);
    }
    if (vorher?.gegenbuchungId) {
      if (!(await neuLadenNachSchreiben('Buchungen gelöscht. Bitte die Abrechnung erneut laden.')))
        return null;
    } else setzen((eintraege ?? []).filter((eintrag) => eintrag.id !== id));
    status('Buchung wurde gelöscht.');
    return null;
  }

  async function sammelVerknuepfen(kassenId: string, buchungIds: string[]): Promise<string | null> {
    const outcome = await request<unknown>(
      `/api/abrechnung/${encodeURIComponent(kassenId)}/sammelverknuepfung`,
      {
        method: 'PUT',
        headers: JSON_HEADER,
        body: JSON.stringify({ buchungIds }),
        fallback: 'Die Verknüpfung konnte nicht gespeichert werden.',
      },
    );
    if (!outcome.ok) return fehlermeldung(outcome);
    if (
      !(await neuLadenNachSchreiben('Verknüpfung gespeichert. Bitte die Abrechnung erneut laden.'))
    )
      return null;
    status('Verknüpfung wurde gespeichert.');
    return null;
  }

  async function gutscheinVerknuepfen(
    id: string,
    verknuepfung: AbrechnungKassenVerknuepfung,
  ): Promise<string | null> {
    const outcome = await request<unknown>(
      `/api/gutscheine/${encodeURIComponent(id.slice(2))}/barentnahme`,
      {
        method: 'PUT',
        headers: JSON_HEADER,
        body: JSON.stringify(verknuepfung),
        fallback: 'Die Barentnahme konnte nicht zugeordnet werden.',
      },
    );
    if (!outcome.ok) return fehlermeldung(outcome);
    if (
      !(await neuLadenNachSchreiben('Verknüpfung gespeichert. Bitte die Abrechnung erneut laden.'))
    )
      return null;
    optionen.onJahre();
    status('Gutschein-Verknüpfung wurde aktualisiert.');
    return null;
  }

  async function gutscheinSpeichern(gutschein: GutscheinEntwurf) {
    const outcome = await request<Gutschein>('/api/gutscheine', {
      method: 'POST',
      headers: JSON_HEADER,
      body: JSON.stringify({
        kaufdatum: gutschein.datum,
        betrag: gutschein.betrag,
        eingeloestAm: null,
        verkauftAn: gutschein.verkauftAn,
      }),
      fallback: 'Der Gutschein konnte nicht gespeichert werden.',
    });
    if (!outcome.ok) return { fehler: fehlermeldung(outcome) };

    const nummer = outcome.data.gutscheinnummer;
    const id = `g:${nummer}`;
    optionen.onJahre();
    if (gutschein.kassenVerknuepfung) {
      const error = await gutscheinVerknuepfen(id, gutschein.kassenVerknuepfung);
      if (error) {
        const fehler = `Gutschein ${nummer} wurde gespeichert. Die Barentnahme konnte nicht zugeordnet werden: ${error}`;
        if (!(await neuLaden()).geladen) setzen(null);
        status(fehler, true);
        return { id, fehler };
      }
    } else if (!(await neuLaden()).geladen) {
      setzen(null);
      status(`Gutschein ${nummer} gespeichert. Bitte die Abrechnung erneut laden.`, true);
    }
    if (eintraege) status(`Gutschein ${nummer} wurde gespeichert.`);
    return { id };
  }

  return {
    get eintraege() {
      return eintraege;
    },
    laden,
    speichern,
    loeschen,
    gutscheinSpeichern,
    gutscheinVerknuepfen,
    sammelVerknuepfen,
    dispose: () => gate.dispose(),
  };
};
