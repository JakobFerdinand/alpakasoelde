<script module lang="ts">
  // Instanz-Zähler für eindeutige Listbox-Ids (aria-controls).
  let instanzNummer = 0;
</script>

<script lang="ts">
  // Mehrfachauswahl als Popover-Liste statt nativem <select multiple>: In der
  // Editor-Zelle ist die native Liste nur ein winziger Zweizeiler. Gleiche
  // Mechanik wie VorschlagsEingabe: Popover im Top Layer mit Anker-Position
  // ab Safari 26, sonst fixed-Position aus getBoundingClientRect und
  // pointerdown-aussen-Listener. Ein Klick wählt an oder ab, ohne die Liste
  // zu schließen — geschlossen wird durch Klick daneben oder Escape.
  const popoverVerfuegbar =
    typeof HTMLElement !== 'undefined' && typeof HTMLElement.prototype.showPopover === 'function';
  const ankerVerfuegbar =
    popoverVerfuegbar && typeof CSS !== 'undefined' && CSS.supports('anchor-name: --a');

  let {
    wert = $bindable([]),
    alpakas,
    placeholder,
    ariaLabel,
    klein = false,
    onKeydown,
  }: {
    wert?: string[];
    /** Stammdaten zum Auswählen; während sie laden, ist das Feld deaktiviert. */
    alpakas: { id: string; name: string }[];
    placeholder?: string;
    ariaLabel: string;
    klein?: boolean;
    onKeydown?: (event: KeyboardEvent) => void;
  } = $props();

  let kopf = $state<HTMLButtonElement | null>(null);
  let liste = $state<HTMLUListElement | null>(null);
  let offen = $state(false);
  let position = $state({ top: '0px', left: '0px', width: '0px' });

  const listId = `alpaka-auswahl-${++instanzNummer}`;
  const ankerName = `--alpaka-anker-${instanzNummer}`;
  const optionId = (index: number) => `${listId}-option-${index}`;

  /** Namen der gewählten Alpakas in Alpaka-Reihenfolge, für die Kopf-Anzeige. */
  const gewaehlteNamen = $derived(
    alpakas.filter((alpaka) => wert.includes(alpaka.id)).map((alpaka) => alpaka.name),
  );
  const alleGewaehlt = $derived(alpakas.length > 0 && wert.length === alpakas.length);

  const positionieren = () => {
    if (ankerVerfuegbar) return;
    const element = kopf;
    if (!element) return;
    const rechteck = element.getBoundingClientRect();
    position = {
      top: `${rechteck.bottom + 2}px`,
      left: `${rechteck.left}px`,
      width: `${rechteck.width}px`,
    };
  };

  const inTopLayerZeigen = (element: HTMLUListElement) => {
    if (popoverVerfuegbar) element.showPopover();
  };

  const oeffnen = () => {
    if (alpakas.length === 0) return;
    positionieren();
    offen = true;
    if (popoverVerfuegbar && liste && !liste.matches(':popover-open')) {
      liste.showPopover();
    }
  };

  const schliessen = () => {
    offen = false;
    if (popoverVerfuegbar && liste?.matches(':popover-open')) liste.hidePopover();
  };

  // Der Kopf-Knopf toggelt: Light dismiss schließt das Popover schon beim
  // Pointerdown „daneben" (der Kopf ist daneben), der danach kommende Klick
  // darf es nicht sofort wieder öffnen — das Flag fängt ihn ab.
  let schliesstDurchKopf = false;
  const onKopfPointerdown = () => {
    if (popoverVerfuegbar ? liste?.matches(':popover-open') : offen) {
      schliessen();
      schliesstDurchKopf = true;
    }
  };
  const onKopfClick = () => {
    if (schliesstDurchKopf) {
      schliesstDurchKopf = false;
      return;
    }
    if (popoverVerfuegbar ? liste?.matches(':popover-open') : offen) {
      schliessen();
      return;
    }
    oeffnen();
  };

  const umschalten = (id: string) => {
    wert = wert.includes(id) ? wert.filter((gewaehlt) => gewaehlt !== id) : [...wert, id];
  };

  const alleUmschalten = () => {
    wert = alleGewaehlt ? [] : alpakas.map((alpaka) => alpaka.id);
  };

  const onKopfKeydown = (event: KeyboardEvent) => {
    if (offen && event.key === 'Escape') {
      event.preventDefault();
      schliessen();
      return;
    }
    onKeydown?.(event);
  };

  // Gleiche Nachführ-/Aussen-Logik wie VorschlagsEingabe, für Browser ohne
  // Popover-API: Die Liste folgt dem Kopf beim Scrollen und schließt bei
  // Klick daneben.
  $effect(() => {
    if (!offen || popoverVerfuegbar) return;
    const nachfuehren = (event: Event) => {
      if (event.target === liste) return;
      positionieren();
    };
    const schliessenBeiAussen = (event: PointerEvent) => {
      const ziel = event.target as Node;
      if (kopf?.contains(ziel) || liste?.contains(ziel)) return;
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
</script>

<button
  bind:this={kopf}
  type="button"
  class:klein
  class:platzhalter={gewaehlteNamen.length === 0}
  disabled={alpakas.length === 0}
  aria-haspopup="listbox"
  aria-expanded={offen}
  aria-controls={listId}
  style:anchor-name={ankerVerfuegbar ? ankerName : undefined}
  onclick={onKopfClick}
  onpointerdown={onKopfPointerdown}
  onkeydown={onKopfKeydown}
>
  {#if alpakas.length === 0}
    {placeholder ?? 'Alpaka wählen'}
  {:else if gewaehlteNamen.length === 0}
    {placeholder ?? 'Alpaka (optional)'}
  {:else}
    {gewaehlteNamen.join(', ')}
  {/if}
</button>

{#if offen && alpakas.length > 0}
  <ul
    bind:this={liste}
    class="liste"
    id={listId}
    role="listbox"
    aria-label={ariaLabel}
    aria-multiselectable="true"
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
    <li
      role="option"
      aria-selected={alleGewaehlt}
      onmousedown={(event) => event.preventDefault()}
      onkeydown={(event) => {
        if (event.key === 'Enter' || event.key === ' ') {
          event.preventDefault();
          alleUmschalten();
        }
      }}
      onclick={alleUmschalten}
    >
      {alleGewaehlt ? 'Keine' : 'Alle'}
    </li>
    {#each alpakas as alpaka, index (alpaka.id)}
      <li
        id={optionId(index + 1)}
        role="option"
        aria-selected={wert.includes(alpaka.id)}
        class:gewaehlt={wert.includes(alpaka.id)}
        onmousedown={(event) => event.preventDefault()}
        onkeydown={(event) => {
          if (event.key === 'Enter' || event.key === ' ') {
            event.preventDefault();
            umschalten(alpaka.id);
          }
        }}
        onclick={() => umschalten(alpaka.id)}
      >
        <span class="hakchen" aria-hidden="true">{wert.includes(alpaka.id) ? '✓' : ''}</span>
        {alpaka.name}
      </li>
    {/each}
  </ul>
{/if}

<style>
  /* Gleicher Look wie die übrigen Editor-Eingaben im Kassenbuch; min-width: 0
     hält die intrinsische Mindestbreite von Formularfeldern im Zaum. */
  button {
    width: 100%;
    min-width: 0;
    max-width: 100%;
    padding: 0.35rem 0.45rem;
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.4rem;
    font-family: inherit;
    font-size: 0.95rem;
    background: var(--weiss);
    color: var(--taubenblau);
    text-align: left;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    cursor: pointer;
  }

  button:focus {
    outline: 2px solid var(--taubenblau);
    outline-offset: 1px;
  }

  button:disabled {
    opacity: 0.6;
    cursor: default;
  }

  button.platzhalter {
    color: rgb(var(--tinte) / 0.45);
  }

  button.klein {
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

  /* Native: Liste als Anker-Position direkt unter dem Kopf, so breit wie
     dieser; reicht unten kein Platz (z. B. iPad-Tastatur), klappt sie nach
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
    display: flex;
    align-items: center;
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

  .liste li[aria-selected='true'],
  .liste li:hover[aria-selected='true'] {
    background: var(--taubenblau);
    color: var(--schurwolle);
    font-weight: 600;
  }

  .hakchen {
    width: 1rem;
    flex: none;
  }
</style>
