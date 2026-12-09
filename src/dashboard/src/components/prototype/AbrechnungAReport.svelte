<script lang="ts">
  // PROTOTYPE (wegwerfbar) - Variante A: "Jahresabschluss".
  // Klare Ein/Ausgaben-Rechnung als Jahresübersicht: Einnahmen-Block,
  // Ausgaben-Block, Saldo; Gruppierung nach Produkt bzw. Kategorie.
  import { formatCurrency } from '../../utils/formatters';
  import {
    abrechnungsJahre,
    ausgabenFuer,
    ausgabenSumme,
    einnahmenSumme,
    nachKategorie,
    nachProdukt,
    verkaeufeFuer,
    type Summierung,
  } from './abrechnung-mock';

  let jahr = $state(2025);

  const verkaeufe = $derived(verkaeufeFuer(jahr));
  const ausgaben = $derived(ausgabenFuer(jahr));
  const einnahmen = $derived(einnahmenSumme(verkaeufe));
  const ausgabenGesamt = $derived(ausgabenSumme(ausgaben));
  const saldo = $derived(einnahmen - ausgabenGesamt);
  const produkte = $derived(nachProdukt(verkaeufe));
  const kategorien = $derived(nachKategorie(ausgaben));
  const offenePosten = $derived(
    verkaeufe
      .filter((verkauf) => !verkauf.bezahlt)
      .reduce((summe, verkauf) => summe + verkauf.anzahl * verkauf.einzelpreis, 0),
  );

  const breite = (liste: Summierung[], eintrag: Summierung): string => {
    const maximal = liste[0]?.betrag ?? 1;
    return `${Math.max((eintrag.betrag / maximal) * 100, 2)}%`;
  };
</script>

<section class="abschluss section">
  <div class="container">
    <header class="kopf">
      <h2>Einnahmen / Ausgaben {jahr}</h2>
      <div class="jahre" role="group" aria-label="Jahr wählen">
        {#each abrechnungsJahre as option (option)}
          <button type="button" class:jahr-aktiv={option === jahr} onclick={() => (jahr = option)}>
            {option}
          </button>
        {/each}
      </div>
    </header>

    <div class="saldo-leiste">
      <div class="saldo-kachel einnahmen-kachel">
        <span class="kachel-label">Einnahmen</span>
        <span class="kachel-wert">{formatCurrency(einnahmen)}</span>
      </div>
      <div class="saldo-kachel ausgaben-kachel">
        <span class="kachel-label">Ausgaben</span>
        <span class="kachel-wert">− {formatCurrency(ausgabenGesamt)}</span>
      </div>
      <div class="saldo-kachel saldo-kachel-wert">
        <span class="kachel-label">Saldo</span>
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
          {/each}
        </ul>
        <p class="block-summe">Summe Einnahmen: <strong>{formatCurrency(einnahmen)}</strong></p>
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
          {/each}
        </ul>
        <p class="block-summe">
          Summe Ausgaben: <strong>{formatCurrency(ausgabenGesamt)}</strong>
        </p>
      </div>
    </div>

    <p class="offen">
      Offene Posten (nicht bezahlt): <strong>{formatCurrency(offenePosten)}</strong>
    </p>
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

  .jahre {
    display: inline-flex;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.5rem;
    overflow: hidden;
  }

  .jahre button {
    background: var(--schurwolle);
    border: none;
    padding: 0.5rem 1rem;
    font-family: inherit;
    font-size: 1rem;
    color: var(--taubenblau);
    cursor: pointer;
  }

  .jahre button + button {
    border-left: 1px solid rgba(0, 32, 73, 0.2);
  }

  .jahre .jahr-aktiv {
    background: var(--taubenblau);
    color: var(--schurwolle);
    font-weight: 700;
  }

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

  .zeile-oben {
    display: flex;
    justify-content: space-between;
    gap: 0.5rem;
    font-size: 0.95rem;
  }

  .betrag {
    font-weight: 700;
    white-space: nowrap;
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
    border-top: 1px solid rgba(0, 32, 73, 0.15);
    padding-top: 0.6rem;
  }

  .offen {
    margin: 1rem 0 0;
    color: rgba(0, 32, 73, 0.7);
  }

  @media (max-width: 720px) {
    .spalten {
      grid-template-columns: 1fr;
    }
  }
</style>
