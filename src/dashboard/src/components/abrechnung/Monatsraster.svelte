<script lang="ts">
  // Übersicht "Monatsraster": 12 Monatskarten mit Einnahmen, Ausgaben und
  // Saldo; ein Klick öffnet die Buchungen des Monats.
  import { formatCurrency } from '../../utils/formatters';
  import { monatsSummen, type AbrechnungEintrag } from '../../utils/abrechnung';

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
    Math.max(...monate.map((monat) => Math.max(monat.einnahmen, monat.ausgaben)), 1),
  );
  const saldo = $derived(
    monate.reduce((summe, monat) => summe + monat.einnahmen - monat.ausgaben, 0),
  );

  const buchungenFuerMonat = $derived.by(() => {
    const proMonat: AbrechnungEintrag[][] = Array.from({ length: 12 }, () => []);
    for (const eintrag of eintraege) {
      const monat = Number(eintrag.datum.slice(5, 7)) - 1;
      if (monat >= 0 && monat <= 11) proMonat[monat].push(eintrag);
    }
    return proMonat;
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
        <span class="zahl aus">
          {monat.ausgaben > 0 ? formatCurrency(monat.ausgaben) : '—'}
        </span>
        <span class="zahl saldo">{formatCurrency(monat.einnahmen - monat.ausgaben)}</span>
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
                  {buchung.art === 'einnahme' || buchung.art === 'bareinlage'
                    ? formatCurrency(buchung.betrag)
                    : ''}
                </td>
                <td class="zahl aus">
                  {buchung.art === 'ausgabe' || buchung.art === 'barentnahme'
                    ? formatCurrency(buchung.betrag)
                    : ''}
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
    </div>
  {/if}
</div>

<style>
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

  .badge {
    margin-left: 0.4rem;
  }

  @media (max-width: 720px) {
    .raster {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }
</style>
