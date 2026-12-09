<script lang="ts">
  // Editierbare Eingabetabelle: alle Buchungen eines Jahres mit getrennten
  // Ein-/Aus-Spalten und Summenzeile. Die Zeile ist die Eingabe: Bearbeiten
  // passiert direkt in den Zellen, "+ Einnahme/+ Ausgabe" fügt oben eine neue
  // Zeile ein; Enter speichert, Escape bricht ab. Die verknüpften Quellen
  // (verkaufte Gutscheine, Alpaka-Ereignisse mit Kosten) erscheinen
  // schreibgeschützt mit Herkunfts-Badge.
  import { formatCurrency, formatDate } from '../../utils/formatters';
  import {
    ausgabenSumme,
    einnahmenSumme,
    type AbrechnungBuchung,
    type AbrechnungEintrag,
  } from '../../utils/abrechnung';
  import { Check, Pencil, Plus, Trash2, X } from '@lucide/svelte';

  let {
    jahr,
    eintraege,
    alpakas,
    onSpeichern,
    onLoeschen,
    onGutscheinSpeichern,
    onEreignisSpeichern,
  }: {
    jahr: number;
    eintraege: AbrechnungEintrag[];
    alpakas: { id: string; name: string }[] | null;
    onSpeichern: (buchung: AbrechnungBuchung, id?: string) => Promise<string | null>;
    onLoeschen: (id: string) => Promise<string | null>;
    onGutscheinSpeichern: (gutschein: {
      datum: string;
      betrag: number;
      verkauftAn: string;
    }) => Promise<string | null>;
    onEreignisSpeichern: (ereignis: {
      datum: string;
      eventTyp: string;
      notiz: string;
      alpakaId: string;
      betrag: number;
    }) => Promise<string | null>;
  } = $props();

  type Modus = 'buchung' | 'gutschein' | 'ereignis';

  type Entwurf = {
    art: 'einnahme' | 'ausgabe';
    datum: string;
    bezeichnung: string;
    kategorie: string;
    person: string;
    notiz: string;
    alpakaId: string;
    anzahl: string;
    einzelpreis: string;
    betrag: string;
    bezahlt: boolean;
  };

  const leererEntwurf = (art: 'einnahme' | 'ausgabe'): Entwurf => ({
    art,
    datum: '',
    bezeichnung: '',
    kategorie: '',
    person: '',
    notiz: '',
    alpakaId: '',
    anzahl: '1',
    einzelpreis: '',
    betrag: '',
    bezahlt: true,
  });

  const entwurfVon = (eintrag: AbrechnungEintrag): Entwurf => ({
    art: eintrag.art,
    datum: eintrag.datum,
    bezeichnung: eintrag.bezeichnung,
    kategorie: eintrag.kategorie ?? '',
    person: eintrag.person ?? '',
    notiz: '',
    alpakaId: '',
    anzahl: String(eintrag.anzahl),
    einzelpreis: String(eintrag.einzelpreis),
    betrag: String(eintrag.betrag),
    bezahlt: eintrag.bezahlt,
  });

  let neuOffen = $state(false);
  let neuerModus = $state<'buchung' | 'gutschein' | 'ereignis'>('buchung');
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
    neuerModus = 'buchung';
    bearbeiteId = null;
    formFehler = '';
    neuOffen = true;
  };

  /** Neue Gutschein-Zeile: fixe Bezeichnung, speichert in die Gutscheine-Tabelle. */
  const startNeuGutschein = () => {
    const entwurf = leererEntwurf('einnahme');
    entwurf.bezeichnung = 'Gutschein';
    neuerEntwurf = entwurf;
    neuerModus = 'gutschein';
    bearbeiteId = null;
    formFehler = '';
    neuOffen = true;
  };

  /** Neue Ereignis-Zeile: speichert ein Alpaka-Ereignis mit Kosten. */
  const startNeuEreignis = () => {
    neuerEntwurf = leererEntwurf('ausgabe');
    neuerModus = 'ereignis';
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
    neuerModus = 'buchung';
    bearbeiteId = null;
    formFehler = '';
  };

  const toZahl = (wert: string): number => {
    const zahl = Number(String(wert).replace(',', '.'));
    return Number.isFinite(zahl) ? zahl : 0;
  };

  const vorschauBetrag = (entwurf: Entwurf): string => {
    if (entwurf.art === 'einnahme') {
      const betrag = toZahl(entwurf.anzahl) * toZahl(entwurf.einzelpreis);
      return betrag > 0 ? formatCurrency(Math.round(betrag * 100) / 100) : '';
    }
    return toZahl(entwurf.betrag) > 0 ? formatCurrency(toZahl(entwurf.betrag)) : '';
  };

  const validiere = (entwurf: Entwurf, modus: Modus): string | null => {
    if (!entwurf.datum) return 'Bitte ein Datum angeben.';
    if (modus === 'gutschein') {
      if (!entwurf.person.trim()) return 'Bitte den Käufer angeben.';
      if (toZahl(entwurf.betrag) <= 0) return 'Der Betrag muss größer als 0 sein.';
      return null;
    }
    if (modus === 'ereignis') {
      if (!entwurf.bezeichnung.trim()) return 'Bitte den Ereignistyp angeben.';
      if (!entwurf.alpakaId) return 'Bitte ein Alpaka auswählen.';
      if (toZahl(entwurf.betrag) <= 0) return 'Bitte Kosten größer als 0 angeben.';
      return null;
    }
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
    const modus: Modus = id ? 'buchung' : neuerModus;
    const fehler = validiere(entwurf, modus);
    if (fehler) {
      formFehler = fehler;
      return;
    }

    senden = true;
    let error: string | null;
    if (modus === 'gutschein') {
      error = await onGutscheinSpeichern({
        datum: entwurf.datum,
        betrag: toZahl(entwurf.betrag),
        verkauftAn: entwurf.person.trim(),
      });
    } else if (modus === 'ereignis') {
      error = await onEreignisSpeichern({
        datum: entwurf.datum,
        eventTyp: entwurf.bezeichnung.trim(),
        notiz: entwurf.notiz.trim(),
        alpakaId: entwurf.alpakaId,
        betrag: toZahl(entwurf.betrag),
      });
    } else {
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
              bezahlt: entwurf.bezahlt,
            }
          : {
              art: 'ausgabe',
              datum: entwurf.datum,
              bezeichnung: entwurf.bezeichnung.trim(),
              kategorie: entwurf.kategorie.trim(),
              betrag: toZahl(entwurf.betrag),
            };
      error = await onSpeichern(buchung, id);
    }

    senden = false;
    if (error) {
      formFehler = error;
      return;
    }
    abbrechen();
  }

  /** Enter speichert die Zeile, Escape bricht ab. */
  const onZeileKeydown = (event: KeyboardEvent, entwurf: Entwurf, id?: string) => {
    if (event.key === 'Enter' && !senden) {
      event.preventDefault();
      entwurfSpeichern(entwurf, id);
    } else if (event.key === 'Escape') {
      event.preventDefault();
      abbrechen();
    }
  };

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

  /** Einmalige Bezeichnungen der bestehenden Einträge, nach Buchungsart, für die Vorschläge des Bezeichnungs-Dropdowns. */
  const bezeichnungsVorschlaege = (art: AbrechnungEintrag['art']): string[] =>
    [
      ...new Set(
        eintraege.filter((eintrag) => eintrag.art === art).map((eintrag) => eintrag.bezeichnung),
      ),
    ].sort((x, y) => x.localeCompare(y, 'de'));

  /** Feste Ausgaben-Kategorien plus bereits verwendete eigene. */
  const kategorieVorschlaege = $derived.by(() => {
    const feste = ['Futter', 'Tierarzt', 'Produkte', 'Utensilien', 'Weiteres'];
    const eigene = new Set(
      eintraege
        .filter((eintrag) => eintrag.art === 'ausgabe' && eintrag.kategorie)
        .map((eintrag) => eintrag.kategorie as string),
    );
    return [
      ...feste,
      ...[...eigene]
        .filter((kategorie) => !feste.includes(kategorie))
        .sort((x, y) => x.localeCompare(y, 'de')),
    ];
  });

  /** Bestehende Kunden aus Einnahmen-Zeilen (inkl. Gutschein-Käufern). */
  const kundenVorschlaege = $derived.by(() => {
    const kunden = new Set(
      eintraege
        .filter((eintrag) => eintrag.art === 'einnahme' && eintrag.person)
        .map((eintrag) => eintrag.person as string),
    );
    return [...kunden].sort((x, y) => x.localeCompare(y, 'de'));
  });

  /** Ereignistypen aus den verknüpften Ereignis-Zeilen, für die Schnellerfassung. */
  const ereignisTypVorschlaege = $derived.by(() => {
    const typen = new Set(
      eintraege
        .filter((eintrag) => eintrag.quelle === 'ereignis' && eintrag.kategorie)
        .map((eintrag) => eintrag.kategorie as string),
    );
    return [...typen].sort((x, y) => x.localeCompare(y, 'de'));
  });
</script>

{#snippet editorZellen(entwurf: Entwurf, modus: Modus, id?: string)}
  <td class="cell-datum">
    <input
      type="date"
      bind:value={entwurf.datum}
      aria-label="Datum"
      onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
    />
  </td>
  <td class="cell-buchung">
    {#if modus === 'gutschein'}
      <span class="fix-bezeichnung">Gutschein</span>
      <input
        type="text"
        class="eingabe-klein"
        bind:value={entwurf.person}
        placeholder="Verkauft an"
        aria-label="Verkauft an"
        list="vorschlaege-person"
        onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
      />
    {:else if modus === 'ereignis'}
      <input
        type="text"
        bind:value={entwurf.bezeichnung}
        placeholder="Ereignistyp, z. B. Tierarzt"
        aria-label="Ereignistyp"
        list="vorschlaege-ereignistyp"
        onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
      />
      <input
        type="text"
        class="eingabe-klein"
        bind:value={entwurf.notiz}
        placeholder="Notiz (optional)"
        aria-label="Notiz"
        onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
      />
    {:else}
      <input
        type="text"
        bind:value={entwurf.bezeichnung}
        placeholder="Bezeichnung"
        aria-label="Bezeichnung"
        list={entwurf.art === 'einnahme' ? 'vorschlaege-einnahme' : 'vorschlaege-ausgabe'}
        onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
      />
      {#if entwurf.art === 'einnahme'}
        <input
          type="text"
          class="eingabe-klein"
          bind:value={entwurf.person}
          placeholder="Käufer (optional)"
          aria-label="Käufer"
          list="vorschlaege-person"
          onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
        />
      {/if}
    {/if}
  </td>
  <td class="cell-gruppe">
    {#if modus === 'gutschein'}
      <span class="leer-zelle" aria-hidden="true">—</span>
    {:else if modus === 'ereignis'}
      <select
        bind:value={entwurf.alpakaId}
        aria-label="Alpaka"
        disabled={alpakas === null}
        onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
      >
        <option value="">{alpakas === null ? 'Alpakas laden…' : 'Alpaka wählen'}</option>
        {#each alpakas ?? [] as alpaka (alpaka.id)}
          <option value={alpaka.id}>{alpaka.name}</option>
        {/each}
      </select>
    {:else if entwurf.art === 'einnahme'}
      <label class="checkbox klein">
        <input type="checkbox" bind:checked={entwurf.bezahlt} />
        <span>bezahlt</span>
      </label>
    {:else}
      <input
        type="text"
        bind:value={entwurf.kategorie}
        placeholder="Kategorie"
        aria-label="Kategorie"
        list="vorschlaege-kategorie"
        onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
      />
    {/if}
  </td>
  <td class="cell-ein">
    {#if modus === 'gutschein'}
      <input
        type="text"
        inputmode="decimal"
        bind:value={entwurf.betrag}
        placeholder="0,00"
        aria-label="Betrag in Euro"
        onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
      />
    {:else if entwurf.art === 'einnahme' && modus === 'buchung'}
      <div class="betrag-editor">
        <div class="stepper">
          <button
            type="button"
            class="stepper-knopf"
            aria-label="Anzahl verringern (Minimum 1)"
            onclick={() => (entwurf.anzahl = String(Math.max(1, toZahl(entwurf.anzahl) - 1)))}
          >
            −
          </button>
          <input
            type="text"
            inputmode="decimal"
            class="eingabe-stueck"
            bind:value={entwurf.anzahl}
            aria-label="Anzahl"
            onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
          />
          <button
            type="button"
            class="stepper-knopf"
            aria-label="Anzahl erhöhen"
            onclick={() => (entwurf.anzahl = String(toZahl(entwurf.anzahl) + 1))}
          >
            +
          </button>
        </div>
        <span aria-hidden="true">×</span>
        <input
          type="text"
          inputmode="decimal"
          class="eingabe-zahl"
          bind:value={entwurf.einzelpreis}
          aria-label="Einzelpreis in Euro"
          onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
        />
      </div>
      <span class="betrag-vorschau">{vorschauBetrag(entwurf)}</span>
    {:else}
      <span class="leer-zelle" aria-hidden="true">—</span>
    {/if}
  </td>
  <td class="cell-aus">
    {#if entwurf.art === 'ausgabe' && (modus === 'buchung' || modus === 'ereignis')}
      <input
        type="text"
        inputmode="decimal"
        bind:value={entwurf.betrag}
        placeholder="0,00"
        aria-label="Betrag in Euro"
        onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
      />
    {:else}
      <span class="leer-zelle" aria-hidden="true">—</span>
    {/if}
  </td>
  <td class="aktionen">
    <button
      type="button"
      class="icon-button"
      aria-label={id ? 'Änderungen speichern' : 'Buchung speichern'}
      disabled={senden}
      onclick={() => entwurfSpeichern(entwurf, id)}
    >
      <Check />
    </button>
    <button type="button" class="icon-button" aria-label="Abbrechen" onclick={abbrechen}>
      <X />
    </button>
  </td>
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
        <th class="aktionen-th">
          <span class="visually-hidden">Aktionen</span>
        </th>
      </tr>
    </thead>
    <tbody>
      <tr class="neu-zeile">
        <td colspan="6">
          <div class="neu-leiste">
            <span class="hinweis">Neue Zeile:</span>
            <button type="button" class="chip" onclick={() => startNeu('einnahme')}>
              <Plus /> Einnahme
            </button>
            <button type="button" class="chip" onclick={() => startNeu('ausgabe')}>
              <Plus /> Ausgabe
            </button>
            <button type="button" class="chip" onclick={startNeuGutschein}>
              <Plus /> Gutschein
            </button>
            <button type="button" class="chip" onclick={startNeuEreignis}>
              <Plus /> Ereignis
            </button>
          </div>
        </td>
      </tr>

      {#if neuOffen}
        <tr class="edit-zeile">
          {@render editorZellen(neuerEntwurf, neuerModus)}
        </tr>
        {#if formFehler}
          <tr class="fehler-zeile">
            <td colspan="6">{formFehler}</td>
          </tr>
        {/if}
      {/if}

      {#each eintraege as eintrag (eintrag.id)}
        {#if bearbeiteId === eintrag.id}
          <tr class="edit-zeile">
            {@render editorZellen(bearbeitungsEntwurf, 'buchung', eintrag.id)}
          </tr>
          {#if formFehler}
            <tr class="fehler-zeile">
              <td colspan="6">{formFehler}</td>
            </tr>
          {/if}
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
              {eintrag.kategorie ?? '—'}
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

<datalist id="vorschlaege-einnahme">
  {#each bezeichnungsVorschlaege('einnahme') as vorschlag (vorschlag)}
    <option value={vorschlag}></option>
  {/each}
</datalist>
<datalist id="vorschlaege-ausgabe">
  {#each bezeichnungsVorschlaege('ausgabe') as vorschlag (vorschlag)}
    <option value={vorschlag}></option>
  {/each}
</datalist>
<datalist id="vorschlaege-kategorie">
  {#each kategorieVorschlaege as vorschlag (vorschlag)}
    <option value={vorschlag}></option>
  {/each}
</datalist>
<datalist id="vorschlaege-person">
  {#each kundenVorschlaege as vorschlag (vorschlag)}
    <option value={vorschlag}></option>
  {/each}
</datalist>
<datalist id="vorschlaege-ereignistyp">
  {#each ereignisTypVorschlaege as vorschlag (vorschlag)}
    <option value={vorschlag}></option>
  {/each}
</datalist>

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

  /* Fixes Layout, damit die Editor-Eingaben nicht über die Spalten hinauslaufen. */
  .buchungen {
    table-layout: fixed;
  }

  .buchungen th:nth-child(1) {
    width: 13%;
  }

  .buchungen th:nth-child(2) {
    width: 24%;
  }

  .buchungen th:nth-child(3) {
    width: 17%;
  }

  .buchungen th:nth-child(4) {
    width: 21%;
  }

  .buchungen th:nth-child(5) {
    width: 16%;
  }

  .buchungen th:nth-child(6) {
    width: 9%;
  }

  .buchungen td {
    overflow-wrap: break-word;
  }

  .datum-zelle {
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

  /* In-place-Editor: die Zellen sind die Eingabefelder. */
  .edit-zeile td {
    background: var(--schurwolle);
    padding: 0.35rem 0.3rem;
    vertical-align: top;
  }

  .edit-zeile input:not([type='checkbox']) {
    width: 100%;
    padding: 0.35rem 0.45rem;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.4rem;
    font-family: inherit;
    font-size: 0.95rem;
    background: #fff;
    color: var(--taubenblau);
  }

  .edit-zeile input:focus {
    outline: 2px solid var(--taubenblau);
    outline-offset: 1px;
  }

  .eingabe-klein {
    margin-top: 0.3rem;
    font-size: 0.85rem !important;
  }

  .checkbox {
    display: inline-flex;
    align-items: center;
    gap: 0.3rem;
    margin-top: 0.3rem;
    font-size: 0.85rem;
    font-weight: 600;
    white-space: nowrap;
  }

  .betrag-editor {
    display: flex;
    align-items: center;
    gap: 0.25rem;
    justify-content: flex-end;
  }

  .eingabe-zahl {
    width: 4.5rem !important;
    text-align: right;
  }

  .stepper {
    display: inline-flex;
    align-items: stretch;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.4rem;
    background: #fff;
    overflow: hidden;
  }

  .stepper-knopf {
    background: var(--schurwolle);
    border: none;
    width: 1.5rem;
    font-size: 1rem;
    font-weight: 700;
    color: var(--taubenblau);
    cursor: pointer;
    padding: 0;
    line-height: 1;
    font-family: inherit;
  }

  .stepper-knopf:hover {
    background: rgba(0, 32, 73, 0.08);
  }

  .edit-zeile .eingabe-stueck {
    width: 2rem;
    text-align: center;
    border: none !important;
    border-radius: 0 !important;
  }

  .eingabe-stueck:focus {
    outline-offset: -2px;
  }

  .betrag-vorschau {
    display: block;
    margin-top: 0.25rem;
    font-size: 0.85rem;
    font-weight: 700;
    color: var(--weidegruen);
    text-align: right;
    white-space: nowrap;
  }

  .leer-zelle {
    color: rgba(0, 32, 73, 0.4);
  }

  .fix-bezeichnung {
    display: block;
    padding: 0.4rem 0;
    font-weight: 600;
    color: var(--taubenblau);
  }

  .edit-zeile select:disabled {
    background: var(--schurwolle);
  }

  .fehler-zeile td {
    background: rgba(176, 0, 32, 0.08);
    color: #b00020;
    font-weight: 600;
    font-size: 0.9rem;
  }

  .visually-hidden {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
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
    .edit-zeile td,
    .fehler-zeile td {
      padding: 0.35rem 0.5rem;
    }

    .buchungen tbody tr:not(.neu-zeile):not(.edit-zeile):not(.fehler-zeile) {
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

    .betrag-editor {
      justify-content: flex-start;
    }

    .eingabe-zahl {
      width: 6rem !important;
    }

    .edit-zeile .eingabe-stueck {
      width: 2.5rem;
    }

    .betrag-vorschau {
      text-align: left;
    }

    tfoot .summen-label {
      padding-left: 0.5rem;
    }
  }
</style>
