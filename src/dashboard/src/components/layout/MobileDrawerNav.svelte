<!--
  Mobile Navigation als Drawer (Claude-App-Stil): kompakte Leiste mit
  Hamburger, Seitentitel und Avatar, Drawer mit gruppierten Bereichen und
  Nutzer-Fuß. In der installierten App öffnet zusätzlich ein Wisch von der
  linken Kante den Drawer; im Browser gehört die Kante der Safari-Zurück-
  Geste, dort bleibt es beim Hamburger-Button.
-->
<script lang="ts">
  import { ungelesen } from '../../utils/ungelesen';
  import { onMount } from 'svelte';
  import { ChevronRight, Globe, Menu, RotateCw, X } from '@lucide/svelte';
  import Logo from '../../images/AS_Symbolik_Backstein.svg?url';
  import { istAktiv, titelFür, gruppen } from './nav-links';
  import DesignUmschalter from './DesignUmschalter.svelte';
  import SettingsSheet from './SettingsSheet.svelte';
  import { istInstalliert } from '../../utils/pwa';

  let offen = $state(false);
  let settings = $state(false);
  let userName = $state('');

  let pfad = $state(window.location.pathname);

  $effect(() => {
    document.body.style.overflow = offen ? 'hidden' : '';
    return () => {
      document.body.style.overflow = '';
    };
  });

  // Kantenwisch: Finger am linken Rand nach rechts ziehen, Drawer folgt live
  // und öffnet ab einem Viertel der Drawer-Breite, sonst schließt er wieder.
  const breite = Math.min(320, window.innerWidth * 0.84);
  const kantenZone = 28; // Startzone am linken Rand in px
  let startX = 0;
  let startY = 0;
  let zieht = $state(false); // horizontaler Kanten-Drag erkannt
  let zieh = $state(0); // gezogene Strecke in px
  let geradeGezogen = false; // Hintergrund-Klick direkt nach dem Wisch schlucken

  function touchStart(e: TouchEvent): void {
    if (offen) return;
    startX = e.touches[0].clientX;
    startY = e.touches[0].clientY;
    zieht = false;
    zieh = 0;
  }

  function touchMove(e: TouchEvent): void {
    if (offen) return;
    const dx = e.touches[0].clientX - startX;
    const dy = e.touches[0].clientY - startY;
    if (!zieht && startX <= kantenZone && dx > 18 && Math.abs(dx) > Math.abs(dy) * 1.4) {
      zieht = true;
    }
    if (zieht) zieh = Math.max(0, Math.min(dx, breite));
  }

  function touchEnd(): void {
    if (zieht) {
      offen = zieh > breite * 0.25;
      geradeGezogen = true;
    }
    zieh = 0;
    zieht = false;
  }

  onMount(() => {
    const aktualisierePfad = () => (pfad = window.location.pathname);
    window.addEventListener('popstate', aktualisierePfad);
    if (!istInstalliert) return () => window.removeEventListener('popstate', aktualisierePfad);
    window.addEventListener('touchstart', touchStart, { passive: true });
    window.addEventListener('touchmove', touchMove, { passive: true });
    window.addEventListener('touchend', touchEnd, { passive: true });
    return () => {
      window.removeEventListener('touchstart', touchStart);
      window.removeEventListener('touchmove', touchMove);
      window.removeEventListener('touchend', touchEnd);
      window.removeEventListener('popstate', aktualisierePfad);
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
      settings = false;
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
  <button
    type="button"
    class="icon-btn"
    aria-label="Einstellungen"
    onclick={() => (settings = true)}
  >
    {#if userName}
      <img class="avatar" src={`https://github.com/${userName}.png`} alt="" />
    {:else}
      <span class="avatar leer"></span>
    {/if}
  </button>
</header>

{#if offen || zieh > 0}
  <button
    type="button"
    class="hintergrund"
    class:zieht={zieht && !offen}
    style={`opacity:${offen ? 1 : (0.85 * zieh) / breite}`}
    aria-label="Menü schließen"
    onclick={() => {
      if (geradeGezogen) {
        geradeGezogen = false;
        return;
      }
      offen = false;
    }}
  ></button>
  <nav
    class="drawer"
    class:ohne-uebergang={zieht}
    style={`transform: translateX(${offen ? 0 : zieh - breite}px)`}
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

<SettingsSheet bind:open={settings} {userName} />

<style>
  .leiste {
    position: sticky;
    top: 0;
    z-index: 1000;
    display: flex;
    align-items: center;
    gap: 0.6rem;
    padding: 0.6rem 1rem;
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
    padding: 0.75rem 1rem calc(1rem + env(safe-area-inset-bottom, 0px));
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

  /* Nur auf dem Handy; auf dem Desktop zeigt die Navbar (client:only). */
  @media (min-width: 769px) {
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
