<script lang="ts">
  import { onMount, tick } from 'svelte';
  import {
    ArrowLeft,
    ChevronLeft,
    ChevronRight,
    ExternalLink,
    ImagePlus,
    RefreshCw,
    Trash2,
  } from '@lucide/svelte';
  import { apiRequest } from '../../utils/api';
  import { formatTimestamp } from '../../utils/formatters';
  import { foto, type Stand } from '../../utils/redaktion';
  import {
    bildUrl,
    endpoint,
    markdownUebernehmen,
    type Bild,
    type Seite,
  } from '../../utils/seiten';
  import MarkdownEditor from './MarkdownEditor.svelte';
  import { marked } from 'marked';

  const namen: Record<string, string> = {
    'alpaka-wanderungen': 'Alpaka-Wanderungen',
    produkte: 'Produkte',
    wollverarbeitung: 'Workshops',
  };
  let liste = $state<Stand<Seite>[]>([]);
  let stand = $state<Stand<Seite>>();
  let seite = $state<Seite>();
  let index = $state(0);
  let gezogen = -1;
  let galerie = $state<HTMLDivElement>();
  let laedt = $state(true);
  let geaendert = $state(false);
  let vorschau = $state(false);
  let fehler = $state('');
  let info = $state('');
  let slide = $derived(seite?.slides[index]);

  function oeffnen(eintrag?: Stand<Seite>, version?: Seite) {
    if (geaendert && !confirm('Ungespeicherte Eingaben verwerfen?')) return;
    stand = eintrag;
    seite = eintrag && $state.snapshot(version ?? eintrag.inhalt);
    // Alte Entwürfe der Wanderungen tragen die Texte noch strukturiert.
    geaendert =
      !!version || (stand?.id === 'alpaka-wanderungen' && !!seite && markdownUebernehmen(seite));
    index = 0;
    vorschau = false;
    fehler = info = '';
    window.scrollTo(0, 0);
  }

  async function laden(id?: string, hinweis = '') {
    laedt = true;
    fehler = '';
    const res = await apiRequest<Stand<Seite>[]>(endpoint);
    if (res.ok) {
      liste = res.data;
      oeffnen(liste.find((s) => s.id === id));
      info = hinweis;
    } else if (res.kind !== 'aborted') fehler = res.message;
    laedt = false;
  }

  async function speichern(publish: boolean) {
    if (!stand || !seite || laedt) return;
    const { id, basis, version } = stand;
    if (publish && (geaendert || !confirm(`„${namen[id]}“ auf alpakasoelde.at veröffentlichen?`)))
      return;
    laedt = true;
    fehler = info = '';
    const res = await apiRequest(endpoint, {
      method: publish ? 'POST' : 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ id, basis, version, inhalt: publish ? undefined : seite }),
    });
    if (res.ok) {
      geaendert = false;
      await laden(
        id,
        publish
          ? 'An GitHub übermittelt. Die Website wird geprüft und gebaut.'
          : 'Entwurf für euch beide gespeichert.',
      );
    } else {
      if (res.kind !== 'aborted') fehler = res.message;
      laedt = false;
    }
  }

  async function auswahl(i: number) {
    index = i;
    await tick();
    galerie?.children[i]?.scrollIntoView({ block: 'nearest', inline: 'nearest' });
  }

  function verschieben(von: number, nach: number) {
    if (!seite || von === nach || von < 0 || nach < 0 || nach >= seite.slides.length) return;
    const [bild] = seite.slides.splice(von, 1);
    seite.slides.splice(nach, 0, bild);
    geaendert = true;
    void auswahl(nach);
  }

  function entfernen() {
    if (
      !seite ||
      seite.slides.length <= 2 ||
      !confirm(`Bild ${index + 1} aus der Galerie entfernen?`)
    )
      return;
    seite.slides.splice(index, 1);
    geaendert = true;
    void auswahl(Math.min(index, seite.slides.length - 1));
  }

  async function hochladen(input: HTMLInputElement, ziel?: Bild) {
    const datei = input.files?.[0];
    if (!datei || !seite) return;
    laedt = true;
    fehler = info = '';
    try {
      const jpeg = await foto(datei);
      const res = await apiRequest<{ src: string }>(`${endpoint}?upload=1`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ bild: jpeg.split(',')[1] }),
      });
      if (!res.ok) {
        if (res.kind !== 'aborted') fehler = res.message;
        return;
      }
      const bild = { src: res.data.src, alt: '', position: 50 };
      if (ziel) Object.assign(ziel, bild);
      else {
        seite.slides.push(bild);
        await auswahl(seite.slides.length - 1);
      }
      geaendert = true;
    } catch {
      fehler = 'Dieses Foto lässt sich nicht laden. Bitte JPEG, PNG oder WebP wählen.';
    } finally {
      input.value = '';
      laedt = false;
    }
  }
  onMount(() => {
    void laden();
  });
</script>

<svelte:window
  onbeforeunload={(e) => {
    if (geaendert) e.preventDefault();
  }}
/>

{#snippet upload(ziel?: Bild)}
  <label class="upload ghost-button">
    <ImagePlus size={18} />{ziel ? 'Foto ersetzen' : 'Foto hinzufügen'}
    <input
      type="file"
      accept="image/jpeg,image/png,image/webp"
      onchange={(e) => hochladen(e.currentTarget, ziel)}
    />
  </label>
{/snippet}

{#snippet fotoFelder(bild: Bild)}
  <div class="foto">
    <img
      src={bildUrl(bild.src)}
      alt={bild.alt}
      style:object-position={`center ${bild.position}%`}
    />
    <div class="felder">
      {@render upload(bild)}
      <label class="form-field">
        Bildbeschreibung (Alternativtext)<textarea required rows="2" bind:value={bild.alt}
        ></textarea>
      </label>
      <label class="form-field">
        Bildausschnitt · {bild.position} % von oben
        <input type="range" min="0" max="100" bind:value={bild.position} />
      </label>
    </div>
  </div>
{/snippet}

{#snippet inhaltsvorschau(data: Seite)}
  <article class="card">
    <img
      class="breit"
      src={bildUrl(data.hero.src)}
      alt={data.hero.alt}
      style:object-position={`center ${data.hero.position}%`}
    />
    <h2>{data.title}</h2>
    <p>{data.description}</p>
    <h3>{data.heading}</h3>
    {#if data.beschreibung}
      {@html marked.parse(data.beschreibung)}
    {:else}
      {#each data.paragraphs ?? [] as absatz}<p>{absatz}</p>{/each}
    {/if}
    {#each data.details ?? [] as detail}<p><strong>{detail.label}:</strong> {detail.text}</p>{/each}
    {#if data.button}<p><strong>{data.button}</strong></p>{/if}
    <h3>{data.eyebrow}</h3>
    <div class="streifen">
      {#each data.slides as bild}
        <figure>
          <img
            loading="lazy"
            src={bildUrl(bild.src)}
            alt={bild.alt}
            style:object-position={`center ${bild.position}%`}
          />
          <figcaption>
            {bild.label ?? ''}<strong>{bild.title ?? ''}</strong>{bild.text ?? ''}
          </figcaption>
        </figure>
      {/each}
    </div>
    {#if data.tipHeading}<h3>{data.tipHeading}</h3>{/if}
    {#if data.ausflugstipps}
      {@html marked.parse(data.ausflugstipps)}
    {:else}
      {#each data.tips ?? [] as t}<p>
          {t.before} <strong>{t.link}</strong>{t.after.startsWith('.') ? '' : ' '}{t.after}
        </p>{/each}
    {/if}
    {#if data.closing}<img
        class="breit"
        src={bildUrl(data.closing.src)}
        alt={data.closing.alt}
        style:object-position={`center ${data.closing.position}%`}
      />{/if}
  </article>
{/snippet}

<section class="container section">
  {#if !stand || !seite}
    <header>
      <h1>Seiten</h1>
      <button class="ghost-button" disabled={laedt} onclick={() => laden()}>
        <RefreshCw size={16} /> Aktualisieren
      </button>
    </header>
    {#if laedt}<p role="status">Seiten werden geladen …</p>{/if}
    <div class="auswahl">
      {#each liste as s (s.id)}
        <button class="card kachel" disabled={laedt} onclick={() => oeffnen(s)}>
          <img
            src={bildUrl(s.inhalt.hero.src)}
            alt=""
            style:object-position={`center ${s.inhalt.hero.position}%`}
          />
          <span>{namen[s.id]} <ChevronRight size={20} /></span>
          <small>{s.status} · {s.inhalt.slides.length} Galeriebilder</small>
          {#if s.verlauf[0]}<small>
              {s.verlauf[0].von} · {formatTimestamp(s.verlauf[0].am)}
            </small>{/if}
        </button>
      {/each}
    </div>
  {:else}
    <header>
      <button class="ghost-button" disabled={laedt} onclick={() => oeffnen()}>
        <ArrowLeft size={17} /> Seiten
      </button>
      <h1>{namen[stand.id]}</h1>
      <a
        class="link"
        href={`https://alpakasoelde.at/${stand.id}/`}
        target="_blank"
        rel="noreferrer"
      >
        Live ansehen <ExternalLink size={16} />
      </a>
    </header>
    <div class="zeile">
      <span>{geaendert ? 'Ungespeichert' : stand.status}</span>
      <button class="ghost-button" disabled={laedt} onclick={() => (vorschau = !vorschau)}>
        {vorschau ? 'Bearbeiten' : 'Inhaltsvorschau'}
      </button>
    </div>
    {#if info && !geaendert}<p role="status">{info}</p>{/if}
    <form
      oninput={(e) => {
        if (!(e.target instanceof HTMLInputElement && e.target.type === 'file')) geaendert = true;
      }}
      onsubmit={(e) => {
        e.preventDefault();
        void speichern(false);
      }}
    >
      <fieldset disabled={laedt}>
        {#if stand.status === 'Git-Änderung prüfen'}
          <details class="card" open>
            <summary>
              Der Stand auf GitHub hat sich geändert. Bitte vor dem Speichern vergleichen.
            </summary>
            {#if stand.gitStand}
              {@render inhaltsvorschau(stand.gitStand)}
              <button
                type="button"
                class="ghost-button"
                onclick={() => oeffnen(stand, stand?.gitStand ?? undefined)}
              >
                Git-Stand übernehmen
              </button>
            {/if}
            <label><input type="checkbox" required /> Änderungen geprüft</label>
          </details>
        {/if}
        {#if vorschau}
          {@render inhaltsvorschau(seite)}
        {:else}
          <div class="card felder">
            <h2>Titelbereich</h2>
            <label class="form-field">Seitentitel<input required bind:value={seite.title} /></label>
            <label class="form-field">
              Einleitung<textarea rows="3" required bind:value={seite.description}></textarea>
            </label>
            {@render fotoFelder(seite.hero)}
            <label class="form-field">
              Beschreibung für Suchmaschinen<textarea rows="2" required bind:value={seite.seo}
              ></textarea>
            </label>
          </div>
          <div class="card felder">
            <h2>Beschreibung</h2>
            <label class="form-field">
              Überschrift<input required bind:value={seite.heading} />
            </label>
            {#if stand.id === 'alpaka-wanderungen'}
              <div class="form-field">
                <label for="beschreibung-editor" id="beschreibung-editor-label">Text</label>
                <MarkdownEditor
                  id="beschreibung-editor"
                  labelledby="beschreibung-editor-label"
                  value={seite.beschreibung ?? ''}
                  disabled={laedt}
                  onchange={(text) => {
                    if (seite) seite.beschreibung = text;
                    geaendert = true;
                  }}
                />
              </div>
            {:else}
              <label class="form-field">
                Text · eine Zeile pro Absatz
                <textarea
                  rows="7"
                  required
                  bind:value={
                    () => seite?.paragraphs?.join('\n') ?? '',
                    (v) => {
                      if (seite) seite.paragraphs = v.split('\n');
                    }
                  }></textarea>
              </label>
            {/if}
            {#each seite.details ?? [] as detail}
              <div class="paar">
                <label class="form-field">
                  Bezeichnung<input required bind:value={detail.label} />
                </label>
                <label class="form-field">
                  Angabe<textarea rows="2" required bind:value={detail.text}></textarea>
                </label>
              </div>
            {/each}
            {#if seite.button != null}<label class="form-field">
                Buchungsbutton<input required bind:value={seite.button} />
              </label>{/if}
          </div>
          {#if slide}
            <div class="card felder">
              <div class="zeile">
                <h2>Galerie</h2>
                {@render upload()}
              </div>
              <label class="form-field">
                Galerieüberschrift<input required bind:value={seite.eyebrow} />
              </label>
              <div class="streifen" bind:this={galerie}>
                {#each seite.slides as bild, i (bild)}
                  <button
                    type="button"
                    class="mini"
                    aria-pressed={i === index}
                    aria-label={`Bild ${i + 1}: ${bild.title || bild.alt}`}
                    draggable="true"
                    ondragstart={(e) => {
                      gezogen = i;
                      e.dataTransfer?.setData('text/plain', String(i));
                    }}
                    ondragend={() => (gezogen = -1)}
                    ondragover={(e) => e.preventDefault()}
                    ondrop={(e) => {
                      e.preventDefault();
                      verschieben(gezogen, i);
                      gezogen = -1;
                    }}
                    onclick={() => auswahl(i)}
                  >
                    <img
                      draggable="false"
                      loading="lazy"
                      src={bildUrl(bild.src)}
                      alt=""
                      style:object-position={`center ${bild.position}%`}
                    />
                    <span>{i + 1}</span>
                  </button>
                {/each}
              </div>
              <div class="zeile">
                <strong>Bild {index + 1} von {seite.slides.length}</strong>
                <div class="aktionen">
                  <button
                    type="button"
                    class="ghost-button"
                    aria-label="Bild nach vorne verschieben"
                    disabled={index === 0}
                    onclick={() => verschieben(index, index - 1)}
                  >
                    <ChevronLeft size={19} />
                  </button>
                  <button
                    type="button"
                    class="ghost-button"
                    aria-label="Bild nach hinten verschieben"
                    disabled={index === seite.slides.length - 1}
                    onclick={() => verschieben(index, index + 1)}
                  >
                    <ChevronRight size={19} />
                  </button>
                  <button
                    type="button"
                    class="ghost-button"
                    disabled={seite.slides.length <= 2}
                    onclick={entfernen}
                  >
                    <Trash2 size={16} /> Entfernen
                  </button>
                </div>
              </div>
              {@render fotoFelder(slide)}
              {#if stand.id === 'produkte'}
                <label class="form-field">
                  Kategorie<input required bind:value={slide.label} />
                </label>
              {/if}
              <label class="form-field">
                Bildtitel<input required={stand.id === 'produkte'} bind:value={slide.title} />
              </label>
              <label class="form-field">
                Bildunterschrift<textarea rows="3" bind:value={slide.text}></textarea>
              </label>
            </div>
          {/if}
          {#if seite.tipHeading != null}
            <div class="card felder">
              <h2>Ausflugstipps</h2>
              <label class="form-field">
                Überschrift<input required bind:value={seite.tipHeading} />
              </label>
              <div class="form-field">
                <label for="ausflugstipps-editor" id="ausflugstipps-editor-label">
                  Text · Tipps mit Links
                </label>
                <MarkdownEditor
                  id="ausflugstipps-editor"
                  labelledby="ausflugstipps-editor-label"
                  value={seite.ausflugstipps ?? ''}
                  disabled={laedt}
                  onchange={(text) => {
                    if (seite) seite.ausflugstipps = text;
                    geaendert = true;
                  }}
                />
              </div>
            </div>
          {/if}
          {#if seite.closing}<div class="card felder">
              <h2>Abschlussbild</h2>
              {@render fotoFelder(seite.closing)}
            </div>{/if}
        {/if}
        {#if stand.verlauf.length}
          <details class="card">
            <summary>Verlauf · {stand.verlauf.length} Einträge</summary>
            {#each stand.verlauf as eintrag (eintrag.version)}
              <div class="zeile eintrag">
                <span>
                  {eintrag.von} · {eintrag.aktion}<small>{formatTimestamp(eintrag.am)}</small>
                </span>
                {#if eintrag.commit}<a
                    class="link"
                    href={`https://github.com/JakobFerdinand/alpakasoelde/commit/${eintrag.commit}`}
                    target="_blank"
                    rel="noreferrer"
                  >
                    Commit {eintrag.commit.slice(0, 7)}
                  </a>{/if}
                <button
                  type="button"
                  class="ghost-button"
                  onclick={() => oeffnen(stand, eintrag.inhalt)}
                >
                  Als Entwurf übernehmen
                </button>
              </div>
            {/each}
          </details>
        {/if}
      </fieldset>
      <div class="aktionen speichern">
        {#if laedt}<span role="status">Bitte warten …</span>{/if}
        <button class="ghost-button" disabled={laedt || !geaendert}>Entwurf speichern</button>
        <button
          type="button"
          class="primary-button"
          disabled={laedt || geaendert || !['Entwurf', 'Übertragung offen'].includes(stand.status)}
          onclick={() => speichern(true)}
        >
          Veröffentlichen
        </button>
      </div>
    </form>
  {/if}
  {#if fehler}<p role="alert">{fehler}</p>{/if}
</section>

<style>
  section {
    max-width: 1050px;
    overflow-wrap: anywhere;
  }
  header,
  .zeile,
  .aktionen,
  button,
  .upload,
  a {
    display: flex;
    align-items: center;
    gap: 0.5rem;
  }
  header,
  .zeile,
  .aktionen {
    flex-wrap: wrap;
  }
  header,
  .zeile {
    justify-content: space-between;
  }
  header,
  .zeile,
  fieldset {
    margin-bottom: 1rem;
  }
  h1,
  .section h2 {
    margin: 0;
    text-align: left;
  }
  .section h2 {
    font-size: 1.45rem;
  }
  small {
    display: block;
    font-size: 0.95rem;
  }
  .auswahl,
  .felder,
  fieldset,
  .paar,
  .foto {
    display: grid;
    gap: 1rem;
    min-width: 0;
  }
  .auswahl {
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 265px), 1fr));
  }
  .kachel {
    border: none;
    cursor: pointer;
    font: inherit;
    color: inherit;
    text-align: left;
    flex-direction: column;
    align-items: stretch;
    overflow: hidden;
    padding: 0 0 1.25rem;
  }
  .kachel:hover {
    outline: 2px solid var(--himmelblau);
  }
  .kachel span {
    display: flex;
    align-items: center;
    justify-content: space-between;
    font-size: 1.35rem;
    margin-top: 0.6rem;
  }
  .kachel span,
  .kachel small {
    padding: 0 1.25rem;
  }
  fieldset {
    border: 0;
    padding: 0;
    margin-inline: 0;
    grid-template-columns: minmax(0, 1fr);
  }
  .felder .zeile {
    margin: 0;
  }
  .foto,
  .paar {
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 300px), 1fr));
    align-items: start;
  }
  .foto {
    align-items: center;
  }
  .upload {
    position: relative;
    width: fit-content;
    overflow: hidden;
  }
  .upload:focus-within {
    outline: 2px solid var(--taubenblau);
  }
  .upload input {
    position: absolute;
    inset: 0;
    opacity: 0;
    width: 100%;
    cursor: pointer;
  }
  input,
  textarea,
  label {
    min-width: 0;
    max-width: 100%;
  }
  input[type='range'] {
    accent-color: var(--taubenblau);
    padding: 0;
    height: 2rem;
  }
  img {
    width: 100%;
    aspect-ratio: 16/10;
    object-fit: cover;
    display: block;
  }
  .foto img,
  article img {
    border-radius: 0.5rem;
  }
  .breit {
    aspect-ratio: 3/1;
  }
  .streifen {
    display: flex;
    gap: 0.65rem;
    overflow-x: auto;
    padding: 0.4rem;
  }
  .mini {
    flex: 0 0 98px;
    position: relative;
    cursor: grab;
    border: 0;
    background: none;
    padding: 0;
    border-radius: 0.45rem;
    overflow: hidden;
  }
  .mini[aria-pressed='true'] {
    outline: 3px solid var(--bluetenhonig);
    outline-offset: 2px;
  }
  .mini span {
    position: absolute;
    bottom: 0;
    left: 0;
    padding: 0.1rem 0.35rem;
    background: var(--taubenblau);
    color: white;
    border-top-right-radius: 0.35rem;
  }
  figure {
    margin: 0;
    flex: 0 0 min(82%, 340px);
  }
  figcaption strong {
    display: block;
    margin: 0.4rem 0;
  }
  summary {
    cursor: pointer;
  }
  .eintrag {
    margin: 1rem 0 0;
  }
  button:disabled {
    opacity: 0.55;
    cursor: not-allowed;
  }
  .speichern {
    position: sticky;
    bottom: 0;
    background: var(--schurwolle);
    justify-content: flex-end;
    padding: 0.8rem 0 max(0.8rem, env(safe-area-inset-bottom));
  }
  [role='alert'] {
    border-left: 4px solid var(--backstein);
    background: white;
    padding: 1rem;
    position: sticky;
    bottom: 1rem;
  }
  @media (max-width: 600px) {
    .card:not(.kachel) {
      padding: 1rem;
    }
    .aktionen {
      gap: 0.35rem;
    }
    .aktionen button {
      min-height: 44px;
      padding: 0.6rem;
    }
    .speichern button {
      flex: 1;
    }
    h1 {
      font-size: 1.5rem;
    }
  }
</style>
