<script lang="ts">
  // Produkt-Übersicht der Warenwirtschaft: Produkte anlegen (Name, Preis),
  // Name/Preis inline ändern und das Sortiment-Aus-Datum pro Zeile setzen oder
  // leeren („wieder ins Sortiment“). Bearbeiten passiert wie im Kassenbuch
  // direkt in den Zellen: Enter speichert, Escape bricht ab.
  import { formatCurrency, formatDate } from '../../utils/formatters';
  import type { Produkt, ProduktBuchung } from '../../utils/produkte';
  import { Check, Pencil, Plus, RotateCcw, X } from '@lucide/svelte';

  let {
    produkte,
    onSpeichern,
  }: {
    produkte: Produkt[] | null;
    onSpeichern: (produkt: ProduktBuchung, id?: string) => Promise<string | null>;
  } = $props();

  type Entwurf = {
    name: string;
    preis: string;
  };

  let neuOffen = $state(false);
  let neuerEntwurf = $state<Entwurf>({ name: '', preis: '' });
  let bearbeiteId = $state<string | null>(null);
  let bearbeitungsEntwurf = $state<Entwurf>({ name: '', preis: '' });
  let formFehler = $state('');
  let senden = $state(false);
  let sortimentSpeichert = $state<string | null>(null);

  const toZahl = (wert: string): number => {
    const zahl = Number(String(wert).replace(',', '.'));
    return Number.isFinite(zahl) ? zahl : 0;
  };

  const startNeu = () => {
    bearbeiteId = null;
    neuerEntwurf = { name: '', preis: '' };
    formFehler = '';
    neuOffen = true;
  };

  const startBearbeiten = (produkt: Produkt) => {
    neuOffen = false;
    bearbeitungsEntwurf = { name: produkt.name, preis: String(produkt.preis) };
    formFehler = '';
    bearbeiteId = produkt.id;
  };

  const abbrechen = () => {
    neuOffen = false;
    bearbeiteId = null;
    formFehler = '';
  };

  const validiere = (entwurf: Entwurf): string | null => {
    if (!entwurf.name.trim()) return 'Bitte einen Namen angeben.';
    if (toZahl(entwurf.preis) <= 0) return 'Der Preis muss größer als 0 sein.';
    return null;
  };

  async function entwurfSpeichern(entwurf: Entwurf, id?: string) {
    const fehler = validiere(entwurf);
    if (fehler) {
      formFehler = fehler;
      return;
    }

    senden = true;
    // Beim Update bleibt das Sortiment-Aus-Datum der Zeile erhalten; es wird
    // über das eigene Datumsfeld pro Zeile gesetzt und geleert.
    const zeile = id ? (produkte ?? []).find((produkt) => produkt.id === id) : undefined;
    const error = await onSpeichern(
      {
        name: entwurf.name.trim(),
        preis: toZahl(entwurf.preis),
        sortimentAus: zeile?.sortimentAus ?? null,
      },
      id,
    );
    senden = false;
    if (error) {
      formFehler = error;
      return;
    }
    abbrechen();
  }

  /** Enter speichert die Zeile, Escape bricht ab. */
  const onZeileKeydown = (event: KeyboardEvent, entwurf: Entwurf, id?: string) => {
    if (event.key === 'Enter' && !senden) {
      event.preventDefault();
      entwurfSpeichern(entwurf, id);
    } else if (event.key === 'Escape') {
      event.preventDefault();
      abbrechen();
    }
  };

  /** Setzt das Sortiment-Aus-Datum der Zeile; ohne Datum bedeutet „wieder ins Sortiment“. */
  async function sortimentSetzen(produkt: Produkt, datum: string | null) {
    sortimentSpeichert = produkt.id;
    const error = await onSpeichern(
      { name: produkt.name, preis: produkt.preis, sortimentAus: datum },
      produkt.id,
    );
    sortimentSpeichert = null;
    if (error) formFehler = error;
  }
</script>

<div class="table-wrapper">
  <table class="data-table produkte-tabelle">
    <thead>
      <tr>
        <th>Name</th>
        <th class="zahl">Preis</th>
        <th>Status</th>
        <th class="sortiment-th">Aus Sortiment ab</th>
        <th class="aktionen-th">
          <span class="visually-hidden">Aktionen</span>
        </th>
      </tr>
    </thead>
    <tbody>
      <tr class="neu-zeile">
        <td colspan="5">
          <button type="button" class="chip" onclick={startNeu}>
            <Plus /> Produkt anlegen
          </button>
        </td>
      </tr>

      {#if neuOffen}
        <tr class="edit-zeile">
          <td class="cell-name">
            <input
              type="text"
              bind:value={neuerEntwurf.name}
              placeholder="Name"
              aria-label="Produktname"
              onkeydown={(event) => onZeileKeydown(event, neuerEntwurf)}
            />
          </td>
          <td class="zahl cell-preis">
            <input
              type="text"
              inputmode="decimal"
              class="eingabe-preis"
              bind:value={neuerEntwurf.preis}
              placeholder="0,00"
              aria-label="Preis in Euro"
              onkeydown={(event) => onZeileKeydown(event, neuerEntwurf)}
            />
          </td>
          <td></td>
          <td></td>
          <td class="aktionen">
            <button
              type="button"
              class="icon-button"
              aria-label="Produkt speichern"
              disabled={senden}
              onclick={() => entwurfSpeichern(neuerEntwurf)}
            >
              <Check />
            </button>
            <button type="button" class="icon-button" aria-label="Abbrechen" onclick={abbrechen}>
              <X />
            </button>
          </td>
        </tr>
        {#if formFehler}
          <tr class="fehler-zeile">
            <td colspan="5">{formFehler}</td>
          </tr>
        {/if}
      {/if}

      {#each produkte ?? [] as produkt (produkt.id)}
        {#if bearbeiteId === produkt.id}
          <tr class="edit-zeile">
            <td class="cell-name">
              <input
                type="text"
                bind:value={bearbeitungsEntwurf.name}
                aria-label="Produktname"
                onkeydown={(event) => onZeileKeydown(event, bearbeitungsEntwurf, produkt.id)}
              />
            </td>
            <td class="zahl cell-preis">
              <input
                type="text"
                inputmode="decimal"
                class="eingabe-preis"
                bind:value={bearbeitungsEntwurf.preis}
                aria-label="Preis in Euro"
                onkeydown={(event) => onZeileKeydown(event, bearbeitungsEntwurf, produkt.id)}
              />
            </td>
            <td></td>
            <td></td>
            <td class="aktionen">
              <button
                type="button"
                class="icon-button"
                aria-label="Änderungen speichern"
                disabled={senden}
                onclick={() => entwurfSpeichern(bearbeitungsEntwurf, produkt.id)}
              >
                <Check />
              </button>
              <button type="button" class="icon-button" aria-label="Abbrechen" onclick={abbrechen}>
                <X />
              </button>
            </td>
          </tr>
          {#if formFehler}
            <tr class="fehler-zeile">
              <td colspan="5">{formFehler}</td>
            </tr>
          {/if}
        {:else}
          <tr class:aus-sortiment={produkt.sortimentAus !== null}>
            <td class="name-zelle">{produkt.name}</td>
            <td class="zahl preis-zelle">{formatCurrency(produkt.preis)}</td>
            <td class="status-zelle">
              {#if produkt.sortimentAus === null}
                <span class="im-sortiment">im Sortiment</span>
              {:else}
                <span class="badge">aus Sortiment ab {formatDate(produkt.sortimentAus)}</span>
              {/if}
            </td>
            <td class="sortiment-zelle">
              <input
                type="date"
                value={produkt.sortimentAus ?? ''}
                aria-label="Aus Sortiment ab Datum"
                disabled={sortimentSpeichert === produkt.id}
                onchange={(event) => sortimentSetzen(produkt, event.currentTarget.value || null)}
              />
              {#if produkt.sortimentAus !== null}
                <button
                  type="button"
                  class="icon-button"
                  aria-label="Wieder ins Sortiment nehmen"
                  disabled={sortimentSpeichert === produkt.id}
                  onclick={() => sortimentSetzen(produkt, null)}
                >
                  <RotateCcw />
                </button>
              {/if}
            </td>
            <td class="aktionen">
              <button
                type="button"
                class="icon-button"
                aria-label="Produkt bearbeiten"
                onclick={() => startBearbeiten(produkt)}
              >
                <Pencil />
              </button>
            </td>
          </tr>
        {/if}
      {:else}
        {#if neuOffen !== true && produkte !== null}
          <tr>
            <td colspan="5">Keine Produkte. Leg das erste oben an.</td>
          </tr>
        {/if}
      {/each}
    </tbody>
  </table>
</div>

{#if produkte === null}
  <p class="loading-text loading">Produkte werden geladen</p>
{/if}

<style>
  .chip {
    display: inline-flex;
    align-items: center;
    gap: 0.3rem;
    background: var(--schurwolle);
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 999px;
    padding: 0.35rem 0.8rem;
    font-family: inherit;
    font-size: 0.9rem;
    color: var(--taubenblau);
    cursor: pointer;
  }

  .chip:hover {
    background: rgba(0, 32, 73, 0.05);
  }

  .chip :global(svg) {
    width: 1rem;
    height: 1rem;
  }

  .zahl {
    text-align: right;
    white-space: nowrap;
  }

  /* Fixes Layout, damit die Editor-Eingaben nicht über die Spalten hinauslaufen. */
  .produkte-tabelle {
    table-layout: fixed;
  }

  .produkte-tabelle th:nth-child(1) {
    width: 30%;
  }

  .produkte-tabelle th:nth-child(2) {
    width: 15%;
  }

  .produkte-tabelle th:nth-child(3) {
    width: 22%;
  }

  .produkte-tabelle th:nth-child(4) {
    width: 23%;
  }

  .produkte-tabelle th:nth-child(5) {
    width: 10%;
  }

  .neu-zeile td {
    background: rgba(141, 165, 211, 0.12);
  }

  .name-zelle {
    font-weight: 600;
    overflow-wrap: break-word;
  }

  tr.aus-sortiment td {
    color: rgba(0, 32, 73, 0.55);
  }

  .badge {
    display: inline-block;
    padding: 0.1rem 0.45rem;
    border-radius: 999px;
    background: var(--backstein);
    color: var(--schurwolle);
    font-size: 0.75rem;
    font-weight: 700;
    overflow-wrap: anywhere;
  }

  .im-sortiment {
    color: var(--weidegruen);
    font-weight: 600;
  }

  .sortiment-zelle {
    white-space: nowrap;
  }

  .sortiment-zelle input[type='date'] {
    width: 9.5rem;
    min-width: 0;
    max-width: 100%;
    padding: 0.35rem 0.45rem;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.4rem;
    font-family: inherit;
    font-size: 0.9rem;
    background: #fff;
    color: var(--taubenblau);
  }

  .aktionen {
    white-space: nowrap;
    text-align: right;
  }

  .aktionen-th {
    width: 4rem;
  }

  .icon-button :global(svg) {
    width: 1.1rem;
    height: 1.1rem;
  }

  /* In-place-Editor: die Zellen sind die Eingabefelder. */
  .edit-zeile td {
    background: var(--schurwolle);
    padding: 0.35rem 0.3rem;
    vertical-align: top;
  }

  .edit-zeile input {
    width: 100%;
    min-width: 0;
    max-width: 100%;
    padding: 0.35rem 0.45rem;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.4rem;
    font-family: inherit;
    font-size: 0.95rem;
    background: #fff;
    color: var(--taubenblau);
  }

  .edit-zeile input:focus {
    outline: 2px solid var(--taubenblau);
    outline-offset: 1px;
  }

  .eingabe-preis {
    width: 6rem !important;
    text-align: right;
  }

  .fehler-zeile td {
    background: rgba(176, 0, 32, 0.08);
    color: #b00020;
    font-weight: 600;
    font-size: 0.9rem;
  }

  .visually-hidden {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
  }

  /* Tablet-Portrait: das Sortiment-Datum wird breit, die übrigen Zellen
     bleiben im Tabellen-Layout (Name/Preis haben dort genug Platz). */
  @media (min-width: 721px) and (max-width: 1000px) {
    .produkte-tabelle td.sortiment-zelle input[type='date'] {
      width: 100%;
    }
  }

  /* Mobile: jede Zeile als gestapelte Karte, volle Breite, kein Seitwärtsscroll. */
  @media (max-width: 720px) {
    .produkte-tabelle thead {
      display: none;
    }

    .produkte-tabelle,
    .produkte-tabelle tbody {
      display: block;
      width: 100%;
    }

    .produkte-tabelle tr {
      display: block;
      border-bottom: 1px solid rgba(0, 32, 73, 0.1);
    }

    .produkte-tabelle td {
      display: block;
      width: 100%;
      padding: 0.2rem 0.5rem;
      border-bottom: none;
    }

    .produkte-tabelle tbody tr:not(.neu-zeile):not(.edit-zeile):not(.fehler-zeile) {
      display: grid;
      grid-template-columns: 1fr auto;
      grid-template-areas:
        'name aktionen'
        'preis preis'
        'status status'
        'sortiment sortiment';
      padding: 0.4rem 0;
    }

    .name-zelle {
      grid-area: name;
    }

    td.preis-zelle {
      grid-area: preis;
      text-align: left;
    }

    .status-zelle {
      grid-area: status;
    }

    .sortiment-zelle {
      grid-area: sortiment;
    }

    .sortiment-zelle input[type='date'] {
      width: 100%;
    }

    .aktionen {
      grid-area: aktionen;
    }

    td:empty {
      display: none;
    }
  }
</style>
