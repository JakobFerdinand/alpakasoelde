<script lang="ts">
  // Übersicht "Jahresabschluss": Kacheln für Einnahmen, Ausgaben und Saldo,
  // Gruppierung nach Produkt und Kategorie; die verknüpften Quellen
  // (Gutscheine, Alpaka-Ereignisse) sind in den Summen enthalten.
  import { formatCurrency } from '../../utils/formatters';
  import {
    nachKategorie,
    nachProdukt,
    offeneSumme,
    type AbrechnungEintrag,
    type Summierung,
  } from '../../utils/abrechnung';

  let {
    jahr,
    eintraege,
  }: {
    jahr: number;
    eintraege: AbrechnungEintrag[];
  } = $props();

  const produkte = $derived(nachProdukt(eintraege));
  const kategorien = $derived(nachKategorie(eintraege));
  // Die Summen enthalten genau die dargestellten Positionen, keine Kassenbewegungen.
  const einnahmen = $derived(produkte.reduce((summe, produkt) => summe + produkt.betrag, 0));
  const ausgaben = $derived(kategorien.reduce((summe, kategorie) => summe + kategorie.betrag, 0));
  const saldo = $derived(einnahmen - ausgaben);
  const offenePosten = $derived(offeneSumme(eintraege));

  const breite = (liste: Summierung[], eintrag: Summierung): string => {
    const maximal = liste[0]?.betrag ?? 1;
    return `${Math.max((eintrag.betrag / maximal) * 100, 2)}%`;
  };
</script>

<div class="abschluss">
  <div class="saldo-leiste">
    <div class="saldo-kachel einnahmen-kachel">
      <span class="kachel-label">Einnahmen</span>
      <span class="kachel-wert">{formatCurrency(einnahmen)}</span>
    </div>
    <div class="saldo-kachel ausgaben-kachel">
      <span class="kachel-label">Ausgaben</span>
      <span class="kachel-wert">− {formatCurrency(ausgaben)}</span>
    </div>
    <div class="saldo-kachel saldo-kachel-wert">
      <span class="kachel-label">Jahressaldo ohne Einlagen und Entnahmen</span>
      <span class="kachel-wert">{formatCurrency(saldo)}</span>
    </div>
  </div>

  <div class="spalten">
    <div class="card block">
      <h3>Einnahmen nach Produkt</h3>
      <ul class="balken-liste">
        {#each produkte as eintrag (eintrag.schluessel)}
          <li>
            <span class="zeile-oben">
              <span>{eintrag.schluessel}</span>
              <span class="betrag ein">{formatCurrency(eintrag.betrag)}</span>
            </span>
            <span class="balken ein-balken" style:width={breite(produkte, eintrag)}></span>
          </li>
        {:else}
          <li>Keine Einnahmen in {jahr}.</li>
        {/each}
      </ul>
      <p class="block-summe">
        <span>Summe Einnahmen</span><strong class="betrag ein">{formatCurrency(einnahmen)}</strong>
      </p>
    </div>

    <div class="card block">
      <h3>Ausgaben nach Kategorie</h3>
      <ul class="balken-liste">
        {#each kategorien as eintrag (eintrag.schluessel)}
          <li>
            <span class="zeile-oben">
              <span>{eintrag.schluessel}</span>
              <span class="betrag aus">{formatCurrency(eintrag.betrag)}</span>
            </span>
            <span class="balken aus-balken" style:width={breite(kategorien, eintrag)}></span>
          </li>
        {:else}
          <li>Keine Ausgaben in {jahr}.</li>
        {/each}
      </ul>
      <p class="block-summe">
        <span>Summe Ausgaben</span><strong class="betrag aus">{formatCurrency(ausgaben)}</strong>
      </p>
    </div>
  </div>

  <p class="offen">
    Bareinlagen und Barentnahmen sind im Tab „Kassenbewegungen“ separat ausgewiesen.
  </p>
  <p class="offen">
    Offene Posten (nicht bezahlt): <strong>{formatCurrency(offenePosten)}</strong>
  </p>
</div>

<style>
  .saldo-leiste {
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 1rem;
    margin-bottom: 1.25rem;
  }

  .saldo-kachel {
    border-radius: 0.75rem;
    padding: 1rem 1.25rem;
    color: var(--schurwolle);
  }

  .einnahmen-kachel {
    background: var(--weidegruen);
  }

  .ausgaben-kachel {
    background: var(--backstein);
  }

  .saldo-kachel-wert {
    background: var(--taubenblau);
  }

  .kachel-label {
    display: block;
    font-size: 0.9rem;
    opacity: 0.85;
  }

  .kachel-wert {
    display: block;
    font-size: 1.6rem;
    font-weight: 700;
  }

  .spalten {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 1rem;
  }

  .block h3 {
    margin: 0 0 0.75rem;
  }

  .balken-liste {
    list-style: none;
    margin: 0;
    padding: 0;
    display: flex;
    flex-direction: column;
    gap: 0.55rem;
  }

  .zeile-oben,
  .block-summe {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    gap: 0.5rem;
  }

  .zeile-oben {
    font-size: 0.95rem;
  }

  .betrag {
    font-weight: 700;
    white-space: nowrap;
    text-align: right;
    font-variant-numeric: tabular-nums;
  }

  .betrag.ein {
    color: var(--weidegruen);
  }

  .betrag.aus {
    color: var(--backstein);
  }

  .balken {
    display: block;
    height: 0.45rem;
    border-radius: 999px;
    margin-top: 0.2rem;
  }

  .ein-balken {
    background: var(--weidegruen);
  }

  .aus-balken {
    background: var(--backstein);
  }

  .block-summe {
    margin: 0.9rem 0 0;
    border-top: 1px solid rgb(var(--tinte) / 0.15);
    padding-top: 0.6rem;
    font-size: 0.95rem;
  }

  .offen {
    margin: 1rem 0 0;
    color: rgb(var(--tinte) / 0.7);
  }

  @media (max-width: 720px) {
    .saldo-leiste {
      grid-template-columns: 1fr;
    }

    .spalten {
      grid-template-columns: 1fr;
    }
  }
</style>
