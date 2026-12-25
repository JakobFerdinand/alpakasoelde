<script lang="ts">
  // Übersicht "Monatsraster": 12 Monatskarten mit Einnahmen, Ausgaben und
  // Saldo und separat ausgewiesenen Kassenbewegungen; ein Klick öffnet die Buchungen.
  import { formatCurrency } from '../../utils/formatters';
  import { monatsSummen, type AbrechnungEintrag } from '../../utils/abrechnung';
  import { kassenbuchZeilen } from '../../utils/verknuepfungen';

  let {
    jahr,
    eintraege,
  }: {
    jahr: number;
    eintraege: AbrechnungEintrag[];
  } = $props();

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

  let offenMonat = $state<number | null>(null);

  const monate = $derived(monatsSummen(eintraege));
  const maximum = $derived(
    Math.max(
      ...monate.map((monat) =>
        Math.max(monat.einnahmen, monat.ausgaben, monat.bareinlagen, monat.barentnahmen),
      ),
      1,
    ),
  );
  const saldo = $derived(
    monate.reduce((summe, monat) => summe + monat.einnahmen - monat.ausgaben, 0),
  );
  const bareinlagen = $derived(monate.reduce((summe, monat) => summe + monat.bareinlagen, 0));
  const barentnahmen = $derived(monate.reduce((summe, monat) => summe + monat.barentnahmen, 0));

  const buchungenFuerMonat = $derived.by(() => {
    const proMonat: AbrechnungEintrag[][] = Array.from({ length: 12 }, () => []);
    for (const eintrag of eintraege) {
      const monat = Number(eintrag.datum.slice(5, 7)) - 1;
      if (Number.isInteger(monat) && monat >= 0 && monat <= 11) proMonat[monat].push(eintrag);
    }
    return proMonat.map((buchungen) => kassenbuchZeilen(buchungen).map((zeile) => zeile.eintrag));
  });

  const hoehe = (wert: number): string => `${Math.max((wert / maximum) * 100, wert > 0 ? 6 : 0)}%`;
</script>

<div class="monate">
  <p class="jahreszeile">
    Einnahmen
    <strong class="ein">{formatCurrency(monate.reduce((s, m) => s + m.einnahmen, 0))}</strong>
    · Ausgaben
    <strong class="aus">{formatCurrency(monate.reduce((s, m) => s + m.ausgaben, 0))}</strong>
    · Saldo <strong>{formatCurrency(saldo)}</strong>
    <br />
    Bareinlagen <strong class="einlage">{formatCurrency(bareinlagen)}</strong>
    · Barentnahmen <strong class="entnahme">{formatCurrency(barentnahmen)}</strong>
    · Kassenänderung <strong>{formatCurrency(saldo + bareinlagen - barentnahmen)}</strong>
  </p>
  <p class="hinweis">
    Der Saldo enthält nur Einnahmen und Ausgaben. Die Kassenänderung berücksichtigt zusätzlich
    Bareinlagen und Barentnahmen.
  </p>

  <div class="raster">
    {#each monate as monat, index (index)}
      <button
        type="button"
        class="monats-karte"
        class:aktiv={offenMonat === index}
        class:leer={!(monat.einnahmen || monat.ausgaben || monat.bareinlagen || monat.barentnahmen)}
        onclick={() => (offenMonat = offenMonat === index ? null : index)}
      >
        <span class="monats-name">{monatsNamen[index]}</span>
        <span class="saeulen" aria-hidden="true">
          <span class="saeule ein" style:height={hoehe(monat.einnahmen)}></span>
          <span class="saeule aus" style:height={hoehe(monat.ausgaben)}></span>
          <span class="saeule einlage" style:height={hoehe(monat.bareinlagen)}></span>
          <span class="saeule entnahme" style:height={hoehe(monat.barentnahmen)}></span>
        </span>
        <span class="monatswert ein">
          <span>Einnahmen</span><strong>{formatCurrency(monat.einnahmen)}</strong>
        </span>
        <span class="monatswert aus">
          <span>Ausgaben</span><strong>{formatCurrency(monat.ausgaben)}</strong>
        </span>
        <span class="monatswert einlage">
          <span>Bareinlagen</span><strong>{formatCurrency(monat.bareinlagen)}</strong>
        </span>
        <span class="monatswert entnahme">
          <span>Barentnahmen</span><strong>{formatCurrency(monat.barentnahmen)}</strong>
        </span>
        <span class="monatswert saldo">
          <span>Saldo</span><strong>{formatCurrency(monat.einnahmen - monat.ausgaben)}</strong>
        </span>
        <span class="monatswert">
          <span>Kassenänderung</span><strong>
            {formatCurrency(
              monat.einnahmen - monat.ausgaben + monat.bareinlagen - monat.barentnahmen,
            )}
          </strong>
        </span>
      </button>
    {/each}
  </div>

  {#if offenMonat !== null}
    <div class="card monats-detail">
      <h3>{monatsNamen[offenMonat]} {jahr}</h3>
      <div class="table-wrapper">
        <table class="data-table">
          <thead>
            <tr>
              <th>Datum</th>
              <th>Buchung</th>
              <th class="zahl">Einnahmen</th>
              <th class="zahl">Ausgaben</th>
              <th class="zahl">Bareinlagen</th>
              <th class="zahl">Barentnahmen</th>
            </tr>
          </thead>
          <tbody>
            {#each buchungenFuerMonat[offenMonat] as buchung (buchung.id)}
              <tr>
                <td>{new Date(buchung.datum).toLocaleDateString('de-AT')}</td>
                <td>
                  {buchung.bezeichnung}{buchung.anzahl > 1 ? ` ×${buchung.anzahl}` : ''}
                  {#if buchung.person}
                    · {buchung.person}
                  {/if}
                  {#if buchung.quelle === 'gutschein'}
                    <span class="badge badge-himmelblau">Gutschein</span>
                  {:else if !buchung.bezahlt}
                    <span class="badge badge-backstein">offen</span>
                  {:else if buchung.art === 'bareinlage' || buchung.art === 'barentnahme'}
                    <span class="badge badge-himmelblau">
                      {buchung.art === 'bareinlage' ? 'Bareinlage' : 'Barentnahme'}
                    </span>
                  {/if}
                </td>
                <td class="zahl ein">
                  {buchung.art === 'einnahme' ? formatCurrency(buchung.betrag) : ''}
                </td>
                <td class="zahl aus">
                  {buchung.art === 'ausgabe' ? formatCurrency(buchung.betrag) : ''}
                </td>
                <td class="zahl einlage">
                  {buchung.art === 'bareinlage' ? formatCurrency(buchung.betrag) : ''}
                </td>
                <td class="zahl entnahme">
                  {buchung.art === 'barentnahme' ? formatCurrency(buchung.betrag) : ''}
                </td>
              </tr>
            {:else}
              <tr>
                <td colspan="6">Keine Buchungen in diesem Monat.</td>
              </tr>
            {/each}
          </tbody>
          <tfoot>
            <tr>
              <td colspan="2">Summe {monatsNamen[offenMonat]}</td>
              <td class="zahl ein">{formatCurrency(monate[offenMonat].einnahmen)}</td>
              <td class="zahl aus">{formatCurrency(monate[offenMonat].ausgaben)}</td>
              <td class="zahl einlage">{formatCurrency(monate[offenMonat].bareinlagen)}</td>
              <td class="zahl entnahme">{formatCurrency(monate[offenMonat].barentnahmen)}</td>
            </tr>
          </tfoot>
        </table>
      </div>
    </div>
  {/if}
</div>

<style>
  .jahreszeile {
    margin: 0 0 0.5rem;
    line-height: 1.8;
  }

  .hinweis {
    margin: 0 0 1rem;
    color: rgb(var(--tinte) / 0.7);
    font-size: 0.9rem;
  }

  .ein {
    color: var(--weidegruen);
  }

  .aus {
    color: var(--backstein);
  }

  .einlage {
    color: var(--taubenblau);
  }
  .entnahme {
    color: #65605a;
  }

  .raster {
    display: grid;
    grid-template-columns: repeat(4, minmax(0, 1fr));
    gap: 0.75rem;
  }

  .monats-karte {
    min-width: 0;
    background: var(--weiss);
    border: 1px solid rgb(var(--tinte) / 0.12);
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

  .saeule.einlage {
    background: var(--taubenblau);
  }
  .saeule.entnahme {
    background: #65605a;
  }

  .monatswert {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    gap: 0.4rem;
    font-size: 0.85rem;
  }

  .monatswert strong {
    text-align: right;
    white-space: nowrap;
    font-variant-numeric: tabular-nums;
  }

  .monatswert.saldo {
    border-top: 1px solid rgb(var(--tinte) / 0.15);
    padding-top: 0.35rem;
  }

  .zahl {
    font-size: 0.9rem;
    font-weight: 700;
    font-variant-numeric: tabular-nums;
    white-space: nowrap;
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

  .badge {
    margin-left: 0.4rem;
  }

  tfoot td {
    border-top: 2px solid var(--taubenblau);
    font-weight: 700;
  }

  @media (min-width: 721px) and (max-width: 1100px) {
    .raster {
      grid-template-columns: repeat(3, minmax(0, 1fr));
    }
  }

  @media (max-width: 720px) {
    .raster {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }

  @media (max-width: 480px) {
    .raster {
      grid-template-columns: 1fr;
    }
  }

  /* Einspaltig braucht ein leerer Monat keinen Platz für Säulen. */
  @media (max-width: 480px) {
    .monats-karte.leer .saeulen {
      display: none;
    }
  }
</style>
