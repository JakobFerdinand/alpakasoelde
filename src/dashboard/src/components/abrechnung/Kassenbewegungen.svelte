<script lang="ts">
  import { formatCurrency, formatDate } from '../../utils/formatters';
  import { kassenbewegungenNachPerson, type AbrechnungEintrag } from '../../utils/abrechnung';

  let { jahr, eintraege }: { jahr: number; eintraege: AbrechnungEintrag[] } = $props();
  const personen = $derived(kassenbewegungenNachPerson(eintraege));
</script>

<section class="kassenbewegungen" aria-label="Bareinlagen und Barentnahmen nach Person">
  <h3>Bareinlagen und Barentnahmen {jahr}</h3>
  <p class="hinweis">
    Der Saldo je Person entspricht ihren Bareinlagen abzüglich ihrer Barentnahmen.
  </p>
  <div class="personen">
    {#each personen as gruppe (gruppe.person)}
      <section class="card person" aria-label={gruppe.person}>
        <h4>{gruppe.person}</h4>
        <div class="table-wrapper">
          <table class="data-table">
            <thead>
              <tr><th>Datum</th><th>Buchung</th><th class="zahl">Betrag</th></tr>
            </thead>
            <tbody>
              {#each gruppe.buchungen as buchung (buchung.id)}
                <tr>
                  <td class="datum">{formatDate(buchung.datum)}</td>
                  <td>
                    <span>{buchung.art === 'bareinlage' ? 'Bareinlage' : 'Barentnahme'}</span>
                    {#if buchung.bezeichnung.trim().toLowerCase() !== buchung.art}
                      <span class="notiz">{buchung.bezeichnung}</span>
                    {/if}
                    {#if buchung.notiz}<span class="notiz">{buchung.notiz}</span>{/if}
                  </td>
                  <td
                    class="zahl"
                    class:ein={buchung.art === 'bareinlage'}
                    class:aus={buchung.art === 'barentnahme'}
                  >
                    {buchung.art === 'bareinlage' ? '+' : '−'}{formatCurrency(buchung.betrag)}
                  </td>
                </tr>
              {:else}
                <tr><td colspan="3">Keine Kassenbewegungen in {jahr}.</td></tr>
              {/each}
            </tbody>
            <tfoot>
              <tr>
                <th colspan="2" scope="row">Bareinlagen</th><td class="zahl ein">
                  +{formatCurrency(gruppe.bareinlagen)}
                </td>
              </tr>
              <tr>
                <th colspan="2" scope="row">Barentnahmen</th><td class="zahl aus">
                  −{formatCurrency(gruppe.barentnahmen)}
                </td>
              </tr>
              <tr>
                <th colspan="2" scope="row">Saldo</th><td class="zahl">
                  {formatCurrency(gruppe.saldo)}
                </td>
              </tr>
            </tfoot>
          </table>
        </div>
      </section>
    {/each}
  </div>
</section>

<style>
  h3 {
    margin: 0 0 0.5rem;
  }
  h4 {
    margin: 0 0 0.75rem;
    font-size: 1.1rem;
  }
  .hinweis {
    margin: 0 0 1rem;
    color: rgba(0, 32, 73, 0.7);
  }
  .personen {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 1rem;
  }
  .person {
    min-width: 0;
  }
  .datum {
    white-space: nowrap;
  }
  .notiz {
    display: block;
    font-size: 0.85rem;
    color: rgba(0, 32, 73, 0.7);
  }
  .zahl {
    text-align: right;
    white-space: nowrap;
    font-variant-numeric: tabular-nums;
    font-weight: 700;
  }
  .ein {
    color: var(--weidegruen);
  }
  .aus {
    color: var(--backstein);
  }
  tfoot th {
    background: transparent;
    color: var(--taubenblau);
  }
  tfoot tr:first-child > * {
    border-top: 2px solid var(--taubenblau);
  }
  @media (max-width: 1000px) {
    .personen {
      grid-template-columns: 1fr;
    }
  }
</style>
