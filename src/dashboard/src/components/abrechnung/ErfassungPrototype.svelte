<script lang="ts">
  // PROTOTYPE (wegwerfen): drei Varianten für Erfassung + Summen im Kassenbuch.
  // Frage: Wie lassen sich die drei Eingabekonzepte (Leerzeile, Gutschein-Editor,
  // Verknüpfung) und die Linien-Summen vereinfachen, ohne Features zu verlieren?
  // Nichts wird gespeichert; Zahlen kommen aus dem echten Kassenbuch.
  import { formatCurrency } from '../../utils/formatters';
  import PrototypeSwitcher from '../ui/PrototypeSwitcher.svelte';
  import VorschlagsEingabe from './VorschlagsEingabe.svelte';
  import AlpakaAuswahl from './AlpakaAuswahl.svelte';
  import { artNachBezeichnung, produktVorschlagen } from '../../utils/kassenbuch';
  import type { Produkt } from '../../utils/produkte';

  type Vorschlag = string | { text: string; hinweis?: string };
  let {
    jahr,
    einnahmen,
    ausgaben,
    saldo,
    einnahmeVorschlaege,
    ausgabeVorschlaege,
    kunden,
    kategorien,
    alpakas,
    produkte,
  }: {
    jahr: number;
    einnahmen: number;
    ausgaben: number;
    saldo: number;
    einnahmeVorschlaege: Vorschlag[];
    ausgabeVorschlaege: Vorschlag[];
    kunden: Vorschlag[];
    kategorien: Vorschlag[];
    alpakas: { id: string; name: string }[] | null;
    produkte: Produkt[] | null;
  } = $props();

  const VARIANTEN = [
    { key: 'A', name: 'Ein Formular, Art als Chips' },
    { key: 'B', name: 'Betrag zuerst, Bottom-Sheet' },
  ];

  const lese = () => new URLSearchParams(window.location.search).get('variant') ?? 'A';
  let variante = $state(lese());
  $effect(() => {
    const h = () => (variante = lese());
    window.addEventListener('popstate', h);
    return () => window.removeEventListener('popstate', h);
  });

  type Art = 'einnahme' | 'ausgabe' | 'gutschein' | 'bareinlage' | 'barentnahme';
  const ARTEN: { key: Art; label: string; vz: '+' | '−' }[] = [
    { key: 'einnahme', label: 'Einnahme', vz: '+' },
    { key: 'ausgabe', label: 'Ausgabe', vz: '−' },
    { key: 'gutschein', label: 'Gutschein', vz: '+' },
    { key: 'bareinlage', label: 'Bareinlage', vz: '+' },
    { key: 'barentnahme', label: 'Barentnahme', vz: '−' },
  ];

  // Gemeinsamer Stub-Zustand, damit beim Umschalten nichts verloren geht.
  let f = $state({
    art: 'einnahme' as Art,
    datum: '21.12.2026',
    bezeichnung: '',
    person: '',
    kategorie: '',
    notiz: '',
    alpakaIds: [] as string[],
    bezahlt: true,
    anzahl: 1,
    einzelpreis: '',
    preisProduktId: null as string | null,
    betrag: '',
    zuordnen: false,
  });
  let sheetOffen = $state(false);
  let mehrOffen = $state(false);
  let letzte = $state('');

  const zahl = (s: string) => Number(s.replace(/\./g, '').replace(',', '.')) || 0;
  const mitMenge = $derived(f.art === 'einnahme');
  const summe = $derived(mitMenge ? f.anzahl * zahl(f.einzelpreis) : zahl(f.betrag));
  const ein = $derived(ARTEN.find((a) => a.key === f.art)?.vz === '+');
  const kasse = $derived(f.art === 'bareinlage' || f.art === 'barentnahme');
  const anzeigeText = $derived(f.art === 'gutschein' ? 'Gutschein' : f.bezeichnung);
  const vorschlaege = $derived(ein ? einnahmeVorschlaege : ausgabeVorschlaege);

  // Wie im Kassenbuch: Produktauswahl setzt den Preis, die Bezeichnung
  // „Bareinlage“/„Barentnahme“ schaltet die Art um.
  $effect(() => {
    if (f.art === 'einnahme')
      produktVorschlagen(f as Parameters<typeof produktVorschlagen>[0], produkte ?? []);
  });
  const bezeichnungSetzen = (wert: string) => {
    if (f.art !== 'gutschein') f.art = artNachBezeichnung(f.art, f.bezeichnung, wert);
    f.bezeichnung = wert;
  };
  const artWaehlen = (art: Art) => {
    const kassenText =
      art === 'bareinlage' ? 'Bareinlage' : art === 'barentnahme' ? 'Barentnahme' : '';
    if (kassenText) f.bezeichnung = kassenText;
    else if (kasse) f.bezeichnung = '';
    f.art = art;
  };
  const leeren = () => {
    f.bezeichnung = '';
    f.einzelpreis = '';
    f.betrag = '';
    f.anzahl = 1;
    f.preisProduktId = null;
  };

  const speichern = () => {
    letzte = `Stub: ${ein ? '+' : '−'}${formatCurrency(summe)} · ${anzeigeText || 'ohne Text'}`;
    leeren();
    sheetOffen = false;
  };
  const enter = (e: KeyboardEvent) => {
    if (e.key === 'Enter') {
      e.preventDefault();
      speichern();
    }
  };
</script>

{#snippet stepper()}
  <div class="stepper">
    <button
      type="button"
      onclick={() => (f.anzahl = Math.max(1, f.anzahl - 1))}
      aria-label="weniger"
    >
      −
    </button>
    <span>{f.anzahl}</span>
    <button type="button" onclick={() => (f.anzahl += 1)} aria-label="mehr">+</button>
  </div>
{/snippet}

{#snippet bezeichnungFeld(placeholder: string)}
  <VorschlagsEingabe
    bind:wert={() => f.bezeichnung, bezeichnungSetzen}
    {vorschlaege}
    {placeholder}
    ariaLabel="Bezeichnung"
  />
{/snippet}

{#snippet personFeld(placeholder: string)}
  {#if f.art === 'ausgabe'}
    <VorschlagsEingabe
      bind:wert={f.kategorie}
      vorschlaege={kategorien}
      placeholder="Kategorie"
      ariaLabel="Kategorie"
    />
  {:else if !kasse}
    <VorschlagsEingabe
      klein
      bind:wert={f.person}
      vorschlaege={kunden}
      {placeholder}
      ariaLabel="Käufer"
    />
  {/if}
{/snippet}

{#snippet details()}
  {#if f.art === 'ausgabe'}
    <AlpakaAuswahl
      bind:wert={f.alpakaIds}
      alpakas={alpakas ?? []}
      placeholder="Alpaka (optional)"
      ariaLabel="Alpakas, Mehrfachauswahl für Ereignisse"
    />
  {/if}
  {#if f.art === 'ausgabe' || kasse}
    <input placeholder="Notiz (optional)" bind:value={f.notiz} />
  {/if}
  {#if f.art === 'einnahme'}
    <label class="check"><input type="checkbox" bind:checked={f.bezahlt} /> bezahlt</label>
  {/if}
  {#if kasse}
    <select bind:value={f.person}>
      <option value="">Person auswählen</option>
      <option>Jakob</option>
      <option>Familie</option>
    </select>
  {:else}
    <label class="check">
      <input type="checkbox" bind:checked={f.zuordnen} />
      {f.art === 'ausgabe' ? 'Privat bezahlt / Bareinlage zuordnen' : 'Barentnahme zuordnen'}
    </label>
    {#if f.zuordnen}<div class="platz">(hier die bestehende Zuordnungs-Auswahl)</div>{/if}
  {/if}
{/snippet}

{#snippet speichernZeile()}
  <div class="aktionen">
    <button type="button" class="primaer {ein ? 'ein' : 'aus'}" onclick={speichern}>
      {ein ? '+' : '−'}{formatCurrency(summe)} buchen
    </button>
    <button type="button" class="sekundaer" onclick={leeren}> Leeren </button>
  </div>
  {#if letzte}<p class="stub">{letzte}</p>{/if}
{/snippet}

<section class="proto">
  <p class="hinweis">PROTOTYPE · Variante {variante} · nichts wird gespeichert</p>

  {#if variante === 'A'}
    <!-- A: ein Formular. Die Art (inkl. Gutschein, Bareinlage, Barentnahme) ist EIN Chip-Schalter. -->
    <div class="karte" onkeydown={enter} role="presentation">
      <div class="chips" role="group" aria-label="Art">
        {#each ARTEN as a (a.key)}
          <button
            type="button"
            class="chip {a.vz === '+' ? 'ein' : 'aus'}"
            class:aktiv={f.art === a.key}
            onclick={() => artWaehlen(a.key)}
          >
            {a.vz}
            {a.label}
          </button>
        {/each}
      </div>
      {#if f.art !== 'gutschein'}{@render bezeichnungFeld('Neue Buchung …')}{/if}
      <div class="zeile">
        {#if mitMenge}
          {@render stepper()}<span class="mal">×</span>
          <input class="zahl" inputmode="decimal" placeholder="0,00" bind:value={f.einzelpreis} />
        {:else}
          <input
            class="zahl breit"
            inputmode="decimal"
            placeholder="Betrag 0,00"
            bind:value={f.betrag}
          />
        {/if}
        <input class="datum" bind:value={f.datum} aria-label="Datum" />
      </div>
      {#if f.art === 'einnahme' || f.art === 'gutschein'}
        <input
          placeholder={f.art === 'gutschein' ? 'Verkauft an' : 'Käufer (optional)'}
          bind:value={f.person}
        />
      {:else if f.art === 'ausgabe'}
        <input placeholder="Kategorie" bind:value={f.kategorie} />
      {/if}
      <button type="button" class="mehr" onclick={() => (mehrOffen = !mehrOffen)}>
        {mehrOffen ? '▾' : '▸'} Mehr (Alpaka, Zuordnung, bezahlt)
      </button>
      {#if mehrOffen}<div class="stapel">{@render details()}</div>{/if}
      {@render speichernZeile()}
    </div>

    <div class="summen-a">
      <div><span>Eingänge {jahr}</span><b class="ein">+{formatCurrency(einnahmen)}</b></div>
      <div><span>Ausgänge {jahr}</span><b class="aus">−{formatCurrency(ausgaben)}</b></div>
      <div class="saldo"><span>Saldo</span><b>{formatCurrency(saldo)}</b></div>
    </div>
  {:else if variante === 'B'}
    <!-- B: Summen als ruhige Kopfkarte, Erfassung als Bottom-Sheet, Betrag zuerst. -->
    <div class="saldo-karte">
      <span>Saldo {jahr}</span>
      <b>{formatCurrency(saldo)}</b>
      <small>
        <span class="ein">+{formatCurrency(einnahmen)}</span> ein ·
        <span class="aus">−{formatCurrency(ausgaben)}</span> aus
      </small>
    </div>
    {#if letzte}<p class="stub">{letzte}</p>{/if}
    <button type="button" class="fab" onclick={() => (sheetOffen = true)}>+ Buchung</button>

    {#if sheetOffen}
      <div class="schleier" onclick={() => (sheetOffen = false)} role="presentation"></div>
      <div class="sheet" onkeydown={enter} role="presentation">
        <div class="sheet-kopf">
          <div class="wechsel" role="group" aria-label="Richtung">
            <button type="button" class:aktiv={ein} onclick={() => artWaehlen('einnahme')}>
              +
            </button>
            <button type="button" class:aktiv={!ein} onclick={() => artWaehlen('ausgabe')}>
              −
            </button>
          </div>
          <button type="button" class="zu" onclick={() => (sheetOffen = false)}>✕</button>
        </div>
        <div class="betrag-gross {ein ? 'ein' : 'aus'}">
          {ein ? '+' : '−'}
          {#if mitMenge}
            <input inputmode="decimal" placeholder="0,00" bind:value={f.einzelpreis} />
            <small>× {f.anzahl}</small>
          {:else}
            <input inputmode="decimal" placeholder="0,00" bind:value={f.betrag} />
          {/if}
          <span>€</span>
        </div>
        {#if mitMenge}{@render stepper()}{/if}
        <div class="chips klein" role="group" aria-label="Schnellauswahl">
          {#each ARTEN.filter((a) => a.vz === (ein ? '+' : '−')) as a (a.key)}
            <button
              type="button"
              class="chip"
              class:aktiv={f.art === a.key}
              onclick={() => artWaehlen(a.key)}
            >
              {a.label}
            </button>
          {/each}
        </div>
        {#if f.art !== 'gutschein'}{@render bezeichnungFeld('Wofür? (z. B. Führung)')}{/if}
        <div class="zeile">
          <input class="datum" bind:value={f.datum} aria-label="Datum" />
          {@render personFeld(f.art === 'gutschein' ? 'Verkauft an' : 'Käufer')}
        </div>
        <button type="button" class="mehr" onclick={() => (mehrOffen = !mehrOffen)}>
          {mehrOffen ? '▾' : '▸'} Mehr
        </button>
        {#if mehrOffen}<div class="stapel">{@render details()}</div>{/if}
        {@render speichernZeile()}
      </div>
    {/if}
  {/if}
</section>

<PrototypeSwitcher varianten={VARIANTEN} aktuell={variante} />

<style>
  .proto {
    margin: 1rem 0 5rem;
    color: var(--taubenblau);
  }
  .hinweis {
    font-size: 0.75rem;
    opacity: 0.6;
    margin: 0 0 0.5rem;
  }
  .stub {
    font-size: 0.85rem;
    color: var(--weidegruen);
  }
  .ein {
    color: var(--weidegruen);
  }
  .aus {
    color: var(--backstein);
  }
  input,
  select {
    font: inherit;
    padding: 0.6rem 0.75rem;
    border: 1px solid rgb(var(--tinte) / 0.18);
    border-radius: 0.6rem;
    background: var(--weiss);
    color: inherit;
    min-width: 0;
    width: 100%;
    box-sizing: border-box;
  }
  .karte,
  .sheet {
    display: flex;
    flex-direction: column;
    gap: 0.6rem;
  }
  .karte {
    background: rgb(var(--tinte) / 0.05);
    border-radius: 1rem;
    padding: 0.9rem;
  }
  .zeile {
    display: flex;
    gap: 0.5rem;
    align-items: center;
  }
  .zeile .zahl {
    text-align: right;
  }
  .breit {
    flex: 1;
  }
  .datum {
    width: 7.5rem;
    flex: none;
  }
  .mal {
    opacity: 0.6;
  }
  .stapel {
    display: flex;
    flex-direction: column;
    gap: 0.5rem;
  }
  .platz {
    font-size: 0.85rem;
    opacity: 0.6;
    padding: 0.5rem;
    border: 1px dashed rgb(var(--tinte) / 0.3);
    border-radius: 0.5rem;
  }
  .check {
    display: flex;
    gap: 0.5rem;
    align-items: center;
    font-size: 0.95rem;
  }
  .check input {
    width: auto;
  }
  .mehr {
    background: none;
    border: none;
    text-align: left;
    color: inherit;
    font: inherit;
    opacity: 0.75;
    padding: 0.2rem 0;
    cursor: pointer;
  }
  .chips {
    display: flex;
    gap: 0.4rem;
    overflow-x: auto;
    padding-bottom: 0.1rem;
  }
  .chip {
    flex: none;
    padding: 0.45rem 0.8rem;
    border-radius: 999px;
    border: 1px solid rgb(var(--tinte) / 0.2);
    background: var(--weiss);
    font: inherit;
    font-size: 0.9rem;
    color: var(--taubenblau);
    cursor: pointer;
  }
  .chip.ein.aktiv {
    background: var(--weidegruen);
    color: #fff;
    border-color: transparent;
  }
  .chip.aus.aktiv {
    background: var(--backstein);
    color: #fff;
    border-color: transparent;
  }
  .chips.klein .chip.aktiv {
    background: var(--taubenblau);
    color: var(--auf-akzent);
  }
  .stepper {
    display: inline-flex;
    align-items: center;
    background: var(--weiss);
    border: 1px solid rgb(var(--tinte) / 0.18);
    border-radius: 0.6rem;
    flex: none;
  }
  .stepper button {
    background: none;
    border: none;
    font-size: 1.2rem;
    padding: 0.4rem 0.8rem;
    color: inherit;
    cursor: pointer;
  }
  .stepper span {
    min-width: 1.5rem;
    text-align: center;
  }
  .aktionen {
    display: flex;
    gap: 0.5rem;
  }
  .primaer {
    flex: 1;
    padding: 0.8rem;
    border: none;
    border-radius: 0.7rem;
    color: #fff;
    font: 700 1rem inherit;
    font-family: inherit;
    cursor: pointer;
  }
  .primaer.ein {
    background: var(--weidegruen);
  }
  .primaer.aus {
    background: var(--backstein);
  }
  .sekundaer {
    background: none;
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.7rem;
    padding: 0 1rem;
    color: inherit;
    font: inherit;
    cursor: pointer;
  }

  /* A: Summen ohne Linien */
  .summen-a {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 0.2rem 1rem;
    margin-top: 1.25rem;
    padding: 0 0.4rem;
  }
  .summen-a div {
    display: flex;
    flex-direction: column;
  }
  .summen-a span {
    font-size: 0.8rem;
    opacity: 0.7;
  }
  .summen-a b {
    font-size: 1.25rem;
  }
  .summen-a .saldo {
    grid-column: 1 / -1;
    margin-top: 0.5rem;
  }
  .summen-a .saldo b {
    font-size: 1.9rem;
  }

  /* B */
  .saldo-karte {
    display: flex;
    flex-direction: column;
    align-items: center;
    padding: 1.5rem 1rem;
    background: rgb(var(--tinte) / 0.05);
    border-radius: 1.2rem;
  }
  .saldo-karte b {
    font-size: 2.4rem;
  }
  .saldo-karte small {
    font-size: 0.9rem;
  }
  .fab {
    position: fixed;
    right: 1rem;
    bottom: 4.2rem;
    z-index: 900;
    padding: 0.9rem 1.3rem;
    border: none;
    border-radius: 999px;
    background: var(--taubenblau);
    color: var(--auf-akzent);
    font: 700 1rem inherit;
    font-family: inherit;
    box-shadow: 0 4px 14px rgb(0 0 0 / 0.3);
    cursor: pointer;
  }
  .schleier {
    position: fixed;
    inset: 0;
    background: rgb(0 0 0 / 0.4);
    z-index: 950;
  }
  .sheet {
    position: fixed;
    left: 0;
    right: 0;
    bottom: 0;
    z-index: 960;
    background: var(--schurwolle);
    border-radius: 1.3rem 1.3rem 0 0;
    padding: 1rem 1rem 4.5rem;
    max-height: 90vh;
    overflow-y: auto;
  }
  .sheet-kopf {
    display: flex;
    justify-content: space-between;
  }
  .wechsel {
    display: inline-flex;
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.6rem;
    overflow: hidden;
  }
  .wechsel button {
    padding: 0.4rem 1.2rem;
    border: none;
    background: var(--weiss);
    font-size: 1.2rem;
    cursor: pointer;
    color: inherit;
  }
  .wechsel button.aktiv:first-child {
    background: var(--weidegruen);
    color: #fff;
  }
  .wechsel button.aktiv:last-child {
    background: var(--backstein);
    color: #fff;
  }
  .zu {
    background: none;
    border: none;
    font-size: 1.3rem;
    color: inherit;
    cursor: pointer;
  }
  .betrag-gross {
    display: flex;
    align-items: baseline;
    justify-content: center;
    gap: 0.3rem;
    font-size: 2.6rem;
    font-weight: 700;
  }
  .betrag-gross input {
    font-size: 2.6rem;
    font-weight: 700;
    border: none;
    background: none;
    width: 10rem;
    text-align: center;
    color: inherit;
    padding: 0;
  }
  .betrag-gross small {
    font-size: 1.2rem;
    opacity: 0.7;
  }
  .sheet .stepper {
    align-self: center;
  }
</style>
