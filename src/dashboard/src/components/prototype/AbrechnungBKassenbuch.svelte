<script lang="ts">
  // PROTOTYPE (wegwerfbar) - Variante B: "Kassenbuch".
  // Klare Ein/Ausgaben-Rechnung als chronologisches Journal mit getrennten
  // Ein-/Aus-Spalten und Summenzeile; Filter nach Buchungsart.
  import { formatCurrency, formatDate } from '../../utils/formatters';
  import {
    abrechnungsJahre,
    ausgabenFuer,
    ausgabenSumme,
    einnahmenSumme,
    verkaeufeFuer,
    type Ausgabe,
    type Verkauf,
  } from './abrechnung-mock';

  type Buchung = {
    datum: string;
    text: string;
    gruppe: string;
    ein: number;
    aus: number;
    bezahlt: boolean;
  };

  let jahr = $state(2025);
  let filter = $state<'alle' | 'einnahmen' | 'ausgaben' | 'offen'>('alle');

  const buchungen = $derived.by<Buchung[]>(() => {
    const einnahmen: Buchung[] = verkaeufeFuer(jahr).map((verkauf: Verkauf) => ({
      datum: verkauf.datum,
      text: `${verkauf.produkt}${verkauf.anzahl > 1 ? ` ×${verkauf.anzahl}` : ''} · ${verkauf.kaeufer}`,
      gruppe: verkauf.zahlart,
      ein: verkauf.anzahl * verkauf.einzelpreis,
      aus: 0,
      bezahlt: verkauf.bezahlt,
    }));
    const ausgaben: Buchung[] = ausgabenFuer(jahr).map((ausgabe: Ausgabe) => ({
      datum: ausgabe.datum,
      text: ausgabe.beschreibung,
      gruppe: ausgabe.kategorie,
      ein: 0,
      aus: ausgabe.betrag,
      bezahlt: true,
    }));
    return [...einnahmen, ...ausgaben].sort((x, y) => x.datum.localeCompare(y.datum));
  });

  const gefiltert = $derived(
    buchungen.filter((buchung) => {
      if (filter === 'einnahmen') return buchung.ein > 0;
      if (filter === 'ausgaben') return buchung.aus > 0;
      if (filter === 'offen') return !buchung.bezahlt;
      return true;
    }),
  );

  const einnahmen = $derived(einnahmenSumme(verkaeufeFuer(jahr)));
  const ausgaben = $derived(ausgabenSumme(ausgabenFuer(jahr)));
  const saldo = $derived(einnahmen - ausgaben);

  const filterChips = [
    { key: 'alle', label: 'Alle' },
    { key: 'einnahmen', label: 'Einnahmen' },
    { key: 'ausgaben', label: 'Ausgaben' },
    { key: 'offen', label: 'Offen' },
  ] as const;
</script>

<section class="kassenbuch section">
  <div class="container">
    <header class="kopf">
      <h2>Kassenbuch {jahr}</h2>
      <div class="steuerung">
        <select bind:value={jahr} aria-label="Jahr wählen">
          {#each abrechnungsJahre as option (option)}
            <option value={option}>{option}</option>
          {/each}
        </select>
        <div class="chips" role="group" aria-label="Buchungsart filtern">
          {#each filterChips as chip (chip.key)}
            <button
              type="button"
              class:chip-aktiv={filter === chip.key}
              onclick={() => (filter = chip.key)}
            >
              {chip.label}
            </button>
          {/each}
        </div>
      </div>
    </header>

    <div class="table-wrapper">
      <table class="data-table buchungen">
        <thead>
          <tr>
            <th>Datum</th>
            <th>Buchungstext</th>
            <th>Gruppe</th>
            <th class="zahl">Einnahmen</th>
            <th class="zahl">Ausgaben</th>
          </tr>
        </thead>
        <tbody>
          {#each gefiltert as buchung (buchung.datum + buchung.text)}
            <tr class:offen={!buchung.bezahlt}>
              <td>{formatDate(buchung.datum)}</td>
              <td>{buchung.text}</td>
              <td>
                {buchung.gruppe}
                {#if !buchung.bezahlt}
                  <span class="offen-badge">offen</span>
                {/if}
              </td>
              <td class="zahl ein">
                {buchung.ein > 0 ? formatCurrency(buchung.ein) : ''}
              </td>
              <td class="zahl aus">
                {buchung.aus > 0 ? formatCurrency(buchung.aus) : ''}
              </td>
            </tr>
          {:else}
            <tr>
              <td colspan="5">Keine Buchungen für diesen Filter.</td>
            </tr>
          {/each}
        </tbody>
        <tfoot>
          <tr>
            <td colspan="3">Summe {jahr}</td>
            <td class="zahl ein">{formatCurrency(einnahmen)}</td>
            <td class="zahl aus">{formatCurrency(ausgaben)}</td>
          </tr>
          <tr>
            <td colspan="3">Saldo (Einnahmen − Ausgaben)</td>
            <td class="zahl saldo" colspan="2">{formatCurrency(saldo)}</td>
          </tr>
        </tfoot>
      </table>
    </div>
  </div>
</section>

<style>
  .kopf {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 1rem;
    flex-wrap: wrap;
    margin-bottom: 1rem;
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

  .steuerung select {
    padding: 0.5rem 0.75rem;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.5rem;
    font-family: inherit;
    font-size: 1rem;
    background: var(--schurwolle);
    color: var(--taubenblau);
  }

  .chips {
    display: inline-flex;
    gap: 0.4rem;
  }

  .chips button {
    background: var(--schurwolle);
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 999px;
    padding: 0.4rem 0.85rem;
    font-family: inherit;
    font-size: 0.9rem;
    color: var(--taubenblau);
    cursor: pointer;
  }

  .chips .chip-aktiv {
    background: var(--taubenblau);
    border-color: var(--taubenblau);
    color: var(--schurwolle);
    font-weight: 700;
  }

  .zahl {
    text-align: right;
    white-space: nowrap;
  }

  .ein {
    color: var(--weidegruen);
    font-weight: 700;
  }

  .aus {
    color: var(--backstein);
    font-weight: 700;
  }

  tr.offen td {
    background: rgba(215, 133, 75, 0.12);
  }

  .offen-badge {
    display: inline-block;
    margin-left: 0.4rem;
    padding: 0.1rem 0.45rem;
    border-radius: 999px;
    background: var(--backstein);
    color: var(--schurwolle);
    font-size: 0.75rem;
    font-weight: 700;
  }

  tfoot td {
    border-top: 2px solid var(--taubenblau);
    font-weight: 700;
  }

  .saldo {
    color: var(--taubenblau);
  }
</style>
