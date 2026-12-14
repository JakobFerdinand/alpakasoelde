<!--
  PROTOTYPE Variante A „Tab-Leiste": ChatGPT-App-Stil.
  Schlanke Top-Bar (Marke + Seitentitel + Avatar) und feste Bottom-Tab-Bar mit
  vier Haupttabs und „Mehr"-Sheet für den Rest. Wegwerfen mit dem Prototyp.
-->
<script lang="ts">
  import { House, PawPrint, ReceiptEuro, Mail, LayoutGrid, Globe, X } from '@lucide/svelte';
  import { groups, istAktiv } from './nav-data';
  import SettingsSheet from './SettingsSheet.svelte';

  const tabs = [
    { href: '/', label: 'Übersicht', icon: House },
    { href: '/alpakas', label: 'Alpakas', icon: PawPrint },
    { href: '/abrechnung', label: 'Abrechnung', icon: ReceiptEuro },
    { href: '/website/messages', label: 'Nachrichten', icon: Mail },
  ];
  const tabHrefs = new Set(tabs.map((t) => t.href));
  const mehrGruppen = groups.map((g) => ({
    label: g.label,
    links: g.links.filter((l) => !tabHrefs.has(l.href)),
  }));

  let mehr = $state(false);
  let settings = $state(false);
  let userName = $state('');
  const pfad = window.location.pathname;
  const titel =
    groups.flatMap((g) => g.links).find((l) => istAktiv(l.href, pfad))?.label ?? 'Alpakasölde';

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

<svelte:head>
  <!-- Variante A belegt unten Platz für die Tab-Leiste. -->
  <style>
    :global(body) {
      padding-bottom: calc(4.25rem + env(safe-area-inset-bottom, 0px)) !important;
    }
  </style>
</svelte:head>

<header class="topbar">
  <img class="marke" src="/prototype-icons/icon-a.png" alt="" width="28" height="28" />
  <span class="titel">{titel}</span>
  <div class="aktionen">
    <a
      class="icon-btn"
      href="https://alpakasoelde.at"
      target="_blank"
      rel="noopener"
      aria-label="Zur App"
    >
      <Globe aria-hidden="true" />
    </a>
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
  </div>
</header>

<nav class="tabbar" aria-label="Hauptnavigation">
  {#each tabs as tab (tab.href)}
    {@const Icon = tab.icon}
    <a href={tab.href} class="tab" class:aktiv={istAktiv(tab.href, pfad)}>
      <Icon aria-hidden="true" />
      <span>{tab.label}</span>
    </a>
  {/each}
  <button type="button" class="tab" onclick={() => (mehr = true)}>
    <LayoutGrid aria-hidden="true" />
    <span>Mehr</span>
  </button>
</nav>

{#if mehr}
  <button type="button" class="backdrop" aria-label="Menü schließen" onclick={() => (mehr = false)}
  ></button>
  <div class="sheet" role="dialog" aria-label="Weitere Bereiche">
    <div class="griff"></div>
    <header>
      <h2>Weitere Bereiche</h2>
      <button type="button" class="icon-btn" aria-label="Schließen" onclick={() => (mehr = false)}>
        <X aria-hidden="true" />
      </button>
    </header>
    {#each mehrGruppen as gruppe (gruppe.label)}
      <p class="gruppen-label">{gruppe.label}</p>
      <div class="kacheln">
        {#each gruppe.links as link (link.href)}
          <a class="kachel" href={link.href} onclick={() => (mehr = false)}>{link.label}</a>
        {/each}
      </div>
    {/each}
  </div>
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
    background: color-mix(in srgb, var(--schurwolle) 88%, transparent);
    backdrop-filter: blur(10px);
  }
  .marke {
    border-radius: 0.45rem;
  }
  .titel {
    font-weight: 600;
    font-size: 1rem;
    color: var(--schwarz);
    flex: 1;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .aktionen {
    display: flex;
    align-items: center;
    gap: 0.4rem;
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
    text-decoration: none;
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
  .tabbar {
    position: fixed;
    left: 0;
    right: 0;
    bottom: 0;
    z-index: 1000;
    display: flex;
    padding: 0.4rem 0.5rem calc(0.4rem + env(safe-area-inset-bottom, 0px));
    background: color-mix(in srgb, var(--schurwolle) 92%, transparent);
    backdrop-filter: blur(10px);
    border-top: 1px solid color-mix(in srgb, var(--taubenblau) 18%, transparent);
  }
  .tab {
    flex: 1;
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 0.15rem;
    padding: 0.3rem 0;
    background: none;
    border: none;
    color: var(--taubenblau);
    font: inherit;
    font-size: 0.65rem;
    font-weight: 600;
    text-decoration: none;
    cursor: pointer;
  }
  :global(.tab svg) {
    width: 1.4rem;
    height: 1.4rem;
  }
  .tab.aktiv {
    color: var(--backstein);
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
  .sheet {
    position: fixed;
    left: 0;
    right: 0;
    bottom: 0;
    z-index: 3000;
    background: var(--schurwolle);
    border-radius: 1.25rem 1.25rem 0 0;
    padding: 0.5rem 1.25rem calc(1.25rem + env(safe-area-inset-bottom, 0px));
    box-shadow: 0 -8px 30px rgb(31 31 29 / 0.2);
    animation: hoch 180ms ease-out;
  }
  @keyframes hoch {
    from {
      transform: translateY(100%);
    }
    to {
      transform: translateY(0);
    }
  }
  .griff {
    width: 2.5rem;
    height: 0.3rem;
    border-radius: 999px;
    background: var(--himmelblau);
    margin: 0 auto 0.75rem;
  }
  header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-bottom: 0.5rem;
  }
  h2 {
    margin: 0;
    font-size: 1.05rem;
    font-weight: 600;
    color: var(--schwarz);
  }
  .gruppen-label {
    margin: 0.5rem 0 0.35rem;
    font-size: 0.65rem;
    font-weight: 700;
    text-transform: uppercase;
    letter-spacing: 0.08em;
    color: var(--weidegruen);
  }
  .kacheln {
    display: grid;
    grid-template-columns: repeat(2, 1fr);
    gap: 0.5rem;
  }
  .kachel {
    display: block;
    padding: 0.9rem 0.75rem;
    background: var(--weiss);
    border-radius: 0.9rem;
    color: var(--taubenblau);
    font-weight: 600;
    text-decoration: none;
  }
</style>
