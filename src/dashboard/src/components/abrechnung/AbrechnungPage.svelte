<script lang="ts">
  // Einnahmen/Ausgaben-Rechnung: drei Ansichten auf denselben Daten.
  // "Jahresabschluss" und "Monatsraster" sind Übersichten, "Kassenbuch" ist
  // die editierbare Eingabetabelle. Die Liste kommt aus /api/abrechnung und
  // enthält neben eigenen Buchungen die verknüpften Quellen: verkaufte
  // Gutscheine (Einnahmen) und Alpaka-Ereignisse mit Kosten (Ausgaben).
  import { onMount } from 'svelte';
  import { apiRequest, RequestGate } from '../../utils/api';
  import {
    normalizeAbrechnungEintrag,
    normalizeAbrechnungEintraege,
    type AbrechnungBuchung,
    type AbrechnungEintrag,
    type AbrechnungEintragRaw,
  } from '../../utils/abrechnung';
  import Jahresabschluss from './Jahresabschluss.svelte';
  import Kassenbuch from './Kassenbuch.svelte';
  import Monatsraster from './Monatsraster.svelte';

  const gate = new RequestGate();

  const tabs = [
    { key: 'jahresabschluss', label: 'Jahresabschluss' },
    { key: 'kassenbuch', label: 'Kassenbuch' },
    { key: 'monatsraster', label: 'Monatsraster' },
  ] as const;

  const startTab = (): (typeof tabs)[number]['key'] => {
    const ausUrl = new URLSearchParams(window.location.search).get('tab');
    return tabs.some((tab) => tab.key === ausUrl)
      ? (ausUrl as (typeof tabs)[number]['key'])
      : 'jahresabschluss';
  };

  let jahr = $state(new Date().getFullYear());
  let tab = $state(startTab());
  let eintraege = $state<AbrechnungEintrag[] | null>(null);
  let fehler = $state('');
  let status = $state('');
  let statusIstFehler = $state(false);

  const sortieren = (liste: AbrechnungEintrag[]): AbrechnungEintrag[] =>
    liste.toSorted(
      (x, y) =>
        x.datum.localeCompare(y.datum) ||
        x.art.localeCompare(y.art) ||
        x.bezeichnung.localeCompare(y.bezeichnung),
    );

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
    const signal = gate.start();
    eintraege = null;
    fehler = '';
    const outcome = await apiRequest<unknown[]>(`/api/abrechnung?jahr=${jahr}`, {
      signal,
      fallback: 'Die Abrechnung konnte nicht geladen werden.',
    });
    if (!gate.isCurrent(signal)) return;
    if (outcome.ok) {
      eintraege = sortieren(normalizeAbrechnungEintraege(outcome.data as AbrechnungEintragRaw[]));
    } else if (outcome.kind !== 'aborted') {
      console.error(outcome.message);
      fehler = 'Die Abrechnung konnte nicht geladen werden.';
    }
  }

  /**
   * Speichert eine neue oder geänderte eigene Buchung; meldet im Erfolgsfall
   * null und aktualisiert die Liste lokal, sonst die Fehlermeldung der API.
   */
  async function buchungSpeichern(buchung: AbrechnungBuchung, id?: string): Promise<string | null> {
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
      if (outcome.kind === 'aborted') return 'Die Anfrage wurde abgebrochen.';
      console.error(outcome.message);
      return outcome.message;
    }

    const gespeichert = normalizeAbrechnungEintrag(outcome.data as AbrechnungEintragRaw);
    if (id && eintraege) {
      eintraege = sortieren(
        eintraege.map((eintrag) => (eintrag.id === id ? gespeichert : eintrag)),
      );
    } else {
      eintraege = sortieren([...(eintraege ?? []), gespeichert]);
    }
    statusAnzeigen(
      id
        ? 'Buchung wurde aktualisiert.'
        : `Buchung "${gespeichert.bezeichnung}" wurde gespeichert.`,
    );
    return null;
  }

  async function buchungLoeschen(id: string): Promise<string | null> {
    const outcome = await apiRequest(`/api/abrechnung/${encodeURIComponent(id)}`, {
      method: 'DELETE',
      fallback: 'Die Buchung konnte nicht gelöscht werden.',
    });
    if (!outcome.ok) {
      if (outcome.kind === 'aborted') return 'Die Anfrage wurde abgebrochen.';
      console.error(outcome.message);
      return outcome.message;
    }
    eintraege = (eintraege ?? []).filter((eintrag) => eintrag.id !== id);
    statusAnzeigen('Buchung wurde gelöscht.');
    return null;
  }

  onMount(laden);
</script>

<section class="section">
  <div class="container">
    <header class="kopf">
      <h2>Abrechnung {jahr}</h2>
      <div class="steuerung">
        <select class="jahr-select" bind:value={jahr} onchange={laden} aria-label="Jahr wählen">
          {#each [jahr - 2, jahr - 1, jahr, jahr + 1] as option (option)}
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

    {#if eintraege === null}
      {#if fehler}
        <p class="error">{fehler}</p>
        <button type="button" class="ghost-button" onclick={laden}>Erneut versuchen</button>
      {:else}
        <p class="loading-text loading">Abrechnung wird geladen</p>
      {/if}
    {:else}
      {#if tab === 'jahresabschluss'}
        <Jahresabschluss {jahr} {eintraege} />
      {:else if tab === 'kassenbuch'}
        <Kassenbuch
          {jahr}
          {eintraege}
          onSpeichern={buchungSpeichern}
          onLoeschen={buchungLoeschen}
        />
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

  .jahr-select {
    padding: 0.5rem 0.75rem;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.5rem;
    font-family: inherit;
    font-size: 1rem;
    background: var(--schurwolle);
    color: var(--taubenblau);
  }

  .tabs {
    display: inline-flex;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.5rem;
    overflow: hidden;
  }

  .tabs button {
    background: var(--schurwolle);
    border: none;
    padding: 0.5rem 1rem;
    font-family: inherit;
    font-size: 1rem;
    color: var(--taubenblau);
    cursor: pointer;
  }

  .tabs button + button {
    border-left: 1px solid rgba(0, 32, 73, 0.2);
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

    .jahr-select,
    .tabs button {
      padding: 0.45rem 0.6rem;
      font-size: 0.9rem;
    }

    .tabs {
      justify-content: space-between;
    }
  }
</style>
