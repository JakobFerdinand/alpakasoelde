<!--
  PROTOTYPE: Umschalter für die drei Mobile-Nav-Varianten. Da die Seiten
  statisch gebaut sind, liest diese Komponente ?variant= selbst im Browser aus
  (client:only) und entfernt im Variant-Fall die normale Navbar. Ohne Parameter
  rendert sie nichts. Pfeile oder Pfeiltasten wechseln.
-->
<script lang="ts">
  import { onMount } from 'svelte';
  import { ArrowLeft, ArrowRight } from '@lucide/svelte';
  import MobileNavTabbar from './MobileNavTabbar.svelte';
  import MobileNavDrawer from './MobileNavDrawer.svelte';
  import MobileNavDock from './MobileNavDock.svelte';
  import { varianten, type Variante } from './nav-data';

  const variante = new URLSearchParams(window.location.search).get('variant');
  const aktiv: Variante | null =
    variante === 'A' || variante === 'B' || variante === 'C' ? variante : null;

  const reihenfolge: Variante[] = ['A', 'B', 'C'];

  function wechsel(richtung: number): void {
    if (!aktiv) return;
    const naechste =
      reihenfolge[
        (reihenfolge.indexOf(aktiv) + richtung + reihenfolge.length) % reihenfolge.length
      ];
    const url = new URL(window.location.href);
    url.searchParams.set('variant', naechste);
    window.location.href = url.toString();
  }

  function taste(e: KeyboardEvent): void {
    const fokus = document.activeElement as HTMLElement | null;
    if (
      fokus &&
      (fokus.tagName === 'INPUT' || fokus.tagName === 'TEXTAREA' || fokus.isContentEditable)
    )
      return;
    if (e.key === 'ArrowLeft') wechsel(-1);
    if (e.key === 'ArrowRight') wechsel(1);
  }

  // Interne Links kriegen den Variant-Parameter mit, damit die Variante beim
  // Navigieren nicht verloren geht (statische Seiten übernehmen nichts selbst).
  function linkFangen(e: MouseEvent): void {
    if (!aktiv) return;
    const a = (e.target as HTMLElement | null)?.closest('a[href]');
    if (!a) return;
    const href = a.getAttribute('href') ?? '';
    if (!href || href.startsWith('#') || /^(https?:)?\/\//.test(href) || href.startsWith('mailto:'))
      return;
    const url = new URL(href, window.location.href);
    if (url.origin !== window.location.origin) return;
    url.searchParams.set('variant', aktiv);
    a.setAttribute('href', url.pathname + url.search + url.hash);
  }

  onMount(() => {
    if (!aktiv) return;
    document.querySelector('.navbar')?.remove();
    document.addEventListener('click', linkFangen, true);
    return () => document.removeEventListener('click', linkFangen, true);
  });
</script>

<svelte:window onkeydown={taste} />

{#if aktiv === 'A'}
  <MobileNavTabbar />
{:else if aktiv === 'B'}
  <MobileNavDrawer />
{:else if aktiv === 'C'}
  <MobileNavDock />
{/if}

{#if aktiv}
  <div class="schalter" aria-label="Prototyp-Variante wechseln">
    <button type="button" aria-label="Vorherige Variante" onclick={() => wechsel(-1)}>
      <ArrowLeft aria-hidden="true" />
    </button>
    <span>{aktiv} · {varianten[aktiv].name}</span>
    <button type="button" aria-label="Nächste Variante" onclick={() => wechsel(1)}>
      <ArrowRight aria-hidden="true" />
    </button>
  </div>
{/if}

<style>
  .schalter {
    position: fixed;
    left: 50%;
    bottom: calc(6.25rem + env(safe-area-inset-bottom, 0px));
    transform: translateX(-50%);
    z-index: 5000;
    display: flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.35rem 0.6rem;
    border-radius: 999px;
    background: var(--schwarz);
    color: var(--schurwolle);
    font-size: 0.75rem;
    font-weight: 600;
    box-shadow: 0 6px 20px rgb(31 31 29 / 0.4);
  }
  .schalter button {
    display: grid;
    place-items: center;
    width: 1.75rem;
    height: 1.75rem;
    background: none;
    border: none;
    color: var(--bluetenhonig);
    cursor: pointer;
  }
</style>
