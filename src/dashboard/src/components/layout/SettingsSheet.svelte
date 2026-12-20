<!--
  Einstellungen als unten hochziehendes Sheet (iOS-Stil): Nutzerprofil,
  Mitteilungen, in der installierten App ein Neuladen und der Link zur öffentlichen Website.
-->
<script lang="ts">
  import { Globe, RotateCw, X } from '@lucide/svelte';
  import { istInstalliert } from '../../utils/pwa';
  import PushSchalter from './PushSchalter.svelte';

  let { open = $bindable(false), userName = '' }: { open?: boolean; userName?: string } = $props();

  $effect(() => {
    document.body.style.overflow = open ? 'hidden' : '';
    return () => {
      document.body.style.overflow = '';
    };
  });
</script>

<svelte:window onkeydown={(e) => open && e.key === 'Escape' && (open = false)} />

{#if open}
  <button
    type="button"
    class="backdrop"
    aria-label="Einstellungen schließen"
    onclick={() => (open = false)}
  ></button>
  <div class="sheet" role="dialog" aria-label="Einstellungen">
    <div class="griff"></div>
    <header>
      <h2>Einstellungen</h2>
      <button type="button" aria-label="Schließen" onclick={() => (open = false)}>
        <X aria-hidden="true" />
      </button>
    </header>
    <div class="nutzer">
      {#if userName}
        <img class="avatar" src={`https://github.com/${userName}.png`} alt={userName} />
      {:else}
        <span class="avatar leer"></span>
      {/if}
      <span class="name">{userName || 'Angemeldet'}</span>
    </div>
    <ul>
      {#if istInstalliert}
        <li>
          <button type="button" onclick={() => window.location.reload()}>
            <RotateCw aria-hidden="true" />
            Neu laden
          </button>
        </li>
      {/if}
      <li><PushSchalter /></li>
      <li>
        <a href="https://alpakasoelde.at" target="_blank" rel="noopener">
          <Globe aria-hidden="true" />
          Zur App
        </a>
      </li>
    </ul>
  </div>
{/if}

<style>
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
    margin-bottom: 0.75rem;
  }
  h2 {
    margin: 0;
    font-size: 1.05rem;
    font-weight: 600;
    color: var(--schwarz);
  }
  header button {
    display: grid;
    place-items: center;
    width: 2rem;
    height: 2rem;
    background: var(--weiss);
    border: none;
    border-radius: 50%;
    color: var(--taubenblau);
    cursor: pointer;
    padding: 0;
  }
  .nutzer {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    padding: 0.75rem;
    border-radius: 0.9rem;
    background: var(--weiss);
    margin-bottom: 0.5rem;
  }
  .avatar {
    width: 2.5rem;
    height: 2.5rem;
    border-radius: 50%;
  }
  .leer {
    display: inline-block;
    background: var(--himmelblau);
  }
  .name {
    font-weight: 600;
  }
  ul {
    list-style: none;
    margin: 0;
    padding: 0;
    display: flex;
    flex-direction: column;
    gap: 0.25rem;
  }
  ul a,
  ul button {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    width: 100%;
    padding: 0.8rem 0.75rem;
    background: none;
    border: none;
    border-radius: 0.9rem;
    color: var(--taubenblau);
    font: inherit;
    font-weight: 600;
    text-decoration: none;
    cursor: pointer;
    text-align: left;
  }
  ul a:hover,
  ul button:hover {
    background: var(--weiss);
  }
</style>
