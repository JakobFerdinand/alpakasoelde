<script lang="ts">
  import { gegenbuchungIds } from '../../utils/buchungsregeln';
  import { formatCurrency, formatDate } from '../../utils/formatters';
  import type { AbrechnungEintrag } from '../../utils/abrechnung';
  import { rueckzahlungsrechnung, rueckzahlungsStichtag } from '../../utils/rueckzahlung';

  let { jahr, eintraege }: { jahr: number; eintraege: AbrechnungEintrag[] } = $props();
  const stichtag = $derived(rueckzahlungsStichtag(jahr));
  const rechnung = $derived(rueckzahlungsrechnung(eintraege, stichtag));
</script>

<section class="kassenbewegungen" aria-label="Bareinlagen und Barentnahmen nach Person">
  <h3>Rückzahlungsrechnung</h3>
  <p class="hinweis">
    Jahresübergreifend: alle erfassten Buchungen bis {formatDate(stichtag)}. Bei abgeschlossenen
    Jahren gilt der Jahresende-Stand, sonst der heutige Stand.
  </p>
  <div class="card rueckzahlung" aria-label="Bestand nach Rückzahlung der Einlagen">
    <dl class="rechnung">
      <div>
        <dt>Rechnerischer Bestand</dt>
        <dd>{formatCurrency(rechnung.bestand)}</dd>
      </div>
      <div>
        <dt>Noch nicht zurückgezahlte Einlagen</dt>
        <dd>−{formatCurrency(rechnung.offeneEinlagen)}</dd>
      </div>
      <div class="ergebnis" class:aus={rechnung.verbleibend < 0}>
        <dt>Verbleibend nach Rückzahlung</dt>
        <dd>{formatCurrency(rechnung.verbleibend)}</dd>
      </div>
    </dl>
    {#if rechnung.fehlbetrag > 0 && rechnung.offeneEinlagen > 0}
      <p class="aus ergebnis-hinweis">
        Für die vollständige Rückzahlung fehlen {formatCurrency(rechnung.fehlbetrag)}.
      </p>
    {:else if rechnung.bestand < 0}
      <p class="aus ergebnis-hinweis">
        Keine offenen Einlagen. Der rechnerische Bestand liegt um {formatCurrency(
          -rechnung.bestand,
        )}
        unter 0 €.
      </p>
    {:else if rechnung.offeneEinlagen === 0}
      <p class="ergebnis-hinweis">Keine offenen Einlagen.</p>
    {:else}
      <p class="ergebnis-hinweis">
        Nach vollständiger Rückzahlung bleiben {formatCurrency(rechnung.verbleibend)} übrig.
      </p>
    {/if}
    <p class="hinweis grundlage">
      Berechnet aus bezahlten Buchungen, mit Startwert 0 € vor der ersten erfassten Buchung. Offene
      und zukünftige Buchungen sind nicht enthalten. Barentnahmen werden als Rückzahlungen an die
      jeweilige Person angerechnet.
    </p>
  </div>
  <div class="personen">
    {#each rechnung.personen as gruppe (gruppe.person)}
      <section class="card person" aria-label={gruppe.person}>
        <h4>{gruppe.person}</h4>
        <dl class="rechnung person-summen">
          <div>
            <dt>Eingelegt</dt>
            <dd>{formatCurrency(gruppe.bareinlagen)}</dd>
          </div>
          <div>
            <dt>Bereits entnommen</dt>
            <dd>−{formatCurrency(gruppe.barentnahmen)}</dd>
          </div>
          <div class="ergebnis">
            <dt>Noch nicht zurückgezahlt</dt>
            <dd>{formatCurrency(gruppe.nochEingelegt)}</dd>
          </div>
          {#if gruppe.mehrEntnommen > 0}
            <div class="aus">
              <dt>Über die Einlagen hinaus entnommen</dt>
              <dd>{formatCurrency(gruppe.mehrEntnommen)}</dd>
            </div>
          {/if}
        </dl>
        {#if gruppe.mehrEntnommen > 0}
          <p class="hinweis grundlage">
            Dieser Betrag wird nicht mit den offenen Einlagen der anderen Person verrechnet.
          </p>
        {/if}
        <details>
          <summary>Buchungen bis {formatDate(stichtag)} ({gruppe.buchungen.length})</summary>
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
                      {#each gegenbuchungIds(buchung) as partnerId (partnerId)}
                        {@const partner = eintraege.find((eintrag) => eintrag.id === partnerId)}
                        {#if partner}<span class="notiz">
                            Verknüpft: {partner.bezeichnung} · {formatDate(partner.datum)}
                          </span>{/if}
                      {/each}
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
                  <tr><td colspan="3">Keine Kassenbewegungen bis {formatDate(stichtag)}.</td></tr>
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
                  <th colspan="2" scope="row">Einlagen abzüglich Entnahmen</th><td class="zahl">
                    {formatCurrency(gruppe.saldo)}
                  </td>
                </tr>
              </tfoot>
            </table>
          </div>
        </details>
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
    color: rgb(var(--tinte) / 0.7);
  }
  .rueckzahlung {
    margin-bottom: 1rem;
  }
  .rechnung {
    margin: 0;
  }
  .rechnung > div {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    gap: 0.75rem;
    padding: 0.5rem 0;
  }
  .rechnung dd {
    margin: 0;
    text-align: right;
    white-space: nowrap;
    font-variant-numeric: tabular-nums;
    font-weight: 700;
  }
  .ergebnis {
    border-top: 1px solid rgb(var(--tinte) / 0.2);
    font-weight: 700;
  }
  .ergebnis-hinweis {
    margin: 0.5rem 0;
    font-weight: 700;
  }
  .grundlage {
    margin: 0.75rem 0 0;
    font-size: 0.85rem;
  }
  .person-summen {
    font-size: 0.95rem;
  }
  summary {
    margin-top: 1rem;
    cursor: pointer;
    font-size: 0.9rem;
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
    color: rgb(var(--tinte) / 0.7);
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
