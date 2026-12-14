<!--
  PROTOTYPE Variante C „Dock": maximaler Inhalt.
  Keine Top-Bar – nur ein schwebender Seiten-Titel und Avatar-Button oben,
  unten mittig ein Dock-Pill, das ein Panel mit allen Bereichen aufklappt.
  Wegwerfen mit dem Prototyp.
-->
<script lang="ts">
  import {
    LayoutGrid,
    RotateCw,
    Globe,
    House,
    PawPrint,
    ReceiptEuro,
    Mail,
    Ticket,
    Sparkles,
    ChartLine,
    Users,
  } from '@lucide/svelte';
  import { groups, istAktiv } from './nav-data';
  import SettingsSheet from './SettingsSheet.svelte';

  const icons: Record<string, typeof House> = {
    '/': House,
    '/alpakas': PawPrint,
    '/gutscheine': Ticket,
    '/abrechnung': ReceiptEuro,
    '/assistent': Sparkles,
    '/website/messages': Mail,
    '/website/pageviews': ChartLine,
    '/website/sitzungen': Users,
  };

  let offen = $state(false);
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
  <!-- Variante C belegt unten Platz für das Dock. -->
  <style>
    :global(body) {
      padding-bottom: calc(5.5rem + env(safe-area-inset-bottom, 0px)) !important;
    }
  </style>
</svelte:head>

<div class="oben">
  <span class="titel">{titel}</span>
  <button type="button" class="rund" aria-label="Einstellungen" onclick={() => (settings = true)}>
    {#if userName}
      <img class="avatar" src={`https://github.com/${userName}.png`} alt="" />
    {:else}
      <span class="avatar leer"></span>
    {/if}
  </button>
</div>

<div class="dock">
  <button type="button" class="dock-btn" aria-expanded={offen} onclick={() => (offen = !offen)}>
    <LayoutGrid aria-hidden="true" />
    Menü
  </button>
</div>

{#if offen}
  <button type="button" class="backdrop" aria-label="Menü schließen" onclick={() => (offen = false)}
  ></button>
  <div class="panel" role="dialog" aria-label="Hauptnavigation">
    <div class="griff"></div>
    <div class="schnell">
      <button type="button" onclick={() => window.location.reload()}>
        <RotateCw aria-hidden="true" />
        Neu laden
      </button>
      <a href="https://alpakasoelde.at" target="_blank" rel="noopener">
        <Globe aria-hidden="true" />
        Zur App
      </a>
    </div>
    {#each groups as gruppe (gruppe.label)}
      <p class="gruppen-label">{gruppe.label}</p>
      <div class="kacheln">
        {#each gruppe.links as link (link.href)}
          {@const Icon = icons[link.href] ?? House}
          <a
            class="kachel"
            class:aktiv={istAktiv(link.href, pfad)}
            href={link.href}
            onclick={() => (offen = false)}
          >
            <Icon aria-hidden="true" />
            {link.label}
          </a>
        {/each}
      </div>
    {/each}
  </div>
{/if}

<SettingsSheet bind:open={settings} {userName} />

<style>
  .oben {
    position: sticky;
    top: 0;
    z-index: 900;
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 0.75rem;
    padding: 0.6rem 1rem;
    pointer-events: none;
  }
  .titel {
    pointer-events: auto;
    padding: 0.35rem 0.9rem;
    border-radius: 999px;
    background: var(--schurwolle);
    border: 1px solid color-mix(in srgb, var(--taubenblau) 20%, transparent);
    font-weight: 600;
    color: var(--schwarz);
    box-shadow: 0 2px 10px rgb(31 31 29 / 0.08);
  }
  .rund {
    pointer-events: auto;
    width: 2.5rem;
    height: 2.5rem;
    border-radius: 50%;
    border: 1px solid color-mix(in srgb, var(--taubenblau) 20%, transparent);
    background: var(--schurwolle);
    display: grid;
    place-items: center;
    padding: 0;
    cursor: pointer;
    box-shadow: 0 2px 10px rgb(31 31 29 / 0.08);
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
  .dock {
    position: fixed;
    left: 0;
    right: 0;
    bottom: calc(0.9rem + env(safe-area-inset-bottom, 0px));
    z-index: 1000;
    display: flex;
    justify-content: center;
    pointer-events: none;
  }
  .dock-btn {
    pointer-events: auto;
    display: flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.8rem 1.4rem;
    border-radius: 999px;
    border: none;
    background: var(--schwarz);
    color: var(--schurwolle);
    font: inherit;
    font-weight: 600;
    cursor: pointer;
    box-shadow: 0 6px 20px rgb(31 31 29 / 0.35);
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
  .panel {
    position: fixed;
    left: 0;
    right: 0;
    bottom: 0;
    z-index: 3000;
    max-height: 80vh;
    overflow-y: auto;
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
  .schnell {
    display: flex;
    gap: 0.5rem;
    margin-bottom: 0.5rem;
  }
  .schnell a,
  .schnell button {
    flex: 1;
    display: flex;
    align-items: center;
    justify-content: center;
    gap: 0.5rem;
    padding: 0.65rem;
    border-radius: 0.9rem;
    border: 1px solid color-mix(in srgb, var(--taubenblau) 20%, transparent);
    background: none;
    color: var(--taubenblau);
    font: inherit;
    font-weight: 600;
    text-decoration: none;
    cursor: pointer;
  }
  .gruppen-label {
    margin: 0.75rem 0 0.35rem;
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
    display: flex;
    align-items: center;
    gap: 0.6rem;
    padding: 0.8rem 0.75rem;
    background: var(--weiss);
    border-radius: 0.9rem;
    color: var(--taubenblau);
    font-weight: 600;
    text-decoration: none;
  }
  .kachel.aktiv {
    outline: 2px solid var(--backstein);
    color: var(--backstein);
  }
</style>
