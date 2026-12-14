<!--
  PROTOTYPE Variante B „Drawer": Claude-App-Stil.
  Hamburger oben links, Slide-in-Drawer mit gruppierten Bereichen,
  Seitentitel mittig, Avatar oben rechts. In der installierten App öffnet
  zusätzlich ein Wisch von der linken Kante (OpenCode-Stil) den Drawer.
  Wegwerfen mit dem Prototyp.
-->
<script lang="ts">
  import { onMount } from 'svelte';
  import { Menu, RotateCw, Globe, ChevronRight, X } from '@lucide/svelte';
  import { groups, istAktiv, varianten } from './nav-data';
  import SettingsSheet from './SettingsSheet.svelte';

  let offen = $state(false);
  let settings = $state(false);
  let userName = $state('');
  const pfad = window.location.pathname;
  const titel =
    groups.flatMap((g) => g.links).find((l) => istAktiv(l.href, pfad))?.label ?? 'Alpakasölde';
  const marke = varianten.B.icon;

  // Nur in der installierten App: im Browser gehört die linke Kante der
  // Safari-Zurück-Geste, dort bleibt es beim Hamburger-Button.
  const installiert =
    window.matchMedia('(display-mode: standalone)').matches ||
    (navigator as Navigator & { standalone?: boolean }).standalone === true;

  // Kantenwisch: Finger am linken Rand nach rechts ziehen, Drawer folgt live.
  const breite = Math.min(320, window.innerWidth * 0.84);
  const kante = 28; // Startzone am linken Rand in px
  let startX = 0;
  let startY = 0;
  let zieht = $state(false); // horizontaler Kanten-Drag erkannt
  let zieh = $state(0); // gezogene Strecke in px
  let geradeGezogen = false; // Hintergrund-Klick direkt nach dem Wisch schlucken

  function touchStart(e: TouchEvent): void {
    if (!installiert || offen) return;
    startX = e.touches[0].clientX;
    startY = e.touches[0].clientY;
    zieht = false;
    zieh = 0;
  }

  function touchMove(e: TouchEvent): void {
    if (!installiert || offen) return;
    const dx = e.touches[0].clientX - startX;
    const dy = e.touches[0].clientY - startY;
    if (!zieht && startX <= kante && dx > 18 && Math.abs(dx) > Math.abs(dy) * 1.4) zieht = true;
    if (zieht) zieh = Math.max(0, Math.min(dx, breite));
  }

  function touchEnd(): void {
    if (!installiert) return;
    if (zieht) {
      offen = zieh > breite * 0.25;
      geradeGezogen = true;
    }
    zieh = 0;
    zieht = false;
  }

  onMount(() => {
    if (!installiert) return;
    window.addEventListener('touchstart', touchStart, { passive: true });
    window.addEventListener('touchmove', touchMove, { passive: true });
    window.addEventListener('touchend', touchEnd, { passive: true });
    return () => {
      window.removeEventListener('touchstart', touchStart);
      window.removeEventListener('touchmove', touchMove);
      window.removeEventListener('touchend', touchEnd);
    };
  });

  async function loadUser(): Promise<void> {
    try {
      const res = await fetch('/.auth/me');
      if (!res.ok) return;
      const data = await res.json();
      userName = data.clientPrincipal?.userDetails || '';
    } catch {
      /* ignore */
    }
  }
  loadUser();
</script>

<header class="topbar">
  <button type="button" class="icon-btn" aria-label="Menü öffnen" onclick={() => (offen = true)}>
    <Menu aria-hidden="true" />
  </button>
  <span class="titel">{titel}</span>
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
    class="backdrop"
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
      <img class="marke" src={marke} alt="" width="34" height="34" />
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
    {#each groups as gruppe (gruppe.label)}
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
              <ChevronRight aria-hidden="true" />
            </a>
          </li>
        {/each}
      </ul>
    {/each}
    <div class="fuss">
      <div class="user">
        {#if userName}
          <img class="avatar" src={`https://github.com/${userName}.png`} alt="" />
        {:else}
          <span class="avatar leer"></span>
        {/if}
        <span class="name">{userName || 'Angemeldet'}</span>
      </div>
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
      <a class="zeile" href="https://alpakasoelde.at" target="_blank" rel="noopener">
        <Globe aria-hidden="true" />
        Zur App
      </a>
    </div>
  </nav>
{/if}

<SettingsSheet bind:open={settings} {userName} />

<style>
  .topbar {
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
  .backdrop {
    position: fixed;
    inset: 0;
    z-index: 2999;
    background: rgb(31 31 29 / 0.4);
    border: none;
    padding: 0;
    cursor: default;
  }
  /* Während des Ziehens darf der Hintergrund keine Berührung konsumieren. */
  .backdrop.zieht {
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
  .user {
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
</style>
