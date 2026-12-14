<!--
  PROTOTYPE: Umschalter für die drei Mobile-Nav-Varianten, nur aktiv wenn
  ?variant=A|B|C gesetzt ist (DashboardLayout.astro mountet dieses Element nur
  dann statt der normalen Navbar). Pfeile oder Pfeiltasten wechseln.
-->
<script lang="ts">
  import { ArrowLeft, ArrowRight } from '@lucide/svelte';
  import MobileNavTabbar from './MobileNavTabbar.svelte';
  import MobileNavDrawer from './MobileNavDrawer.svelte';
  import MobileNavDock from './MobileNavDock.svelte';
  import { varianten, type Variante } from './nav-data';

  let { variant }: { variant: Variante } = $props();

  const reihenfolge: Variante[] = ['A', 'B', 'C'];

  function wechsel(richtung: number): void {
    const naechste =
      reihenfolge[
        (reihenfolge.indexOf(variant) + richtung + reihenfolge.length) % reihenfolge.length
      ];
    const url = new URL(window.location.href);
    url.searchParams.set('variant', naechste);
    window.location.href = url.toString();
  }

  function taste(e: KeyboardEvent): void {
    const aktiv = document.activeElement as HTMLElement | null;
    if (
      aktiv &&
      (aktiv.tagName === 'INPUT' || aktiv.tagName === 'TEXTAREA' || aktiv.isContentEditable)
    )
      return;
    if (e.key === 'ArrowLeft') wechsel(-1);
    if (e.key === 'ArrowRight') wechsel(1);
  }
</script>

<svelte:window onkeydown={taste} />

{#if variant === 'A'}
  <MobileNavTabbar />
{:else if variant === 'B'}
  <MobileNavDrawer />
{:else if variant === 'C'}
  <MobileNavDock />
{/if}

<div class="schalter" aria-label="Prototyp-Variante wechseln">
  <button type="button" aria-label="Vorherige Variante" onclick={() => wechsel(-1)}>
    <ArrowLeft aria-hidden="true" />
  </button>
  <span>{variant} · {varianten[variant].name}</span>
  <button type="button" aria-label="Nächste Variante" onclick={() => wechsel(1)}>
    <ArrowRight aria-hidden="true" />
  </button>
</div>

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
