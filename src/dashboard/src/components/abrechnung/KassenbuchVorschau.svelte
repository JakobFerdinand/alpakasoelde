<script lang="ts">
  import { ChevronDown, Link2 } from '@lucide/svelte';
  import type { AbrechnungEintrag } from '../../utils/abrechnung';
  import { formatCurrency, formatDate } from '../../utils/formatters';
  import { istEinnahme } from '../../utils/kassenbuch';
  import { kassenPerson } from '../../utils/buchungsregeln';

  let {
    eintrag,
    verbunden,
    nurKontext,
    jahr,
    offen,
    onToggle,
  }: {
    eintrag: AbrechnungEintrag;
    verbunden: boolean;
    nurKontext: boolean;
    jahr: number;
    offen: boolean;
    onToggle: () => void;
  } = $props();

  const personOderKategorie = $derived(
    eintrag.art === 'ausgabe' ? eintrag.kategorie : kassenPerson(eintrag.art, eintrag.person),
  );
</script>

<button
  type="button"
  class="vorschau"
  class:aufgeklappt={offen}
  aria-expanded={offen}
  aria-label={`${offen ? 'Details schließen' : 'Details anzeigen'}: ${eintrag.bezeichnung}, ${formatDate(eintrag.datum)}, ${istEinnahme(eintrag.art) ? 'plus' : 'minus'} ${formatCurrency(eintrag.betrag)}${personOderKategorie ? `, ${personOderKategorie}` : ''}${!eintrag.bezahlt ? ', unbezahlt' : ''}${verbunden ? ', verknüpft' : ''}${nurKontext ? `, nicht in Jahressumme ${jahr}` : ''}`}
  onclick={onToggle}
>
  <span class="titel">
    {eintrag.bezeichnung}
  </span>
  <span class="betrag" class:ein={istEinnahme(eintrag.art)}>
    {istEinnahme(eintrag.art) ? '+' : '−'}{formatCurrency(eintrag.betrag)}
  </span>
  <span class="meta">
    <time datetime={eintrag.datum}>{formatDate(eintrag.datum)}</time>
    {#if eintrag.art === 'einnahme' && !eintrag.bezahlt}<span class="offen">offen</span>{/if}
    {#if personOderKategorie}<span class="person">{personOderKategorie}</span>{/if}
    {#if verbunden}
      <span class="verbunden" aria-label="Verknüpfte Buchung"><Link2 /></span>
    {/if}
  </span>
  <span class="pfeil" class:gedreht={offen} aria-hidden="true"><ChevronDown /></span>
  {#if nurKontext}
    <span class="kontext">
      Nicht in Jahressumme {jahr} · Buchung aus {eintrag.datum.slice(0, 4)}
    </span>
  {/if}
</button>

<style>
  .vorschau {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto 1rem;
    grid-template-areas: 'titel betrag pfeil' 'meta meta pfeil';
    align-items: start;
    gap: 0.2rem 0.5rem;
    width: 100%;
    min-height: 3.75rem;
    padding: 0.55rem 0.5rem;
    border: 0;
    background: transparent;
    color: var(--taubenblau);
    font: inherit;
    text-align: left;
    cursor: pointer;
  }
  .vorschau:focus-visible {
    outline: 2px solid var(--taubenblau);
    outline-offset: -2px;
  }
  .titel {
    grid-area: titel;
    min-width: 0;
    font-size: 0.95rem;
    font-weight: 600;
    line-height: 1.3;
    overflow-wrap: anywhere;
    display: -webkit-box;
    line-clamp: 2;
    -webkit-line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }
  .betrag {
    grid-area: betrag;
    color: var(--backstein);
    font-size: 0.95rem;
    font-weight: 700;
    line-height: 1.3;
    text-align: right;
    white-space: nowrap;
    font-variant-numeric: tabular-nums;
  }
  .betrag.ein {
    color: var(--weidegruen);
  }
  .meta {
    grid-area: meta;
    display: flex;
    align-items: center;
    gap: 0.5rem;
    min-width: 0;
    font-size: 0.8rem;
    font-weight: 400;
    line-height: 1.4;
    color: rgb(var(--tinte) / 0.7);
  }
  time,
  .offen,
  .verbunden {
    flex-shrink: 0;
  }
  .person {
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .aufgeklappt .titel {
    display: block;
  }
  .aufgeklappt .person {
    white-space: normal;
    overflow: visible;
  }
  .verbunden,
  .pfeil {
    display: inline-flex;
  }
  .verbunden :global(svg),
  .pfeil :global(svg) {
    width: 1rem;
    height: 1rem;
  }
  .pfeil {
    grid-area: pfeil;
    align-self: center;
  }
  .gedreht {
    transform: rotate(180deg);
  }
  .offen {
    display: inline-block;
    padding: 0.05rem 0.3rem;
    border-radius: 0.25rem;
    color: var(--schurwolle);
    background: var(--backstein);
    font-size: 0.7rem;
    white-space: nowrap;
  }
  .kontext {
    grid-column: 1 / -1;
    font-size: 0.75rem;
    line-height: 1.3;
    color: rgb(var(--tinte) / 0.7);
  }
</style>
