<script lang="ts">
  // Editierbare Eingabetabelle: alle Buchungen eines Jahres mit getrennten
  // Ein-/Aus-Spalten und Summenzeile. Eigene Buchungen ("buchung") lassen
  // sich anlegen, ändern und löschen; die verknüpften Quellen (verkaufte
  // Gutscheine, Alpaka-Ereignisse mit Kosten) erscheinen schreibgeschützt
  // mit Herkunfts-Badge.
  import { formatCurrency, formatDate } from '../../utils/formatters';
  import {
    ausgabenSumme,
    einnahmenSumme,
    type AbrechnungBuchung,
    type AbrechnungEintrag,
  } from '../../utils/abrechnung';
  import { Pencil, Plus, Trash2 } from '@lucide/svelte';

  let {
    jahr,
    eintraege,
    onSpeichern,
    onLoeschen,
  }: {
    jahr: number;
    eintraege: AbrechnungEintrag[];
    onSpeichern: (buchung: AbrechnungBuchung, id?: string) => Promise<string | null>;
    onLoeschen: (id: string) => Promise<string | null>;
  } = $props();

  type Entwurf = {
    art: 'einnahme' | 'ausgabe';
    datum: string;
    bezeichnung: string;
    kategorie: string;
    person: string;
    anzahl: string;
    einzelpreis: string;
    betrag: string;
    zahlart: '' | 'Bar' | 'Online';
    bezahlt: boolean;
  };

  const leererEntwurf = (art: 'einnahme' | 'ausgabe'): Entwurf => ({
    art,
    datum: '',
    bezeichnung: '',
    kategorie: '',
    person: '',
    anzahl: '1',
    einzelpreis: '',
    betrag: '',
    zahlart: '',
    bezahlt: true,
  });

  const entwurfVon = (eintrag: AbrechnungEintrag): Entwurf => ({
    art: eintrag.art,
    datum: eintrag.datum,
    bezeichnung: eintrag.bezeichnung,
    kategorie: eintrag.kategorie ?? '',
    person: eintrag.person ?? '',
    anzahl: String(eintrag.anzahl),
    einzelpreis: String(eintrag.einzelpreis),
    betrag: String(eintrag.betrag),
    zahlart: eintrag.zahlart ?? '',
    bezahlt: eintrag.bezahlt,
  });

  let neuOffen = $state(false);
  let neuerEntwurf = $state<Entwurf>(leererEntwurf('einnahme'));
  let bearbeiteId = $state<string | null>(null);
  let bearbeitungsEntwurf = $state<Entwurf>(leererEntwurf('einnahme'));
  let loeschBestaetigung = $state<string | null>(null);
  let formFehler = $state('');
  let senden = $state(false);

  const einnahmen = $derived(einnahmenSumme(eintraege));
  const ausgaben = $derived(ausgabenSumme(eintraege));
  const saldo = $derived(einnahmen - ausgaben);

  const startNeu = (art: 'einnahme' | 'ausgabe') => {
    neuerEntwurf = leererEntwurf(art);
    bearbeiteId = null;
    formFehler = '';
    neuOffen = true;
  };

  const startBearbeiten = (eintrag: AbrechnungEintrag) => {
    neuOffen = false;
    bearbeitungsEntwurf = entwurfVon(eintrag);
    formFehler = '';
    bearbeiteId = eintrag.id;
  };

  const abbrechen = () => {
    neuOffen = false;
    bearbeiteId = null;
    formFehler = '';
  };

  const vorschauBetrag = (entwurf: Entwurf): string => {
    if (entwurf.art === 'einnahme') {
      const betrag = toZahl(entwurf.anzahl) * toZahl(entwurf.einzelpreis);
      return betrag > 0 ? formatCurrency(Math.round(betrag * 100) / 100) : '—';
    }
    return toZahl(entwurf.betrag) > 0 ? formatCurrency(toZahl(entwurf.betrag)) : '—';
  };

  const toZahl = (wert: string): number => {
    const zahl = Number(wert.replace(',', '.'));
    return Number.isFinite(zahl) ? zahl : 0;
  };

  const validiere = (entwurf: Entwurf): string | null => {
    if (!entwurf.datum) return 'Bitte ein Datum angeben.';
    if (!entwurf.bezeichnung.trim()) return 'Bitte eine Bezeichnung angeben.';
    if (entwurf.art === 'einnahme') {
      if (toZahl(entwurf.anzahl) <= 0) return 'Die Anzahl muss größer als 0 sein.';
      if (toZahl(entwurf.einzelpreis) <= 0) return 'Der Einzelpreis muss größer als 0 sein.';
    } else {
      if (toZahl(entwurf.betrag) <= 0) return 'Der Betrag muss größer als 0 sein.';
      if (!entwurf.kategorie.trim()) return 'Bitte eine Kategorie angeben.';
    }
    return null;
  };

  async function entwurfSpeichern(entwurf: Entwurf, id?: string) {
    const fehler = validiere(entwurf);
    if (fehler) {
      formFehler = fehler;
      return;
    }

    senden = true;
    const buchung: AbrechnungBuchung =
      entwurf.art === 'einnahme'
        ? {
            art: 'einnahme',
            datum: entwurf.datum,
            bezeichnung: entwurf.bezeichnung.trim(),
            person: entwurf.person.trim() || null,
            anzahl: toZahl(entwurf.anzahl),
            einzelpreis: toZahl(entwurf.einzelpreis),
            betrag: Math.round(toZahl(entwurf.anzahl) * toZahl(entwurf.einzelpreis) * 100) / 100,
            zahlart: entwurf.zahlart || null,
            bezahlt: entwurf.bezahlt,
          }
        : {
            art: 'ausgabe',
            datum: entwurf.datum,
            bezeichnung: entwurf.bezeichnung.trim(),
            kategorie: entwurf.kategorie.trim(),
            betrag: toZahl(entwurf.betrag),
          };

    const error = await onSpeichern(buchung, id);
    senden = false;
    if (error) {
      formFehler = error;
      return;
    }
    abbrechen();
  }

  async function loeschen(id: string) {
    if (loeschBestaetigung !== id) {
      loeschBestaetigung = id;
      return;
    }
    loeschBestaetigung = null;
    const error = await onLoeschen(id);
    if (error) formFehler = error;
  }

  const quelleLabel = (quelle: AbrechnungEintrag['quelle']): string =>
    quelle === 'gutschein' ? 'Gutschein' : 'Ereignis';
</script>

{#snippet entwurfZeile(entwurf: Entwurf, id?: string)}
  <tr class="edit-zeile">
    <td colspan="6">
      <div class="formular">
        <div class="art-wechsel" role="group" aria-label="Buchungsart">
          <button
            type="button"
            class:art-aktiv={entwurf.art === 'einnahme'}
            onclick={() => (entwurf.art = 'einnahme')}
          >
            Einnahme
          </button>
          <button
            type="button"
            class:art-aktiv-ausgabe={entwurf.art === 'ausgabe'}
            onclick={() => (entwurf.art = 'ausgabe')}
          >
            Ausgabe
          </button>
        </div>
        <label>
          <span>Datum</span>
          <input type="date" bind:value={entwurf.datum} required />
        </label>
        <label>
          <span>Bezeichnung</span>
          <input type="text" bind:value={entwurf.bezeichnung} placeholder="z. B. Schuheinlagen" />
        </label>
        {#if entwurf.art === 'einnahme'}
          <label>
            <span>Käufer</span>
            <input type="text" bind:value={entwurf.person} placeholder="optional" />
          </label>
          <label>
            <span>Anzahl</span>
            <input type="number" step="any" min="0" bind:value={entwurf.anzahl} />
          </label>
          <label>
            <span>Einzelpreis (€)</span>
            <input type="number" step="any" min="0" bind:value={entwurf.einzelpreis} />
          </label>
          <label>
            <span>Zahlart</span>
            <select bind:value={entwurf.zahlart}>
              <option value="">—</option>
              <option value="Bar">Bar</option>
              <option value="Online">Online</option>
            </select>
          </label>
          <label class="checkbox">
            <input type="checkbox" bind:checked={entwurf.bezahlt} />
            <span>bezahlt</span>
          </label>
        {:else}
          <label>
            <span>Kategorie</span>
            <input type="text" bind:value={entwurf.kategorie} placeholder="z. B. Heu & Futter" />
          </label>
          <label>
            <span>Betrag (€)</span>
            <input type="number" step="any" min="0" bind:value={entwurf.betrag} />
          </label>
        {/if}
        <div class="vorschau">
          <span>Betrag</span>
          <strong>{vorschauBetrag(entwurf)}</strong>
        </div>
        <div class="form-aktionen">
          {#if formFehler}
            <p class="form-fehler">{formFehler}</p>
          {/if}
          <button type="button" class="ghost-button" onclick={abbrechen} disabled={senden}>
            Abbrechen
          </button>
          <button
            type="button"
            class="primary-button"
            disabled={senden}
            onclick={() => entwurfSpeichern(entwurf, id)}
          >
            {id ? 'Änderungen speichern' : 'Buchung speichern'}
          </button>
        </div>
      </div>
    </td>
  </tr>
{/snippet}

<div class="table-wrapper">
  <table class="data-table buchungen">
    <thead>
      <tr>
        <th>Datum</th>
        <th>Buchung</th>
        <th>Gruppe</th>
        <th class="zahl">Einnahmen</th>
        <th class="zahl">Ausgaben</th>
        <th class="aktionen-th"><span class="visually-hidden">Aktionen</span></th>
      </tr>
    </thead>
    <tbody>
      <tr class="neu-zeile">
        <td colspan="6">
          <div class="neu-leiste">
            <span class="hinweis">Neue Buchung:</span>
            <button type="button" class="chip" onclick={() => startNeu('einnahme')}>
              <Plus /> Einnahme
            </button>
            <button type="button" class="chip" onclick={() => startNeu('ausgabe')}>
              <Plus /> Ausgabe
            </button>
          </div>
        </td>
      </tr>

      {#if neuOffen}
        {@render entwurfZeile(neuerEntwurf)}
      {/if}

      {#each eintraege as eintrag (eintrag.id)}
        {#if bearbeiteId === eintrag.id}
          {@render entwurfZeile(bearbeitungsEntwurf, eintrag.id)}
        {:else}
          <tr class:offen-zeile={eintrag.art === 'einnahme' && !eintrag.bezahlt}>
            <td class="datum-zelle">{formatDate(eintrag.datum)}</td>
            <td class="buchung-zelle">
              {eintrag.bezeichnung}{eintrag.anzahl > 1 ? ` ×${eintrag.anzahl}` : ''}
              {#if eintrag.person}
                · {eintrag.person}
              {/if}
              {#if eintrag.art === 'einnahme' && !eintrag.bezahlt}
                <span class="badge offen-badge">offen</span>
              {/if}
            </td>
            <td class="gruppe-zelle">
              {eintrag.kategorie ?? eintrag.zahlart ?? '—'}
              {#if eintrag.quelle !== 'buchung'}
                <span class="badge">{quelleLabel(eintrag.quelle)}</span>
              {/if}
            </td>
            <td class="zahl ein" class:leer={eintrag.art !== 'einnahme'}>
              {eintrag.art === 'einnahme' ? formatCurrency(eintrag.betrag) : ''}
            </td>
            <td class="zahl aus" class:leer={eintrag.art !== 'ausgabe'}>
              {eintrag.art === 'ausgabe' ? formatCurrency(eintrag.betrag) : ''}
            </td>
            <td class="aktionen" class:leer={eintrag.quelle !== 'buchung'}>
              {#if eintrag.quelle === 'buchung'}
                <button
                  type="button"
                  class="icon-button"
                  aria-label="Buchung bearbeiten"
                  onclick={() => startBearbeiten(eintrag)}
                >
                  <Pencil />
                </button>
                <button
                  type="button"
                  class="icon-button"
                  class:loesch-bestaetigen={loeschBestaetigung === eintrag.id}
                  aria-label={loeschBestaetigung === eintrag.id
                    ? 'Löschen bestätigen'
                    : 'Buchung löschen'}
                  onclick={() => loeschen(eintrag.id)}
                >
                  <Trash2 />
                </button>
              {/if}
            </td>
          </tr>
        {/if}
      {:else}
        <tr>
          <td colspan="6">Keine Buchungen in {jahr}. Leg die erste oben an.</td>
        </tr>
      {/each}
    </tbody>
    <tfoot>
      <tr>
        <td class="summen-label" colspan="3">Summe {jahr}</td>
        <td class="zahl ein" class:leer={einnahmen === 0}>{formatCurrency(einnahmen)}</td>
        <td class="zahl aus" class:leer={ausgaben === 0}>{formatCurrency(ausgaben)}</td>
        <td class="leer"></td>
      </tr>
      <tr>
        <td class="summen-label" colspan="3">Saldo (Einnahmen − Ausgaben)</td>
        <td class="zahl saldo" colspan="3">{formatCurrency(saldo)}</td>
      </tr>
    </tfoot>
  </table>
</div>

<style>
  .neu-leiste {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    flex-wrap: wrap;
  }

  .hinweis {
    color: rgba(0, 32, 73, 0.6);
    font-size: 0.9rem;
  }

  .chip {
    display: inline-flex;
    align-items: center;
    gap: 0.3rem;
    background: var(--schurwolle);
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 999px;
    padding: 0.35rem 0.8rem;
    font-family: inherit;
    font-size: 0.9rem;
    color: var(--taubenblau);
    cursor: pointer;
  }

  .chip:hover {
    background: rgba(0, 32, 73, 0.05);
  }

  .chip :global(svg) {
    width: 1rem;
    height: 1rem;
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

  tr.offen-zeile td {
    background: rgba(215, 133, 75, 0.12);
  }

  .neu-zeile td {
    background: rgba(141, 165, 211, 0.12);
  }

  .badge {
    display: inline-block;
    margin-left: 0.4rem;
    padding: 0.1rem 0.45rem;
    border-radius: 999px;
    background: var(--himmelblau);
    color: var(--schurwolle);
    font-size: 0.75rem;
    font-weight: 700;
  }

  .offen-badge {
    background: var(--backstein);
  }

  tfoot td {
    border-top: 2px solid var(--taubenblau);
    font-weight: 700;
  }

  .saldo {
    color: var(--taubenblau);
  }

  .aktionen {
    white-space: nowrap;
    text-align: right;
  }

  .aktionen-th {
    width: 5rem;
  }

  .icon-button :global(svg) {
    width: 1.1rem;
    height: 1.1rem;
  }

  .loesch-bestaetigen {
    color: #b00020;
  }

  .edit-zeile td {
    background: var(--schurwolle);
  }

  .formular {
    display: grid;
    grid-template-columns: repeat(4, minmax(0, 1fr));
    gap: 0.75rem;
    align-items: end;
    padding: 0.25rem 0;
  }

  .formular label {
    display: flex;
    flex-direction: column;
    gap: 0.25rem;
    font-size: 0.85rem;
    font-weight: 600;
  }

  .formular label.checkbox {
    flex-direction: row;
    align-items: center;
    gap: 0.4rem;
  }

  .formular input:not([type='checkbox']),
  .formular select {
    padding: 0.5rem 0.6rem;
    border: 1px solid rgba(0, 32, 73, 0.15);
    border-radius: 0.4rem;
    font-family: inherit;
    font-size: 0.95rem;
    background: #fff;
    width: 100%;
  }

  .art-wechsel {
    display: inline-flex;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.5rem;
    overflow: hidden;
  }

  .art-wechsel button {
    background: #fff;
    border: none;
    padding: 0.45rem 0.8rem;
    font-family: inherit;
    font-size: 0.9rem;
    color: var(--taubenblau);
    cursor: pointer;
  }

  .art-wechsel .art-aktiv {
    background: var(--weidegruen);
    color: var(--schurwolle);
    font-weight: 700;
  }

  .art-wechsel .art-aktiv-ausgabe {
    background: var(--backstein);
    color: var(--schurwolle);
    font-weight: 700;
  }

  .vorschau {
    display: flex;
    flex-direction: column;
    font-size: 0.85rem;
  }

  .vorschau strong {
    font-size: 1.05rem;
  }

  .form-aktionen {
    grid-column: 1 / -1;
    display: flex;
    justify-content: flex-end;
    align-items: center;
    gap: 0.75rem;
  }

  .form-fehler {
    margin: 0;
    color: #b00020;
    font-weight: 600;
  }

  .visually-hidden {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
  }

  @media (max-width: 900px) {
    .formular {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }

  /* Mobile: jede Zeile als gestapelte Karte, volle Breite, kein Seitwärtsscroll. */
  @media (max-width: 720px) {
    .buchungen thead {
      display: none;
    }

    .buchungen,
    .buchungen tbody,
    .buchungen tfoot {
      display: block;
      width: 100%;
    }

    .buchungen tr {
      display: block;
      border-bottom: 1px solid rgba(0, 32, 73, 0.1);
    }

    .buchungen td {
      display: block;
      width: 100%;
      padding: 0.2rem 0.5rem;
      border-bottom: none;
    }

    .neu-zeile td,
    .edit-zeile td {
      padding: 0.5rem;
    }

    .buchungen tbody tr:not(.neu-zeile):not(.edit-zeile) {
      display: grid;
      grid-template-columns: 1fr auto;
      grid-template-areas:
        'buchung aktionen'
        'datum datum'
        'gruppe gruppe'
        'ein ein'
        'aus aus';
      padding: 0.4rem 0;
    }

    .datum-zelle {
      grid-area: datum;
      color: rgba(0, 32, 73, 0.6);
      font-size: 0.85rem;
    }

    .buchung-zelle {
      grid-area: buchung;
      font-weight: 600;
    }

    .gruppe-zelle {
      grid-area: gruppe;
    }

    td.zahl.ein {
      grid-area: ein;
    }

    td.zahl.aus {
      grid-area: aus;
    }

    .aktionen {
      grid-area: aktionen;
    }

    td.leer {
      display: none;
    }

    tfoot .summen-label {
      padding-left: 0.5rem;
    }
  }
</style>
