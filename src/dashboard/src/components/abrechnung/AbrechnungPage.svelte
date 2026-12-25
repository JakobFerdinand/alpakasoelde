<script lang="ts">
  // Einnahmen/Ausgaben-Rechnung und Kassenbewegungen auf denselben Daten.
  // "Jahresabschluss" und "Monatsraster" sind Übersichten, "Kassenbuch" ist
  // die editierbare Eingabetabelle. Die Liste kommt aus /api/abrechnung und
  // enthält neben eigenen Buchungen (Ereignisse sind Ausgaben mit Alpaka-
  // Bezug darunter) die verknüpften verkauften Gutscheine als Einnahmen.
  import { onMount } from 'svelte';
  import { apiRequest, type ApiResult } from '../../utils/api';
  import type { AbrechnungEintrag } from '../../utils/abrechnung';
  import { erstelleAbrechnungSitzung } from '../../utils/abrechnungSitzung';
  import { sortProdukte, type Produkt, type ProduktBuchung } from '../../utils/produkte';
  import Jahresabschluss from './Jahresabschluss.svelte';
  import Kassenbuch from './Kassenbuch.svelte';
  import Kassenbewegungen from './Kassenbewegungen.svelte';
  import Monatsraster from './Monatsraster.svelte';
  import { devAlpakas, devPersonen, devProdukte } from '../../utils/devdaten';
  import { ANZAHL_KASSEN_PERSONEN, setzeKassenPersonen } from '../../utils/kassenPersonen';
  import PersonenEinrichtung from './PersonenEinrichtung.svelte';

  const tabs = [
    { key: 'jahresabschluss', label: 'Jahresabschluss' },
    { key: 'kassenbuch', label: 'Kassenbuch' },
    { key: 'kassenbewegungen', label: 'Kassenbewegungen' },
    { key: 'monatsraster', label: 'Monatsraster' },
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

  const sitzung = erstelleAbrechnungSitzung({
    request: apiRequest,
    dev: !import.meta.env.PROD,
    jahr: () => jahr,
    onChange: () => (alleEintraege = sitzung.eintraege),
    onStatus: statusAnzeigen,
    onJahre: () => jahreLaden(),
  });

  let kopf = $state<HTMLElement>();
  /** Höhe der oben klebenden Navigation; darunter bleiben die Tabs stehen. */
  let navigationHoehe = $state(0);

  /** Navbar (Desktop) oder Leiste (Handy): jeweils eine von beiden ist sichtbar. */
  function navigationMessen() {
    const leisten = [...document.querySelectorAll<HTMLElement>('.navbar, .leiste')];
    const messen = () =>
      (navigationHoehe = Math.max(0, ...leisten.map((leiste) => leiste.offsetHeight)));
    const beobachter = new ResizeObserver(messen);
    for (const leiste of leisten) beobachter.observe(leiste);
    return () => beobachter.disconnect();
  }

  const tabSetzen = (key: (typeof tabs)[number]['key']) => {
    // Kleben die Tabs schon, beginnt die neue Ansicht oben statt mittendrin.
    if (kopf) {
      const grenze = kopf.getBoundingClientRect().bottom + window.scrollY - navigationHoehe;
      if (window.scrollY > grenze) window.scrollTo({ top: grenze, behavior: 'instant' });
    }
    tab = key;
    const url = new URL(window.location.href);
    url.searchParams.set('tab', key);
    window.history.replaceState(null, '', url);
  };

  async function laden() {
    fehler = '';
    const [sitzungsFehler] = await Promise.all([sitzung.laden(), personenLaden()]);
    if (sitzungsFehler) fehler = sitzungsFehler;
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

  onMount(() => {
    const messenBeenden = navigationMessen();
    laden();
    jahreLaden();
    alpakasLaden();
    produkteLaden();
    return () => {
      messenBeenden();
      sitzung.dispose();
    };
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
</script>

<section class="section">
  <div class="container">
    <header class="kopf" bind:this={kopf}>
      <h2>Abrechnung {jahr}</h2>
      <select class="feld jahr-select" bind:value={jahr} aria-label="Jahr wählen">
        {#each jahre ?? [jahr] as option (option)}
          <option value={option}>{option}</option>
        {/each}
      </select>
    </header>

    <div class="tabs-leiste" style:top="{navigationHoehe}px">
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
          onSpeichern={sitzung.speichern}
          onLoeschen={sitzung.loeschen}
          onGutscheinSpeichern={sitzung.gutscheinSpeichern}
          onGutscheinVerknuepfung={sitzung.gutscheinVerknuepfen}
          onSammelVerknuepfung={sitzung.sammelVerknuepfen}
          onProduktAnlegen={produktSpeichern}
        />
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
    margin-bottom: 0.75rem;
  }

  .kopf h2 {
    margin: 0;
    text-align: left;
  }

  /* Die Tabs bleiben unter der Navigation stehen, Titel und Jahr scrollen weg. */
  .tabs-leiste {
    position: sticky;
    z-index: 15;
    padding: 0.5rem 0;
    margin-bottom: 0.75rem;
    background: var(--schurwolle);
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

    .tabs button {
      padding: 0.45rem 0.6rem;
      font-size: 0.9rem;
    }

    .tabs {
      display: flex;
      justify-content: space-between;
    }
  }

  /* Schmale Handys: alle vier Ansichten sichtbar statt seitwärts zu scrollen. */
  @media (max-width: 480px) {
    .tabs {
      display: grid;
      grid-template-columns: 1fr 1fr;
      width: 100%;
    }

    .tabs button:nth-child(n + 3) {
      border-top: 1px solid rgb(var(--tinte) / 0.2);
    }

    .tabs button:nth-child(3) {
      border-left: 0;
    }
  }
</style>
