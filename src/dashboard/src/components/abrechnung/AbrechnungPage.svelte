<script lang="ts">
  // Einnahmen/Ausgaben-Rechnung und Kassenbewegungen auf denselben Daten.
  // "Jahresabschluss" und "Monatsraster" sind Übersichten, "Kassenbuch" ist
  // die editierbare Eingabetabelle. Die Liste kommt aus /api/abrechnung und
  // enthält neben eigenen Buchungen (Ereignisse sind Ausgaben mit Alpaka-
  // Bezug darunter) die verknüpften verkauften Gutscheine als Einnahmen.
  import { onMount } from 'svelte';
  import { apiRequest, RequestGate, type ApiResult } from '../../utils/api';
  import type { Gutschein } from '../../utils/gutschein';
  import type { AbrechnungBuchung, AbrechnungEintrag } from '../../utils/abrechnung';
  import { sortProdukte, type Produkt, type ProduktBuchung } from '../../utils/produkte';
  import Jahresabschluss from './Jahresabschluss.svelte';
  import Kassenbuch from './Kassenbuch.svelte';
  import Kassenbewegungen from './Kassenbewegungen.svelte';
  import Monatsraster from './Monatsraster.svelte';
  import Produkte from './Produkte.svelte';
  import { devAlpakas, devEintraege, devPersonen, devProdukte } from '../../utils/devdaten';
  import { ANZAHL_KASSEN_PERSONEN, setzeKassenPersonen } from '../../utils/kassenPersonen';
  import PersonenEinrichtung from './PersonenEinrichtung.svelte';
  import { sortiereBuchungen as sortieren } from '../../utils/verknuepfungen';

  const gate = new RequestGate();

  const tabs = [
    { key: 'jahresabschluss', label: 'Jahresabschluss' },
    { key: 'kassenbuch', label: 'Kassenbuch' },
    { key: 'kassenbewegungen', label: 'Kassenbewegungen' },
    { key: 'monatsraster', label: 'Monatsraster' },
    { key: 'produkte', label: 'Produkte' },
  ] as const;

  const startTab = (): (typeof tabs)[number]['key'] => {
    const ausUrl = new URLSearchParams(window.location.search).get('tab');
    return tabs.some((tab) => tab.key === ausUrl)
      ? (ausUrl as (typeof tabs)[number]['key'])
      : 'jahresabschluss';
  };

  let jahr = $state(new Date().getFullYear());
  let jahre = $state<number[] | null>(null);
  let tab = $state(startTab());
  let alleEintraege = $state<AbrechnungEintrag[] | null>(null);
  const eintraege = $derived(
    alleEintraege?.filter((eintrag) => eintrag.datum.startsWith(`${jahr}-`)) ?? null,
  );
  /** Die Kassen-Personen aus der API; null bis sie geladen sind. */
  let personen = $state<string[] | null>(null);
  let produkte = $state<Produkt[] | null>(null);
  let alpakas = $state<{ id: string; name: string }[] | null>(null);
  let fehler = $state('');
  let status = $state('');
  let statusIstFehler = $state(false);

  const statusAnzeigen = (nachricht: string, istFehler = false) => {
    status = nachricht;
    statusIstFehler = istFehler;
  };

  const tabSetzen = (key: (typeof tabs)[number]['key']) => {
    tab = key;
    const url = new URL(window.location.href);
    url.searchParams.set('tab', key);
    window.history.replaceState(null, '', url);
  };

  async function laden() {
    alleEintraege = null;
    fehler = '';
    await Promise.all([eintraegeLaden(), personenLaden()]);
  }

  const personenSetzen = (namen: string[]) => {
    setzeKassenPersonen(namen);
    personen = namen;
  };

  /** Die Namen der beiden Personen stehen nur in der Tabelle `personen`. */
  async function personenLaden() {
    const outcome = await apiRequest<string[]>('/api/personen', {
      fallback: 'Die Personen konnten nicht geladen werden.',
    });
    if (outcome.ok && Array.isArray(outcome.data)) {
      personenSetzen(outcome.data);
    } else if (outcome.ok || outcome.kind !== 'aborted') {
      console.error(outcome.ok ? 'Ungültige Personendaten.' : outcome.message);
      if (!import.meta.env.PROD) personenSetzen(devPersonen);
      else fehler = 'Die Personen konnten nicht geladen werden.';
    }
  }

  /**
   * Lädt alle Jahre für die Rückzahlungsrechnung; die anderen Ansichten
   * filtern dieselben Daten auf das gewählte Jahr.
   */
  async function eintraegeLaden(): Promise<boolean> {
    const signal = gate.start();
    const outcome = await apiRequest<AbrechnungEintrag[]>('/api/abrechnung?jahr=alle', {
      signal,
      fallback: 'Die Abrechnung konnte nicht geladen werden.',
    });
    if (!gate.isCurrent(signal)) return false;
    if (outcome.ok && Array.isArray(outcome.data)) {
      alleEintraege = sortieren(outcome.data);
      return true;
    } else if (outcome.ok || outcome.kind !== 'aborted') {
      console.error(outcome.ok ? 'Ungültige Abrechnungsdaten.' : outcome.message);
      if (!import.meta.env.PROD) {
        // Dev ohne API: Beispieldaten, damit die Seite bedienbar bleibt;
        // in Production-Builds bleibt es bei der Fehlermeldung.
        alleEintraege = devEintraege(jahr);
        statusAnzeigen('Beispieldaten — die API ist im Dev-Server nicht erreichbar.');
        return true;
      }
      fehler = 'Die Abrechnung konnte nicht geladen werden.';
    }
    return false;
  }

  /**
   * Meldet eine fehlgeschlagene Speicher-/Lösch-Anfrage: Abbruch als fester
   * Hinweis, sonst die Meldung der API (zusätzlich im Status, falls gewünscht).
   */
  type Fehlgeschlagen = Extract<ApiResult<unknown>, { ok: false }>;

  function anfrageFehlgeschlagen(outcome: Fehlgeschlagen, imStatus = false): string {
    if (outcome.kind === 'aborted') return 'Die Anfrage wurde abgebrochen.';
    console.error(outcome.message);
    if (imStatus) statusAnzeigen(outcome.message, true);
    return outcome.message;
  }

  /**
   * Speichert eine neue oder geänderte eigene Buchung; meldet im Erfolgsfall
   * null und aktualisiert die Liste lokal, sonst die Fehlermeldung der API.
   */
  async function buchungSpeichern(buchung: AbrechnungBuchung, id?: string): Promise<string | null> {
    const vorher = alleEintraege?.find((eintrag) => eintrag.id === id);
    const outcome = await apiRequest<unknown>(
      id ? `/api/abrechnung/${encodeURIComponent(id)}` : '/api/abrechnung',
      {
        method: id ? 'PUT' : 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(buchung),
        fallback: 'Die Buchung konnte nicht gespeichert werden.',
      },
    );
    if (!outcome.ok) {
      if (!import.meta.env.PROD && !buchung.kassenVerknuepfung && !vorher?.gegenbuchungId) {
        // Dev ohne API: lokal behalten, damit der Erfassungsfluss testbar bleibt.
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
        alleEintraege = sortieren(
          id
            ? (alleEintraege ?? []).map((eintrag) => (eintrag.id === id ? lokal : eintrag))
            : [...(alleEintraege ?? []), lokal],
        );
        statusAnzeigen('Nur lokal (Dev ohne API) gespeichert — die API antwortet nicht.', true);
        return null;
      }
      return anfrageFehlgeschlagen(outcome);
    }

    const gespeichert = outcome.data as AbrechnungEintrag;
    if (gespeichert.gegenbuchungId || vorher?.gegenbuchungId) {
      if (!(await eintraegeLaden())) {
        alleEintraege = null;
        statusAnzeigen('Buchungen gespeichert. Bitte die Abrechnung erneut laden.', true);
        return null;
      }
      jahreLaden();
    } else if (id && alleEintraege) {
      alleEintraege = sortieren(
        alleEintraege.map((eintrag) => (eintrag.id === id ? gespeichert : eintrag)),
      );
    } else {
      alleEintraege = sortieren([...(alleEintraege ?? []), gespeichert]);
      jahreLaden();
    }
    statusAnzeigen(
      id
        ? 'Buchung wurde aktualisiert.'
        : `Buchung "${gespeichert.bezeichnung}" wurde gespeichert.`,
    );
    return null;
  }

  async function buchungLoeschen(id: string, mitGegenbuchung = false): Promise<string | null> {
    const vorher = alleEintraege?.find((eintrag) => eintrag.id === id);
    const outcome = await apiRequest(
      `/api/abrechnung/${encodeURIComponent(id)}${mitGegenbuchung ? '?mitGegenbuchung=true' : ''}`,
      {
        method: 'DELETE',
        fallback: 'Die Buchung konnte nicht gelöscht werden.',
      },
    );
    if (!outcome.ok) {
      if (!import.meta.env.PROD && !vorher?.gegenbuchungId) {
        // Dev ohne API: lokal löschen, damit der Erfassungsfluss testbar bleibt.
        alleEintraege = (alleEintraege ?? []).filter((eintrag) => eintrag.id !== id);
        statusAnzeigen('Nur lokal (Dev ohne API) gelöscht — die API antwortet nicht.', true);
        return null;
      }
      return anfrageFehlgeschlagen(outcome);
    }
    if (vorher?.gegenbuchungId) {
      if (!(await eintraegeLaden())) {
        alleEintraege = null;
        statusAnzeigen('Buchungen gelöscht. Bitte die Abrechnung erneut laden.', true);
        return null;
      }
    } else alleEintraege = (alleEintraege ?? []).filter((eintrag) => eintrag.id !== id);
    statusAnzeigen('Buchung wurde gelöscht.');
    return null;
  }

  onMount(() => {
    laden();
    jahreLaden();
    alpakasLaden();
    produkteLaden();
    return () => gate.dispose();
  });

  /**
   * Stammdaten für den Produkt-Tab und die Kassenbuch-Vorschläge; scheitert
   * das Laden, bleiben die Vorschläge leer und der Tab zeigt einen Fehler.
   */
  async function produkteLaden() {
    const outcome = await apiRequest<Produkt[]>('/api/produkte', {
      fallback: 'Die Produkte konnten nicht geladen werden.',
    });
    if (outcome.ok && Array.isArray(outcome.data)) {
      produkte = sortProdukte(outcome.data);
    } else if (!import.meta.env.PROD) {
      // Dev ohne API: Beispieldaten, damit Vorschläge im Kassenbuch funktionieren.
      produkte = devProdukte;
    }
  }

  /**
   * Legt ein Produkt an oder ändert es (Name, Preis, Sortiment-Aus-Datum);
   * meldet im Erfolgsfall null und aktualisiert die Liste lokal, sonst die
   * Fehlermeldung der API.
   */
  async function produktSpeichern(produkt: ProduktBuchung, id?: string): Promise<string | null> {
    const outcome = await apiRequest<Produkt>(
      id ? `/api/produkte/${encodeURIComponent(id)}` : '/api/produkte',
      {
        method: id ? 'PUT' : 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(produkt),
        fallback: 'Das Produkt konnte nicht gespeichert werden.',
      },
    );
    if (!outcome.ok) return anfrageFehlgeschlagen(outcome, true);

    const gespeichert = outcome.data as Produkt;
    produkte = sortProdukte(
      id
        ? (produkte ?? []).map((bestand) => (bestand.id === id ? gespeichert : bestand))
        : [...(produkte ?? []), gespeichert],
    );
    statusAnzeigen(
      id ? 'Produkt wurde aktualisiert.' : `Produkt "${gespeichert.name}" wurde angelegt.`,
    );
    return null;
  }

  /**
   * Die Jahre, die in den drei Quellen wirklich Daten haben; die Auswahl im
   * Kopf zeigt nur diese. Enthält die Liste das aktuell gewählte Jahr nicht
   * (z. B. beim ersten Aufruf ohne Daten), springt die Auswahl aufs neueste.
   */
  async function jahreLaden() {
    const outcome = await apiRequest<number[]>('/api/abrechnung/jahre', {
      fallback: 'Die Jahre konnten nicht geladen werden.',
    });
    if (outcome.ok && Array.isArray(outcome.data)) {
      const optionen = outcome.data.filter((option) => typeof option === 'number');
      if (optionen.length > 0) {
        jahre = optionen;
        if (!jahre.includes(jahr)) jahr = jahre[0];
      }
    }
  }

  /** Stammdaten für die Alpaka-Auswahl in der Ausgabe-Erfassung; scheitert sie, bleibt die Auswahl einfach leer. */
  async function alpakasLaden() {
    const outcome = await apiRequest<{ id: string; name: string }[]>('/api/alpakas', {
      fallback: 'Alpakas konnten nicht geladen werden.',
    });
    if (outcome.ok && Array.isArray(outcome.data)) {
      alpakas = outcome.data
        .filter((alpaka) => typeof alpaka.id === 'string' && typeof alpaka.name === 'string')
        .map((alpaka) => ({ id: alpaka.id, name: alpaka.name }))
        .sort((x, y) => x.name.localeCompare(y.name, 'de'));
    } else if (!import.meta.env.PROD) {
      // Dev ohne API: Beispieldaten für die Alpaka-Auswahl.
      alpakas = devAlpakas;
    }
  }

  /**
   * Erfasst einen neuen Gutschein direkt aus dem Kassenbuch über die
   * bestehende Gutscheine-API; die verknüpfte Zeile liefert danach der Server.
   */
  async function gutscheinSpeichern(gutschein: {
    datum: string;
    betrag: number;
    verkauftAn: string;
    kassenVerknuepfung?: AbrechnungBuchung['kassenVerknuepfung'];
  }): Promise<{ id?: string; fehler?: string }> {
    const outcome = await apiRequest<Gutschein>('/api/gutscheine', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        kaufdatum: gutschein.datum,
        betrag: gutschein.betrag,
        eingeloestAm: null,
        verkauftAn: gutschein.verkauftAn,
      }),
      fallback: 'Der Gutschein konnte nicht gespeichert werden.',
    });
    if (!outcome.ok) return { fehler: anfrageFehlgeschlagen(outcome) };

    const nummer = outcome.data.gutscheinnummer;
    const id = `g:${nummer}`;
    jahreLaden();
    if (gutschein.kassenVerknuepfung) {
      const error = await gutscheinVerknuepfungSpeichern(id, gutschein.kassenVerknuepfung);
      if (error) {
        const fehler = `Gutschein ${nummer} wurde gespeichert. Die Barentnahme konnte nicht zugeordnet werden: ${error}`;
        if (!(await eintraegeLaden())) alleEintraege = null;
        statusAnzeigen(fehler, true);
        return { id, fehler };
      }
    } else if (!(await eintraegeLaden())) {
      alleEintraege = null;
      statusAnzeigen(`Gutschein ${nummer} gespeichert. Bitte die Abrechnung erneut laden.`, true);
    }
    if (alleEintraege) statusAnzeigen(`Gutschein ${nummer} wurde gespeichert.`);
    return { id };
  }

  async function gutscheinVerknuepfungSpeichern(
    id: string,
    verknuepfung: NonNullable<AbrechnungBuchung['kassenVerknuepfung']>,
  ): Promise<string | null> {
    const outcome = await apiRequest<unknown>(
      `/api/gutscheine/${encodeURIComponent(id.slice(2))}/barentnahme`,
      {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(verknuepfung),
        fallback: 'Die Barentnahme konnte nicht zugeordnet werden.',
      },
    );
    if (!outcome.ok) return anfrageFehlgeschlagen(outcome);
    if (!(await eintraegeLaden())) {
      alleEintraege = null;
      statusAnzeigen('Verknüpfung gespeichert. Bitte die Abrechnung erneut laden.', true);
      return null;
    }
    jahreLaden();
    statusAnzeigen('Gutschein-Verknüpfung wurde aktualisiert.');
    return null;
  }
</script>

<section class="section">
  <div class="container">
    <header class="kopf">
      <h2>Abrechnung {jahr}</h2>
      <div class="steuerung">
        <select class="feld jahr-select" bind:value={jahr} aria-label="Jahr wählen">
          {#each jahre ?? [jahr] as option (option)}
            <option value={option}>{option}</option>
          {/each}
        </select>
        <nav class="tabs" aria-label="Ansicht wählen">
          {#each tabs as ansicht (ansicht.key)}
            <button
              type="button"
              class:aktiv={tab === ansicht.key}
              onclick={() => tabSetzen(ansicht.key)}
            >
              {ansicht.label}
            </button>
          {/each}
        </nav>
      </div>
    </header>

    {#if status}
      <p class="status-message" class:error={statusIstFehler}>{status}</p>
    {/if}

    {#if eintraege === null || personen === null}
      {#if fehler}
        <p class="error">{fehler}</p>
        <button type="button" class="ghost-button" onclick={laden}>Erneut versuchen</button>
      {:else}
        <p class="loading-text loading">Abrechnung wird geladen</p>
      {/if}
    {:else if personen.length !== ANZAHL_KASSEN_PERSONEN}
      <PersonenEinrichtung onGespeichert={personenSetzen} />
    {:else}
      {#if tab === 'jahresabschluss'}
        <Jahresabschluss {jahr} {eintraege} />
      {:else if tab === 'kassenbuch'}
        <Kassenbuch
          {jahr}
          {eintraege}
          alleEintraege={alleEintraege ?? []}
          onJahrWechsel={(auswahl) => (jahr = auswahl)}
          {alpakas}
          {produkte}
          onSpeichern={buchungSpeichern}
          onLoeschen={buchungLoeschen}
          onGutscheinSpeichern={gutscheinSpeichern}
          onGutscheinVerknuepfung={gutscheinVerknuepfungSpeichern}
          onProduktAnlegen={produktSpeichern}
        />
      {:else if tab === 'produkte'}
        <Produkte {produkte} onSpeichern={produktSpeichern} />
      {:else if tab === 'kassenbewegungen'}
        <Kassenbewegungen {jahr} eintraege={alleEintraege ?? []} />
      {:else}
        <Monatsraster {jahr} {eintraege} />
      {/if}
    {/if}
  </div>
</section>

<style>
  .kopf {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 1rem;
    flex-wrap: wrap;
    margin-bottom: 1.25rem;
  }

  .kopf h2 {
    margin: 0;
    text-align: left;
  }

  .steuerung {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    flex-wrap: wrap;
  }

  .tabs {
    display: inline-flex;
    max-width: 100%;
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.5rem;
    overflow-x: auto;
  }

  .tabs button {
    flex-shrink: 0;
    background: var(--schurwolle);
    border: none;
    padding: 0.5rem 1rem;
    font-family: inherit;
    font-size: 1rem;
    color: var(--taubenblau);
    cursor: pointer;
  }

  .tabs button + button {
    border-left: 1px solid rgb(var(--tinte) / 0.2);
  }

  .tabs .aktiv {
    background: var(--taubenblau);
    color: var(--schurwolle);
    font-weight: 700;
  }

  @media (max-width: 720px) {
    .kopf h2 {
      font-size: 1.5rem;
    }

    .steuerung {
      flex-direction: column;
      align-items: stretch;
      width: 100%;
    }

    .tabs button {
      padding: 0.45rem 0.6rem;
      font-size: 0.9rem;
    }

    .tabs {
      justify-content: space-between;
    }
  }
</style>
