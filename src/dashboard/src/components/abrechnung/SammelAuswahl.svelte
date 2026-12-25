<script lang="ts">
  import type { AbrechnungEintrag } from '../../utils/abrechnung';
  import { formatCurrency, formatDate } from '../../utils/formatters';
  import { sammelKandidaten } from '../../utils/verknuepfungen';

  let {
    kasse,
    betrag,
    eintraege,
    auswahl = $bindable([]),
  }: {
    kasse: AbrechnungEintrag;
    betrag: number;
    eintraege: AbrechnungEintrag[];
    auswahl?: string[];
  } = $props();

  let suche = $state('');
  const kandidaten = $derived(sammelKandidaten(eintraege, kasse));
  // Angehakte bleiben trotz Suche sichtbar, damit nichts unbemerkt mitgespeichert wird.
  const sichtbar = $derived(
    kandidaten.filter(
      (eintrag) =>
        auswahl.includes(eintrag.id) ||
        `${eintrag.person ?? ''} ${eintrag.bezeichnung} ${formatDate(eintrag.datum)}`
          .toLowerCase()
          .includes(suche.trim().toLowerCase()),
    ),
  );
  const cent = (wert: number): number => Math.round(wert * 100);
  const summe = $derived(
    kandidaten
      .filter((eintrag) => auswahl.includes(eintrag.id))
      .reduce((wert, eintrag) => wert + eintrag.betrag, 0),
  );
  const passt = $derived(cent(summe) === cent(betrag));
</script>

<div class="sammel">
  <input
    type="search"
    class="feld"
    bind:value={suche}
    placeholder="Suchen (Käufer, Bezeichnung, Datum)"
    aria-label="Buchungen suchen"
  />
  <ul>
    {#each sichtbar as eintrag (eintrag.id)}
      <li>
        <label>
          <input type="checkbox" value={eintrag.id} bind:group={auswahl} />
          <span class="text">
            {eintrag.bezeichnung}
            <span class="neben">
              {formatDate(eintrag.datum)}
              {(eintrag.art === 'einnahme' ? eintrag.person : eintrag.kategorie) ?? ''}
            </span>
          </span>
          <span class="betrag">{formatCurrency(eintrag.betrag)}</span>
        </label>
      </li>
    {:else}
      <li>Keine passenden freien Buchungen.</li>
    {/each}
  </ul>
  <p class="summe" class:passt={passt && auswahl.length > 0} role="status">
    Ausgewählt: {formatCurrency(summe)} von {formatCurrency(betrag)}
  </p>
</div>

<style>
  .sammel {
    display: grid;
    gap: 0.4rem;
    margin-top: 0.5rem;
  }
  input[type='search'] {
    width: 100%;
  }
  ul {
    max-height: 18rem;
    overflow-y: auto;
    margin: 0;
    padding: 0;
    list-style: none;
  }
  li {
    border-bottom: 1px solid rgb(var(--tinte) / 0.1);
  }
  label {
    display: flex;
    align-items: center;
    gap: 0.6rem;
    min-height: 2.75rem;
  }
  .text {
    flex: 1;
    min-width: 0;
    overflow-wrap: anywhere;
  }
  .neben {
    display: block;
    font-size: 0.8rem;
    color: rgb(var(--tinte) / 0.7);
  }
  .betrag {
    white-space: nowrap;
    font-variant-numeric: tabular-nums;
  }
  .summe {
    margin: 0;
    font-weight: 600;
    color: var(--backstein);
  }
  .summe.passt {
    color: var(--weidegruen);
  }
</style>
