<!--
  Mobile Navigation als Drawer (Claude-App-Stil): kompakte Leiste mit
  Hamburger, Seitentitel und Avatar, Drawer mit gruppierten Bereichen und
  Nutzer-Fuß. In der installierten App öffnet zusätzlich ein Wisch nach
  rechts den Drawer, auch vom linken Rand (dafür legt App.svelte dort keine
  History-Einträge an, sonst übernimmt iOS den Rand als Zurück-Geste); im
  Browser gehört der Rand der Safari-Zurück-Geste, dort bleibt es beim
  Hamburger-Button. Ein Wisch nach links schließt den Drawer.
-->
<script lang="ts">
  import { ungelesen } from '../../utils/ungelesen';
  import { onMount } from 'svelte';
  import { cubicOut } from 'svelte/easing';
  import { ChevronRight, Globe, Menu, RotateCw, X } from '@lucide/svelte';
  import Logo from '../../images/AS_Symbolik_Backstein.svg?url';
  import { istAktiv, titelFür, gruppen } from './nav-links';
  import DesignUmschalter from './DesignUmschalter.svelte';
  import { istInstalliert } from '../../utils/pwa';

  let offen = $state(false);
  let userName = $state('');

  let pfad = $state(window.location.pathname);

  $effect(() => {
    document.body.style.overflow = offen ? 'hidden' : '';
    return () => {
      document.body.style.overflow = '';
    };
  });

  // Wisch nach rechts (irgendwo auf der Seite, nicht nur am Rand), Drawer folgt live
  // und öffnet ab einem Viertel der Drawer-Breite, sonst schließt er wieder.
  const breite = Math.min(320, window.innerWidth * 0.84);
  let startX = 0;
  let startImInhalt = false; // Wisch beginnt auf Inhalt mit eigener Wischgeste
  let startY = 0;
  let zieht = $state(false); // horizontaler Öffnen-Drag erkannt
  let zieh = $state(0); // gezogene Strecke in px
  let gezogenUm = 0; // Hintergrund-Klick direkt nach einem Wisch schlucken

  // Im offenen Drawer schließt ein Wisch nach links: der Drawer folgt dem Finger
  // und schließt ab einem Viertel der Breite, sonst springt er zurück.
  let schliesst = $state(false); // horizontaler Schließ-Drag erkannt
  let schliessZieh = $state(0); // nach links gezogene Strecke in px

  // Der Wisch zum Öffnen darf überall starten, außer dort, wo ein Wisch nach
  // rechts schon etwas anderes tut: in einer waagrecht gescrollten Tabelle
  // (die würde zurückscrollen), auf Schiebereglern, Eingabefeldern und
  // ziehbaren Elementen.
  function wischGehoertInhalt(ziel: EventTarget | null): boolean {
    let el = ziel instanceof Element ? ziel : null;
    while (el && el !== document.body) {
      if (el.matches('input, textarea, select, [draggable="true"], [contenteditable]')) return true;
      if (el.scrollLeft > 0 && el.scrollWidth > el.clientWidth) {
        const overflowX = getComputedStyle(el).overflowX;
        if (overflowX === 'auto' || overflowX === 'scroll') return true;
      }
      el = el.parentElement;
    }
    return false;
  }

  // Dieselbe Grenze wie im CSS: Neben der Navbar gibt es keinen Drawer, ein
  // Wisch dürfte dort sonst unsichtbar „öffnen“ und das Scrollen sperren.
  const navbarSichtbar = window.matchMedia('(min-width: 1280px)');

  function touchStart(e: TouchEvent): void {
    const finger = e.touches[0];
    if (!finger) return;
    startX = finger.clientX;
    startY = finger.clientY;
    startImInhalt = !offen && wischGehoertInhalt(e.target);
    zieht = false;
    zieh = 0;
    schliesst = false;
    schliessZieh = 0;
  }

  function touchMove(e: TouchEvent): void {
    const finger = e.touches[0];
    if (!finger) return;
    const dx = finger.clientX - startX;
    const dy = finger.clientY - startY;
    const waagrecht = Math.abs(dx) > Math.abs(dy) * 1.4;
    if (offen) {
      if (!schliesst && dx < -12 && waagrecht) schliesst = true;
      if (schliesst) schliessZieh = Math.max(0, Math.min(-dx, breite));
      return;
    }
    // Der Wisch zum Öffnen nur in der Homescreen-App (siehe oben).
    if (!istInstalliert || navbarSichtbar.matches) return;
    if (!zieht && !startImInhalt && dx > 18 && waagrecht) zieht = true;
    if (zieht) zieh = Math.max(0, Math.min(dx, breite));
  }

  // Beim Schließen gleiten Drawer und Hintergrund von dort weg, wo der Finger
  // sie losgelassen hat (ohne Wisch: vom offenen Zustand).
  let ausgangX = 0;
  let ausgangDeckung = 1;
  $effect(() => {
    if (offen) {
      ausgangX = 0;
      ausgangDeckung = 1;
    }
  });
  const rausGleiten = (_node: Element) => ({
    duration: 200,
    easing: cubicOut,
    css: (t: number) => `transform: translateX(${-breite + (ausgangX + breite) * t}px)`,
  });
  const ausblenden = (_node: Element) => ({
    duration: 200,
    easing: cubicOut,
    css: (t: number) => `opacity: ${ausgangDeckung * t}`,
  });

  function touchEnd(): void {
    if (zieht) {
      offen = zieh > breite * 0.25;
      ausgangX = zieh - breite;
      ausgangDeckung = (0.85 * zieh) / breite;
      gezogenUm = Date.now();
    }
    if (schliesst) {
      offen = schliessZieh <= breite * 0.25;
      ausgangX = -schliessZieh;
      ausgangDeckung = 1 - schliessZieh / breite;
      gezogenUm = Date.now();
    }
    zieh = 0;
    zieht = false;
    schliessZieh = 0;
    schliesst = false;
  }

  onMount(() => {
    const aktualisierePfad = () => (pfad = window.location.pathname);
    window.addEventListener('popstate', aktualisierePfad);
    // Beim Drehen ins Querformat schließen, sonst bliebe das Scrollen gesperrt.
    const beiNavbar = () => {
      if (navbarSichtbar.matches) offen = false;
    };
    navbarSichtbar.addEventListener('change', beiNavbar);
    window.addEventListener('touchstart', touchStart, { passive: true });
    window.addEventListener('touchmove', touchMove, { passive: true });
    window.addEventListener('touchend', touchEnd, { passive: true });
    window.addEventListener('touchcancel', touchEnd, { passive: true });
    return () => {
      window.removeEventListener('touchstart', touchStart);
      window.removeEventListener('touchmove', touchMove);
      window.removeEventListener('touchend', touchEnd);
      window.removeEventListener('touchcancel', touchEnd);
      window.removeEventListener('popstate', aktualisierePfad);
      navbarSichtbar.removeEventListener('change', beiNavbar);
    };
  });

  async function ladeNutzer(): Promise<void> {
    try {
      const res = await fetch('/.auth/me');
      if (!res.ok) return;
      const data = await res.json();
      userName = data.clientPrincipal?.userDetails || '';
    } catch {
      /* ohne Session bleibt das Profil leer */
    }
  }
  ladeNutzer();
</script>

<svelte:window
  onkeydown={(e) => {
    if (e.key === 'Escape') {
      offen = false;
    }
  }}
/>

<header class="leiste">
  <button
    type="button"
    class="icon-btn"
    aria-label="Menü öffnen"
    aria-expanded={offen}
    onclick={() => (offen = true)}
  >
    <Menu aria-hidden="true" />
  </button>
  <span class="titel">{titelFür(pfad)}</span>
  <a class="icon-btn" href="/einstellungen" aria-label="Einstellungen">
    {#if userName}
      <img class="avatar" src={`https://github.com/${userName}.png`} alt="" />
    {:else}
      <span class="avatar leer"></span>
    {/if}
  </a>
</header>

{#if offen || zieh > 0}
  <button
    type="button"
    class="hintergrund"
    out:ausblenden
    class:zieht={zieht && !offen}
    style={`opacity:${offen ? 1 - schliessZieh / breite : (0.85 * zieh) / breite}`}
    aria-label="Menü schließen"
    onclick={() => {
      if (Date.now() - gezogenUm < 400) return;
      offen = false;
    }}
  ></button>
  <nav
    class="drawer"
    out:rausGleiten
    class:ohne-uebergang={zieht || schliesst}
    style={`transform: translateX(${offen ? -schliessZieh : zieh - breite}px)`}
    aria-label="Hauptnavigation"
  >
    <div class="kopf">
      <img class="marke" src={Logo} alt="" width="34" height="34" />
      <span class="wortmarke">Alpakasölde</span>
      <button
        type="button"
        class="icon-btn"
        aria-label="Menü schließen"
        onclick={() => (offen = false)}
      >
        <X aria-hidden="true" />
      </button>
    </div>
    {#each gruppen as gruppe (gruppe.label)}
      <p class="gruppen-label">{gruppe.label}</p>
      <ul>
        {#each gruppe.links as link (link.href)}
          <li>
            <a
              href={link.href}
              class:aktiv={istAktiv(link.href, pfad)}
              onclick={() => (offen = false)}
            >
              {link.label}
              {#if link.href === '/website/messages' && $ungelesen > 0}
                <span class="zaehler" aria-label={`${$ungelesen} ungelesen`}>{$ungelesen}</span>
              {/if}
              <ChevronRight aria-hidden="true" />
            </a>
          </li>
        {/each}
      </ul>
    {/each}
    <div class="fuss">
      <div class="nutzer">
        {#if userName}
          <img class="avatar" src={`https://github.com/${userName}.png`} alt="" />
        {:else}
          <span class="avatar leer"></span>
        {/if}
        <span class="name">{userName || 'Angemeldet'}</span>
      </div>
      <DesignUmschalter variante="zeile" />
      {#if istInstalliert}
        <button
          type="button"
          class="zeile"
          onclick={() => {
            offen = false;
            window.location.reload();
          }}
        >
          <RotateCw aria-hidden="true" />
          Neu laden
        </button>
      {/if}
      <a class="zeile" href="https://alpakasoelde.at" target="_blank" rel="noopener">
        <Globe aria-hidden="true" />
        Zur App
      </a>
    </div>
  </nav>
{/if}

<style>
  .leiste {
    position: sticky;
    top: 0;
    z-index: 1000;
    display: flex;
    align-items: center;
    gap: 0.6rem;
    padding: calc(0.6rem + env(safe-area-inset-top, 0px)) 1rem 0.6rem;
    background: var(--schurwolle);
    border-bottom: 1px solid color-mix(in srgb, var(--taubenblau) 14%, transparent);
  }
  .titel {
    flex: 1;
    text-align: center;
    font-weight: 600;
    color: var(--schwarz);
  }
  .icon-btn {
    text-decoration: none;
    display: grid;
    place-items: center;
    width: 2.25rem;
    height: 2.25rem;
    background: none;
    border: none;
    color: var(--taubenblau);
    cursor: pointer;
    padding: 0;
  }
  .avatar {
    width: 2rem;
    height: 2rem;
    border-radius: 50%;
  }
  .leer {
    display: inline-block;
    background: var(--himmelblau);
  }
  .hintergrund {
    position: fixed;
    inset: 0;
    z-index: 2999;
    background: rgb(31 31 29 / 0.4);
    border: none;
    padding: 0;
    cursor: default;
  }
  /* Während des Ziehens darf der Hintergrund keine Berührung konsumieren. */
  .hintergrund.zieht {
    pointer-events: none;
  }
  .drawer {
    position: fixed;
    top: 0;
    left: 0;
    bottom: 0;
    z-index: 3000;
    width: min(20rem, 84vw);
    background: var(--schurwolle);
    border-right: 1px solid color-mix(in srgb, var(--taubenblau) 18%, transparent);
    padding: calc(0.75rem + env(safe-area-inset-top, 0px)) 1rem
      calc(1rem + env(safe-area-inset-bottom, 0px)) calc(1rem + env(safe-area-inset-left, 0px));
    overflow-y: auto;
    display: flex;
    flex-direction: column;
    transition: transform 180ms ease-out;
  }
  /* Beim Ziehen folgt der Drawer dem Finger ohne Übergang. */
  .drawer.ohne-uebergang {
    transition: none;
  }
  .kopf {
    display: flex;
    align-items: center;
    gap: 0.6rem;
    margin-bottom: 1rem;
  }
  .marke {
    border-radius: 0.5rem;
  }
  .wortmarke {
    flex: 1;
    font-weight: 700;
    color: var(--schwarz);
  }
  .gruppen-label {
    margin: 0.75rem 0 0.25rem;
    font-size: 0.65rem;
    font-weight: 700;
    text-transform: uppercase;
    letter-spacing: 0.08em;
    color: var(--weidegruen);
  }
  ul {
    list-style: none;
    margin: 0;
    padding: 0;
  }
  ul a {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 0.7rem 0.6rem;
    border-radius: 0.75rem;
    color: var(--taubenblau);
    font-weight: 600;
    text-decoration: none;
  }
  ul a.aktiv {
    background: var(--weiss);
    color: var(--backstein);
  }
  :global(ul a svg) {
    width: 1rem;
    height: 1rem;
    opacity: 0.6;
  }
  .fuss {
    margin-top: auto;
    padding-top: 1rem;
    display: flex;
    flex-direction: column;
    gap: 0.25rem;
    border-top: 1px solid color-mix(in srgb, var(--taubenblau) 14%, transparent);
  }
  .nutzer {
    display: flex;
    align-items: center;
    gap: 0.6rem;
    padding: 0.5rem 0.6rem;
  }
  .name {
    font-weight: 600;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .zeile {
    display: flex;
    align-items: center;
    gap: 0.6rem;
    padding: 0.6rem;
    background: none;
    border: none;
    border-radius: 0.75rem;
    color: var(--taubenblau);
    font: inherit;
    font-weight: 600;
    text-decoration: none;
    cursor: pointer;
    text-align: left;
  }
  .zeile:hover {
    background: var(--weiss);
  }

  /* Nur auf schmalen Bildschirmen; ab 1280 px zeigt die Navbar. */
  @media (min-width: 1280px) {
    .leiste,
    .hintergrund,
    .drawer {
      display: none;
    }
  }

  .zaehler {
    display: inline-block;
    min-width: 1.25rem;
    margin-left: 0.35rem;
    padding: 0 0.35rem;
    border-radius: 999px;
    background: var(--backstein);
    color: var(--schurwolle);
    font-size: 0.75rem;
    font-weight: 700;
    line-height: 1.25rem;
    text-align: center;
  }
</style>
