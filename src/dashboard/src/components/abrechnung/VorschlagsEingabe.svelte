<script module lang="ts">
  // Instanz-Zähler für eindeutige Listbox-Ids (aria-controls/aria-activedescendant).
  let instanzNummer = 0;
</script>

<script lang="ts">
  // Eigene Vorschlagsliste statt nativem <datalist>: Am iPad erscheinen
  // datalist-Vorschläge nicht, deshalb rendert die Komponente die Liste selbst.
  // Wo der Browser es kann, trägt die Plattform das Layout: Die Liste ist ein
  // Popover im Top Layer (wird von .table-wrapper mit overflow-x: auto nicht
  // abgeschnitten, Klick daneben schließt sie) und hängt per CSS-Anker-Position
  // am Input. Anchor-Positioning gibt es erst ab Safari 26 (iOS/iPadOS 26), ein
  // älteres iPad braucht also weiter den bisherigen Weg; deshalb wird hier
  // erkannt statt vorausgesetzt und ohne Unterstützung der alte Code-Pfad
  // unverändert gegangen:
  // - kein Popover-API → alles wie bisher (fixed-Position aus getBoundingClientRect,
  //   scroll-/resize- und pointerdown-aussen-Listener).
  // - Popover, aber kein Anker → Top Layer, Position weiter aus JavaScript.
  // Gemessen wird einmalig beim Laden an HTMLElement.prototype (kein UA-Schnüffeln),
  // damit Attribut und showPopover() nie auseinanderlaufen — ein popover-Attribut
  // ohne showPopover() bliebe unsichtbar.
  const popoverVerfuegbar =
    typeof HTMLElement !== 'undefined' && typeof HTMLElement.prototype.showPopover === 'function';
  const ankerVerfuegbar =
    popoverVerfuegbar && typeof CSS !== 'undefined' && CSS.supports('anchor-name: --a');
  // Der Wert läuft über bind:value,
  // also über denselben Code-Pfad wie Tippen: Reagiert der Parent auf die
  // Änderung, greifen z. B. Produkt-Preisvorschläge auch beim Klick auf einen
  // Vorschlag.
  let {
    wert = $bindable(''),
    vorschlaege,
    placeholder,
    ariaLabel,
    klein = false,
    autofokus = false,
    onKeydown,
    onBlur,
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
    /** Frisch geöffnete Editoren (Zellen-Klick) übernehmen gleich den Fokus. */
    autofokus?: boolean;
    onKeydown?: (event: KeyboardEvent) => void;
    /** Feuer, wenn der Fokus Feld und Liste verlässt (z. B. Zellen-Editor speichert). */
    onBlur?: () => void;
  } = $props();

  let feld = $state<HTMLInputElement | null>(null);
  let liste = $state<HTMLUListElement | null>(null);
  let offen = $state(false);
  let markiert = $state(0);
  let position = $state({ top: '0px', left: '0px', width: '0px' });

  const listId = `vorschlagsliste-${++instanzNummer}`;
  // Pro Instanz ein eigener Anker-Name: Mehrere Felder teilen sich die Seite.
  const ankerName = `--vorschlags-anker-${instanzNummer}`;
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
    // Mit Anker-Positioning hängt die Liste von selbst am Input.
    if (ankerVerfuegbar) return;
    const element = feld;
    if (!element) return;
    const rechteck = element.getBoundingClientRect();
    position = {
      top: `${rechteck.bottom + 2}px`,
      left: `${rechteck.left}px`,
      width: `${rechteck.width}px`,
    };
  };

  // Zeigt die Liste im Top Layer; läuft, sobald das Element eingehängt ist.
  const inTopLayerZeigen = (element: HTMLUListElement) => {
    if (popoverVerfuegbar) element.showPopover();
  };

  const oeffnen = () => {
    positionieren();
    offen = true;
    // Ein Klick auf das Input selbst gilt für light dismiss als „daneben“ und
    // schließt das Popover; der danach ausgelöste click öffnet es sofort wieder.
    if (popoverVerfuegbar && liste && !liste.matches(':popover-open')) {
      liste.showPopover();
    }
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
  // Mit Anker-Positioning folgt die Liste von selbst, mit Popover übernimmt
  // light dismiss das Schließen daneben.
  $effect(() => {
    if (!offen || ankerVerfuegbar) return;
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
    if (popoverVerfuegbar) {
      return () => {
        window.removeEventListener('scroll', nachfuehren, true);
        window.removeEventListener('resize', nachfuehren);
      };
    }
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
   * Die konsumierten Tasten werden gestoppt, damit sie nicht an umliegende
   * Zeilen-Handler weiterbubbeln. Sonst reicht das Ereignis an den Parent
   * weiter (Zeile speichern/abbrechen).
   */
  const onInputKeydown = (event: KeyboardEvent) => {
    if (offen && gefiltert.length > 0) {
      if (event.key === 'ArrowDown') {
        event.preventDefault();
        event.stopPropagation();
        markiert = (markiert + 1) % gefiltert.length;
        return;
      }
      if (event.key === 'ArrowUp') {
        event.preventDefault();
        event.stopPropagation();
        markiert = (markiert - 1 + gefiltert.length) % gefiltert.length;
        return;
      }
      if (event.key === 'Enter') {
        event.preventDefault();
        event.stopPropagation();
        waehlen(gefiltert[Math.min(markiert, gefiltert.length - 1)]);
        return;
      }
      if (event.key === 'Escape') {
        event.preventDefault();
        event.stopPropagation();
        schliessen();
        return;
      }
    }
    onKeydown?.(event);
  };

  /** Setzt den Fokus (und markiert den Inhalt), z. B. für die Erfassungszeile. */
  export function fokusieren() {
    feld?.focus();
    feld?.select();
  }

  // Mit autofokus-Prop übernimmt ein frisch geöffneter Editor den Fokus
  // (Zellen-Klick öffnet und tippt in einem Schritt).
  $effect(() => {
    if (autofokus && feld) fokusieren();
  });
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
  style:anchor-name={ankerVerfuegbar ? ankerName : undefined}
  onfocus={oeffnen}
  oninput={oeffnen}
  onclick={oeffnen}
  onfocusout={(event) => {
    if (!liste?.contains(event.relatedTarget as Node)) {
      schliessen();
      onBlur?.();
    }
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
    popover={popoverVerfuegbar ? 'auto' : undefined}
    style:position-anchor={ankerVerfuegbar ? ankerName : undefined}
    style:top={ankerVerfuegbar ? undefined : position.top}
    style:left={ankerVerfuegbar ? undefined : position.left}
    style:width={ankerVerfuegbar ? undefined : position.width}
    use:inTopLayerZeigen
    onbeforetoggle={(event) => {
      if ((event as ToggleEvent).newState === 'closed') schliessen();
    }}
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
    min-height: 2.5rem;
    box-sizing: border-box;
    padding: 0.35rem 0.75rem;
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.6rem;
    font-family: inherit;
    font-size: 0.95rem;
    background: var(--weiss);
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
    box-sizing: border-box;
    margin: 0;
    padding: 0.25rem 0;
    list-style: none;
    background: var(--weiss);
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.4rem;
    box-shadow: 0 0.5rem 1rem rgb(var(--tinte) / 0.15);
    max-height: 12rem;
    overflow-y: auto;
  }

  /* Native: Liste als Anker-Position direkt unter dem Input, so breit wie
     dieses; reicht unten kein Platz (z. B. iPad-Tastatur), klappt sie nach
     oben. inset: auto nimmt dem Popover die zentrierenden UA-Vorgaben. */
  @supports (anchor-name: --a) {
    .liste {
      inset: auto;
      position-area: block-end span-inline-end;
      justify-self: anchor-start;
      margin-block-start: 2px;
      inline-size: anchor-size(width);
      position-try-fallbacks: flip-block;
    }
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
    background: rgb(var(--tinte) / 0.05);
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
