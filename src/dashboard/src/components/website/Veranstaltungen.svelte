<script lang="ts">
  import { onMount } from 'svelte';
  import { ArrowLeft, ChevronRight, Plus, RefreshCw } from '@lucide/svelte';
  import { apiRequest } from '../../utils/api';
  import { formatDateLong, formatTimestamp } from '../../utils/formatters';
  import {
    adresse,
    endpoint,
    neu,
    type Inhalt,
    type Veranstaltung,
  } from '../../utils/veranstaltungen';
  import { foto } from '../../utils/redaktion';
  import MarkdownEditor from './MarkdownEditor.svelte';
  import { seitenMarkdown } from '../../utils/markdown';

  let liste = $state<Veranstaltung[]>([]);
  let aktuell = $state<Veranstaltung>();
  let text = $state<Inhalt>(neu().inhalt);
  let id = $state('');
  let bild = $state('');
  let punkte = $state('');
  let mitbringen = $state('');
  let name = $state('');
  let telefon = $state('');
  let beschaeftigt = $state(true);
  let geaendert = $state(false);
  let fehler = $state('');
  let meldung = $state('');
  let bereit = $state(false);
  const zeilen = (s: string) =>
    s
      .split('\n')
      .map((l) => l.trim())
      .filter(Boolean);
  const bildUrl = $derived(
    bild ||
      (text.cover?.image.startsWith('../../images/veranstaltungen/')
        ? `${endpoint}?bild=${encodeURIComponent(text.cover.image)}`
        : ''),
  );

  function oeffnen(event?: Veranstaltung, version?: Inhalt) {
    if (geaendert && !confirm('Ungespeicherte Eingaben verwerfen?')) return;
    aktuell = event;
    id = event?.id ?? '';
    text = structuredClone($state.snapshot(version ?? event?.inhalt ?? neu().inhalt));
    punkte = text.highlights.join('\n');
    mitbringen = text.bring.join('\n');
    name = text.contact?.name ?? '';
    telefon = text.contact?.phone ?? '';
    bild = fehler = meldung = '';
    geaendert = !!version;
    window.scrollTo(0, 0);
  }

  async function laden(auswahl?: string, info = '') {
    beschaeftigt = true;
    fehler = '';
    const res = await apiRequest<Veranstaltung[]>(endpoint);
    if (res.ok) {
      bereit = true;
      liste = res.data.sort((a, b) => b.inhalt.start.localeCompare(a.inhalt.start));
      oeffnen(liste.find((v) => v.id === auswahl));
      meldung = info;
    } else if (res.kind !== 'aborted') fehler = res.message;
    beschaeftigt = false;
  }

  async function speichern(publish: boolean) {
    if (!aktuell || beschaeftigt) return;
    const slug = id || adresse(text.title);
    if (publish && !confirm(`„${text.title}“ auf alpakasoelde.at veröffentlichen?`)) return;
    beschaeftigt = true;
    fehler = meldung = '';
    const { basis, version } = aktuell;
    const inhalt = {
      ...text,
      highlights: zeilen(punkte),
      bring: zeilen(mitbringen),
      contact: name || telefon ? { name: name || null, phone: telefon || null } : null,
    };
    const res = await apiRequest(endpoint, {
      method: publish ? 'POST' : 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        id: slug,
        basis,
        version,
        ...(publish ? {} : { inhalt, bild: bild.split(',')[1] }),
      }),
    });
    if (res.ok) {
      geaendert = false;
      await laden(
        slug,
        publish
          ? 'An GitHub übermittelt. Die Website wird jetzt geprüft und gebaut.'
          : 'Entwurf für euch beide gespeichert.',
      );
    } else {
      if (res.kind !== 'aborted') fehler = res.message;
      beschaeftigt = false;
    }
  }

  async function auswaehlen(input: HTMLInputElement) {
    const file = input.files?.[0];
    if (!file) return;
    beschaeftigt = true;
    fehler = '';
    try {
      bild = await foto(file);
      text.cover = { image: '', alt: '' };
      geaendert = true;
    } catch {
      fehler = 'Das Foto konnte nicht geladen werden. Bitte JPEG oder PNG auswählen.';
    } finally {
      input.value = '';
      beschaeftigt = false;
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

<section class="container section">
  <header>
    <h1>Veranstaltungen</h1>
    {#if aktuell}
      <button class="ghost-button" disabled={beschaeftigt} onclick={() => oeffnen()}>
        <ArrowLeft size={17} /> Übersicht
      </button>
    {:else}
      <button
        class="primary-button"
        disabled={!bereit || beschaeftigt}
        onclick={() => oeffnen(neu())}
      >
        <Plus size={18} /> Neue Veranstaltung
      </button>
    {/if}
  </header>
  {#if meldung}<p role="status">{meldung}</p>{/if}
  {#if !aktuell}
    {#each liste as event (event.id)}
      <button class="card termin" disabled={beschaeftigt} onclick={() => oeffnen(event)}>
        <span class="datum">
          {event.inhalt.start.slice(8, 10)}.{event.inhalt.start.slice(5, 7)}.<small>
            {event.inhalt.start.slice(0, 4)}
          </small>
        </span>
        <span>
          {event.inhalt.title}<small>
            {event.inhalt.start.slice(11, 16)} Uhr · {event.inhalt.location || 'Am Hof'}
          </small>
        </span>
        <span class="status">{event.status}</span><ChevronRight size={20} />
      </button>
    {:else}
      {#if bereit}<p>Noch keine Veranstaltungen vorhanden.</p>{/if}
    {/each}
    {#if beschaeftigt}<p role="status">Veranstaltungen werden geladen …</p>{/if}
    <button class="ghost-button" disabled={beschaeftigt} onclick={() => laden()}>
      <RefreshCw size={16} /> Aktualisieren
    </button>
  {:else}
    <form
      onsubmit={(e) => {
        e.preventDefault();
        void speichern(false);
      }}
      oninput={() => (geaendert = true)}
    >
      <fieldset disabled={beschaeftigt}>
        <div class="card editor">
          {#if aktuell.status === 'Git-Änderung prüfen'}
            <div class="konflikt">
              <strong>Die Datei auf GitHub wurde inzwischen geändert.</strong>
              <p>
                Vergleicht den Entwurf vor dem Speichern mit dem neuen Stand. Erst danach könnt ihr
                veröffentlichen.
              </p>
              {#if aktuell.gitStand}
                <p>{aktuell.gitStand.title} · {formatDateLong(aktuell.gitStand.start)}</p>
                <p>{aktuell.gitStand.summary}</p>
                {@html seitenMarkdown(aktuell.gitStand.body)}
                <button
                  type="button"
                  class="ghost-button"
                  onclick={() => oeffnen(aktuell, aktuell?.gitStand ?? undefined)}
                >
                  Git-Stand übernehmen
                </button>
              {:else}
                <p>Die Veranstaltung wurde in Git gelöscht.</p>
              {/if}
              <label><input type="checkbox" required /> Änderungen geprüft</label>
            </div>
          {/if}
          <label class="form-field">Titel<input required bind:value={text.title} /></label>
          {#if !aktuell.id}
            <label class="form-field">
              Adresse nach /veranstaltungen/
              <input
                bind:value={id}
                placeholder={adresse(text.title)}
                maxlength="80"
                pattern="[a-z0-9]+(?:-[a-z0-9]+)*"
              />
            </label>
          {:else}<small>/veranstaltungen/{id}/</small>{/if}
          <div class="paar">
            <label class="form-field">
              Beginn (Wien)<input type="datetime-local" step="1" required bind:value={text.start} />
            </label>
            <label class="form-field">
              Ende (optional)<input type="datetime-local" step="1" bind:value={text.end} />
            </label>
          </div>
          <label class="form-field">
            Kurzbeschreibung<textarea required rows="3" bind:value={text.summary}></textarea>
          </label>
          <div class="form-field">
            <label for="body-editor" id="body-editor-label">Beschreibung</label>
            <MarkdownEditor
              id="body-editor"
              labelledby="body-editor-label"
              value={text.body}
              disabled={beschaeftigt}
              linksErlaubt={false}
              onchange={(body) => {
                text.body = body;
                geaendert = true;
              }}
            />
          </div>
          <div class="paar">
            <label class="form-field">
              Ort<input placeholder="Am Hof" bind:value={text.location} />
            </label>
            <label class="form-field">Preis<input bind:value={text.price} /></label>
          </div>
          <label class="form-field">
            Titelbild<input
              type="file"
              accept="image/jpeg,image/png,image/webp"
              onchange={(e) => auswaehlen(e.currentTarget)}
            />
          </label>
          {#if text.cover}
            <label class="form-field">
              Bildbeschreibung<input required bind:value={text.cover.alt} />
            </label>
            <button
              type="button"
              class="ghost-button"
              onclick={() => {
                text.cover = null;
                bild = '';
                geaendert = true;
              }}
            >
              Bild entfernen
            </button>
          {/if}
          <label class="form-field">
            Programmpunkte (einer pro Zeile)<textarea bind:value={punkte}></textarea>
          </label>
          <label class="form-field">
            Mitbringen (ein Eintrag pro Zeile)<textarea bind:value={mitbringen}></textarea>
          </label>
          <label>
            <input type="checkbox" bind:checked={text.registration} /> Anmeldung und Infos anzeigen
          </label>
          {#if text.registration}
            <div class="paar">
              <label class="form-field">Kontakt<input bind:value={name} /></label>
              <label class="form-field">
                Telefon<input placeholder="Hofnummer" bind:value={telefon} />
              </label>
            </div>
          {/if}
        </div>
        <aside>
          <article class="card">
            <small>Inhaltsvorschau · {geaendert ? 'Ungespeichert' : aktuell.status}</small>
            {#if bildUrl}<img src={bildUrl} alt={text.cover?.alt ?? ''} />{/if}
            {#if text.start}<p>
                {formatDateLong(text.start)} · {text.start.slice(11, 16)} Uhr
              </p>{/if}
            <h2>{text.title || 'Neue Veranstaltung'}</h2>
            <p>{text.location || 'Am Hof'} {text.price ? `· ${text.price}` : ''}</p>
            <p>{text.summary}</p>
            {@html seitenMarkdown(text.body)}
            {#if punkte}<strong>Das erwartet dich</strong>
              <ul>
                {#each zeilen(punkte) as p}<li>{p}</li>{/each}
              </ul>{/if}
            {#if mitbringen}<strong>Mitbringen</strong>
              <ul>
                {#each zeilen(mitbringen) as p}<li>{p}</li>{/each}
              </ul>{/if}
            {#if text.registration}<p>Anmeldung: {name} {telefon || 'Hofnummer'}</p>{/if}
          </article>
          {#if aktuell.verlauf.length}
            <div class="card">
              <h3>Verlauf</h3>
              {#each aktuell.verlauf as eintrag (eintrag.version)}
                <details>
                  <summary>
                    {eintrag.von} · {eintrag.aktion}<small>{formatTimestamp(eintrag.am)}</small>
                  </summary>
                  {#if eintrag.commit}<a
                      href={`https://github.com/JakobFerdinand/alpakasoelde/commit/${eintrag.commit}`}
                      target="_blank"
                      rel="noreferrer"
                    >
                      Commit {eintrag.commit.slice(0, 7)}
                    </a>{/if}
                  <p>{eintrag.inhalt.title} · {formatDateLong(eintrag.inhalt.start)}</p>
                  <p>{eintrag.inhalt.summary}</p>
                  {@html seitenMarkdown(eintrag.inhalt.body)}
                  <button
                    type="button"
                    class="ghost-button"
                    onclick={() => oeffnen(aktuell, eintrag.inhalt)}
                  >
                    Als Entwurf übernehmen
                  </button>
                </details>
              {/each}
            </div>
          {/if}
        </aside>
      </fieldset>
      <div class="form-actions">
        <button type="submit" class="ghost-button" disabled={beschaeftigt || !geaendert}>
          Entwurf speichern
        </button>
        <button
          type="button"
          class="primary-button"
          disabled={beschaeftigt ||
            geaendert ||
            !['Entwurf', 'Übertragung offen'].includes(aktuell.status)}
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
  }
  header,
  button {
    display: flex;
    align-items: center;
    gap: 0.5rem;
  }
  header {
    justify-content: space-between;
    flex-wrap: wrap;
    margin-bottom: 1rem;
  }
  h1,
  h3 {
    margin: 0;
  }
  .termin {
    border: 0;
    width: 100%;
    margin-bottom: 1rem;
    cursor: pointer;
    text-align: left;
    gap: 1.2rem;
    font: inherit;
    font-size: 1.25rem;
    color: inherit;
    overflow-wrap: anywhere;
  }
  .termin:hover {
    outline: 2px solid var(--himmelblau);
  }
  .datum {
    background: var(--bluetenhonig);
    color: var(--schwarz);
    border-radius: 0.5rem;
    padding: 0.65rem;
    text-align: center;
    flex: none;
  }
  small {
    display: block;
    font-size: 0.95rem;
    margin-top: 0.25rem;
  }
  .status {
    margin-left: auto;
    font-size: 1rem;
  }
  fieldset {
    border: 0;
    padding: 0;
    margin: 0;
    min-width: 0;
    display: grid;
    grid-template-columns: minmax(0, 3fr) minmax(0, 2fr);
    gap: 1.25rem;
    align-items: start;
  }
  .editor,
  aside,
  .paar {
    display: grid;
    gap: 1rem;
    min-width: 0;
  }
  .paar {
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 205px), 1fr));
  }
  label,
  input,
  textarea {
    min-width: 0;
    max-width: 100%;
  }
  aside {
    overflow-wrap: anywhere;
  }
  article {
    border-top: 6px solid var(--bluetenhonig);
  }
  article h2 {
    text-align: left;
    margin: 0.5rem 0;
  }
  img {
    width: 100%;
    margin-top: 1rem;
    border-radius: 0.5rem;
  }
  details {
    margin-top: 1rem;
  }
  summary {
    cursor: pointer;
  }
  .form-actions {
    flex-wrap: wrap;
    padding: 1rem 0;
  }
  .konflikt,
  [role='alert'] {
    border-left: 4px solid var(--backstein);
    padding: 1rem;
    background: var(--weiss);
  }
  @media (max-width: 800px) {
    fieldset {
      grid-template-columns: minmax(0, 1fr);
    }
    .termin {
      display: grid;
      grid-template-columns: auto 1fr auto;
      padding: 0.85rem;
      gap: 0.6rem;
    }
    .datum {
      grid-row: span 2;
    }
    .status {
      grid-column: 2;
      margin: 0;
    }
    .termin :global(svg) {
      grid-column: 3;
      grid-row: 1/3;
    }
  }
</style>
