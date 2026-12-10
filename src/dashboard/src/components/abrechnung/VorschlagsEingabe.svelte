<script module lang="ts">
  // Instanz-Zähler für eindeutige Listbox-Ids (aria-controls/aria-activedescendant).
  let instanzNummer = 0;
</script>

<script lang="ts">
  // Eigene Vorschlagsliste statt nativem <datalist>: Am iPad erscheinen
  // datalist-Vorschläge nicht, deshalb rendert die Komponente die Liste selbst
  // — position: fixed aus dem Input-Rechteck, damit .table-wrapper mit seinem
  // overflow-x: auto sie nicht abschneidet. Der Wert läuft über bind:value,
  // also über denselben Code-Pfad wie Tippen: Reagiert der Parent auf die
  // Änderung, greifen z. B. Produkt-Preisvorschläge auch beim Klick auf einen
  // Vorschlag.
  let {
    wert = $bindable(''),
    vorschlaege,
    placeholder,
    ariaLabel,
    klein = false,
    onKeydown,
  }: {
    wert?: string;
    /**
     * Ein Vorschlag ist ein einfacher Text oder ein Objekt mit dezenter
     * Hinweis-Kennzeichnung (z. B. „Produkt“) hinter dem Text.
     */
    vorschlaege: (string | { text: string; hinweis?: string })[];
    placeholder?: string;
    ariaLabel: string;
    klein?: boolean;
    onKeydown?: (event: KeyboardEvent) => void;
  } = $props();

  let feld = $state<HTMLInputElement | null>(null);
  let liste = $state<HTMLUListElement | null>(null);
  let offen = $state(false);
  let markiert = $state(0);
  let position = $state({ top: '0px', left: '0px', width: '0px' });

  const listId = `vorschlagsliste-${++instanzNummer}`;
  const optionId = (index: number) => `${listId}-option-${index}`;

  // Case-insensitive Substring-Filter; leere Eingabe zeigt alle Vorschläge.
  const gefiltert = $derived.by(() => {
    const eintraege = vorschlaege.map((vorschlag) =>
      typeof vorschlag === 'string' ? { text: vorschlag, hinweis: undefined } : vorschlag,
    );
    const eingabe = wert.trim().toLowerCase();
    const treffer = eingabe
      ? eintraege.filter((vorschlag) => vorschlag.text.toLowerCase().includes(eingabe))
      : eintraege;
    return treffer.slice(0, 50);
  });

  // Neue Trefferliste → Markierung zurück auf den ersten Vorschlag.
  $effect(() => {
    void gefiltert.length;
    markiert = 0;
  });

  const positionieren = () => {
    const element = feld;
    if (!element) return;
    const rechteck = element.getBoundingClientRect();
    position = {
      top: `${rechteck.bottom + 2}px`,
      left: `${rechteck.left}px`,
      width: `${rechteck.width}px`,
    };
  };

  const oeffnen = () => {
    positionieren();
    offen = true;
  };

  const schliessen = () => {
    offen = false;
  };

  const waehlen = (vorschlag: { text: string; hinweis?: string }) => {
    wert = vorschlag.text;
    schliessen();
  };

  // Solange die Liste offen ist, folgt sie bei Scrollen (auch in tieferen
  // Containern) und bei Fenster-/Keyboard-Änderungen einfach dem Input:
  // Neu positionieren statt schließen — das iPad scrollt beim Fokussieren
  // das Feld in den sichtbaren Bereich und schiebt die Tastatur ein, ein
  // Schließen darauf würde die Liste sofort wieder wegflackern lassen.
  // Scrollen innerhalb der Liste selbst verschiebt das Input nicht.
  $effect(() => {
    if (!offen) return;
    const nachfuehren = (event: Event) => {
      if (event.target === liste) return;
      positionieren();
    };
    const schliessenBeiAussen = (event: PointerEvent) => {
      const ziel = event.target as Node;
      if (feld?.contains(ziel) || liste?.contains(ziel)) return;
      schliessen();
    };
    window.addEventListener('scroll', nachfuehren, true);
    window.addEventListener('resize', nachfuehren);
    window.addEventListener('pointerdown', schliessenBeiAussen);
    return () => {
      window.removeEventListener('scroll', nachfuehren, true);
      window.removeEventListener('resize', nachfuehren);
      window.removeEventListener('pointerdown', schliessenBeiAussen);
    };
  });

  /**
   * Ist die Liste offen, steuern ↑/↓ die Markierung, Enter übernimmt den
   * markierten Vorschlag (ohne die Zeile zu speichern) und Escape schließt
   * nur die Liste — der Zeilen-Editor reagiert erst auf das nächste Escape.
   * Sonst reicht das Ereignis an den Parent weiter (Zeile speichern/abbrechen).
   */
  const onInputKeydown = (event: KeyboardEvent) => {
    if (offen && gefiltert.length > 0) {
      if (event.key === 'ArrowDown') {
        event.preventDefault();
        markiert = (markiert + 1) % gefiltert.length;
        return;
      }
      if (event.key === 'ArrowUp') {
        event.preventDefault();
        markiert = (markiert - 1 + gefiltert.length) % gefiltert.length;
        return;
      }
      if (event.key === 'Enter') {
        event.preventDefault();
        waehlen(gefiltert[Math.min(markiert, gefiltert.length - 1)]);
        return;
      }
      if (event.key === 'Escape') {
        event.preventDefault();
        schliessen();
        return;
      }
    }
    onKeydown?.(event);
  };
</script>

<input
  bind:this={feld}
  bind:value={wert}
  type="text"
  class:klein
  {placeholder}
  aria-label={ariaLabel}
  role="combobox"
  aria-expanded={offen}
  aria-controls={listId}
  aria-autocomplete="list"
  aria-activedescendant={offen && gefiltert.length > 0 ? optionId(markiert) : undefined}
  onfocus={oeffnen}
  oninput={oeffnen}
  onfocusout={(event) => {
    if (!liste?.contains(event.relatedTarget as Node)) schliessen();
  }}
  onkeydown={onInputKeydown}
/>

{#if offen && gefiltert.length > 0}
  <ul
    bind:this={liste}
    class="liste"
    id={listId}
    role="listbox"
    aria-label={ariaLabel}
    style:top={position.top}
    style:left={position.left}
    style:width={position.width}
  >
    {#each gefiltert as vorschlag, index (vorschlag.text)}
      <li
        class:markiert={index === markiert}
        id={optionId(index)}
        role="option"
        aria-selected={index === markiert}
        onmousedown={(event) => event.preventDefault()}
        onmousemove={() => (markiert = index)}
        onkeydown={(event) => {
          if (event.key === 'Enter' || event.key === ' ') {
            event.preventDefault();
            waehlen(vorschlag);
          }
        }}
        onclick={() => waehlen(vorschlag)}
      >
        {vorschlag.text}
        {#if vorschlag.hinweis}
          <span class="hinweis">{vorschlag.hinweis}</span>
        {/if}
      </li>
    {/each}
  </ul>
{/if}

<style>
  /* Gleicher Look wie die übrigen Editor-Eingaben im Kassenbuch; min-width: 0
     hält die intrinsische Mindestbreite von Formularfeldern im Zaum. */
  input {
    width: 100%;
    min-width: 0;
    max-width: 100%;
    padding: 0.35rem 0.45rem;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.4rem;
    font-family: inherit;
    font-size: 0.95rem;
    background: #fff;
    color: var(--taubenblau);
  }

  input:focus {
    outline: 2px solid var(--taubenblau);
    outline-offset: 1px;
  }

  input.klein {
    margin-top: 0.3rem;
    font-size: 0.85rem;
  }

  .liste {
    position: fixed;
    z-index: 60;
    margin: 0;
    padding: 0.25rem 0;
    list-style: none;
    background: #fff;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.4rem;
    box-shadow: 0 0.5rem 1rem rgba(0, 32, 73, 0.15);
    max-height: 12rem;
    overflow-y: auto;
  }

  .liste li {
    padding: 0.4rem 0.6rem;
    font-size: 0.95rem;
    color: var(--taubenblau);
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
    cursor: pointer;
  }

  .liste li:hover {
    background: rgba(0, 32, 73, 0.05);
  }

  .liste li.markiert {
    background: var(--taubenblau);
    color: var(--schurwolle);
  }

  /* Dezente Kennzeichnung einzelner Einträge (z. B. „Produkt“): klein und
     halbtransparent, damit sie in beiden Zeilenzuständen zurücktritt. */
  .liste li .hinweis {
    margin-left: 0.45rem;
    font-size: 0.75rem;
    font-weight: 600;
    letter-spacing: 0.02em;
    opacity: 0.55;
  }
</style>
