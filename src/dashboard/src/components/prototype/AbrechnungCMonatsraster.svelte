<script lang="ts">
  // PROTOTYPE (wegwerfbar) - Variante C: "Monatsraster".
  // Klare Ein/Ausgaben-Rechnung gegliedert nach Monaten: pro Monat Einnahmen,
  // Ausgaben und Saldo, per Klick die Buchungen des Monats.
  import { formatCurrency } from '../../utils/formatters';
  import {
    abrechnungsJahre,
    ausgabenFuer,
    ausgabenSumme,
    einnahmenSumme,
    monatsSummen,
    verkaeufeFuer,
    type Ausgabe,
    type Verkauf,
  } from './abrechnung-mock';

  const monatsNamen = [
    'Jänner',
    'Februar',
    'März',
    'April',
    'Mai',
    'Juni',
    'Juli',
    'August',
    'September',
    'Oktober',
    'November',
    'Dezember',
  ];

  let jahr = $state(2025);
  let offenMonat = $state<number | null>(null);

  const monate = $derived(monatsSummen(jahr));
  const maximum = $derived(
    Math.max(...monate.map((monat) => Math.max(monat.einnahmen, monat.ausgaben)), 1),
  );
  const einnahmen = $derived(einnahmenSumme(verkaeufeFuer(jahr)));
  const ausgaben = $derived(ausgabenSumme(ausgabenFuer(jahr)));
  const saldo = $derived(einnahmen - ausgaben);

  const buchungenFuerMonat = (monat: number) => {
    const praefix = `${jahr}-${String(monat + 1).padStart(2, '0')}`;
    const verkaeufe = verkaeufeFuer(jahr).filter((verkauf: Verkauf) =>
      verkauf.datum.startsWith(praefix),
    );
    const ausgabenListe = ausgabenFuer(jahr).filter((ausgabe: Ausgabe) =>
      ausgabe.datum.startsWith(praefix),
    );
    return [
      ...verkaeufe.map((verkauf) => ({
        datum: verkauf.datum,
        text: `${verkauf.produkt}${verkauf.anzahl > 1 ? ` ×${verkauf.anzahl}` : ''} · ${verkauf.kaeufer}`,
        betrag: verkauf.anzahl * verkauf.einzelpreis,
        istEinnahme: true,
        bezahlt: verkauf.bezahlt,
      })),
      ...ausgabenListe.map((ausgabe) => ({
        datum: ausgabe.datum,
        text: ausgabe.beschreibung,
        betrag: ausgabe.betrag,
        istEinnahme: false,
        bezahlt: true,
      })),
    ].sort((x, y) => x.datum.localeCompare(y.datum));
  };

  const hoehe = (wert: number): string => `${Math.max((wert / maximum) * 100, wert > 0 ? 6 : 0)}%`;
</script>

<section class="monate section">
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

    <p class="jahreszeile">
      Einnahmen <strong class="ein">{formatCurrency(einnahmen)}</strong>
      · Ausgaben <strong class="aus">{formatCurrency(ausgaben)}</strong>
      · Saldo <strong>{formatCurrency(saldo)}</strong>
    </p>

    <div class="raster">
      {#each monate as monat, index (index)}
        <button
          type="button"
          class="monats-karte"
          class:aktiv={offenMonat === index}
          onclick={() => (offenMonat = offenMonat === index ? null : index)}
        >
          <span class="monats-name">{monatsNamen[index]}</span>
          <span class="saeulen">
            <span class="saeule ein" style:height={hoehe(monat.einnahmen)}></span>
            <span class="saeule aus" style:height={hoehe(monat.ausgaben)}></span>
          </span>
          <span class="zahl ein">
            {monat.einnahmen > 0 ? formatCurrency(monat.einnahmen) : '—'}
          </span>
          <span class="zahl aus">{monat.ausgaben > 0 ? formatCurrency(monat.ausgaben) : '—'}</span>
          <span class="zahl saldo">{formatCurrency(monat.einnahmen - monat.ausgaben)}</span>
        </button>
      {/each}
    </div>

    {#if offenMonat !== null}
      <div class="card monats-detail">
        <h3>{monatsNamen[offenMonat]} {jahr}</h3>
        <table class="data-table">
          <thead>
            <tr>
              <th>Datum</th>
              <th>Buchung</th>
              <th class="zahl">Einnahmen</th>
              <th class="zahl">Ausgaben</th>
            </tr>
          </thead>
          <tbody>
            {#each buchungenFuerMonat(offenMonat) as buchung (buchung.datum + buchung.text)}
              <tr>
                <td>{new Date(buchung.datum).toLocaleDateString('de-AT')}</td>
                <td>
                  {buchung.text}
                  {#if !buchung.bezahlt}
                    <span class="offen-badge">offen</span>
                  {/if}
                </td>
                <td class="zahl ein">
                  {buchung.istEinnahme ? formatCurrency(buchung.betrag) : ''}
                </td>
                <td class="zahl aus">
                  {!buchung.istEinnahme ? formatCurrency(buchung.betrag) : ''}
                </td>
              </tr>
            {:else}
              <tr>
                <td colspan="4">Keine Buchungen in diesem Monat.</td>
              </tr>
            {/each}
          </tbody>
        </table>
      </div>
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
    margin-bottom: 0.5rem;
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

  .jahreszeile {
    margin: 0 0 1rem;
  }

  .ein {
    color: var(--weidegruen);
  }

  .aus {
    color: var(--backstein);
  }

  .raster {
    display: grid;
    grid-template-columns: repeat(4, minmax(0, 1fr));
    gap: 0.75rem;
  }

  .monats-karte {
    background: #fff;
    border: 1px solid rgba(0, 32, 73, 0.12);
    border-radius: 0.75rem;
    padding: 0.75rem;
    text-align: left;
    font-family: inherit;
    cursor: pointer;
    display: flex;
    flex-direction: column;
    gap: 0.35rem;
    color: var(--taubenblau);
  }

  .monats-karte:hover {
    border-color: var(--taubenblau);
  }

  .monats-karte.aktiv {
    outline: 2px solid var(--taubenblau);
  }

  .monats-name {
    font-weight: 700;
  }

  .saeulen {
    display: flex;
    align-items: flex-end;
    gap: 0.3rem;
    height: 3rem;
  }

  .saeule {
    width: 1rem;
    border-radius: 3px 3px 0 0;
    display: block;
  }

  .saeule.ein {
    background: var(--weidegruen);
  }

  .saeule.aus {
    background: var(--backstein);
  }

  .zahl {
    font-size: 0.9rem;
    font-weight: 700;
  }

  .zahl.ein {
    color: var(--weidegruen);
  }

  .zahl.aus {
    color: var(--backstein);
  }

  .monats-detail {
    margin-top: 1rem;
  }

  .monats-detail h3 {
    margin: 0 0 0.75rem;
  }

  td.zahl,
  th.zahl {
    text-align: right;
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

  @media (max-width: 720px) {
    .raster {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }
</style>
