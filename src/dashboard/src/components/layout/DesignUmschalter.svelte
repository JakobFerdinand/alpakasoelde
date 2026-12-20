<!--
  Knopf für die Navigation: wechselt bei jedem Tipp zwischen automatisch, hell und dunkel.
  Das Icon zeigt die aktuelle Wahl.
-->
<script lang="ts">
  import { Moon, Sun, SunMoon } from '@lucide/svelte';
  import { ladeDesign, naechstesDesign, speichereDesign, type Design } from '../../utils/design';

  /** `icon`: nur das Symbol (Desktop-Navbar); `zeile`: Zeile mit Beschriftung (Drawer auf dem Handy). */
  let { variante = 'icon' }: { variante?: 'icon' | 'zeile' } = $props();

  let design = $state<Design>(ladeDesign());
  const label: Record<Design, string> = { automatisch: 'Automatisch', hell: 'Hell', dunkel: 'Dunkel' };

  function wechseln() {
    design = naechstesDesign(design);
    speichereDesign(design);
  }
</script>

<button
  type="button"
  class={variante === 'zeile' ? 'design-zeile' : 'design-btn'}
  aria-label={`Design: ${label[design]} – zum Wechseln tippen`}
  title={`Design: ${label[design]}`}
  onclick={wechseln}
>
  {#if design === 'hell'}
    <Sun aria-hidden="true" />
  {:else if design === 'dunkel'}
    <Moon aria-hidden="true" />
  {:else}
    <SunMoon aria-hidden="true" />
  {/if}
  {#if variante === 'zeile'}Design: {label[design]}{/if}
</button>

<style>
  .design-btn {
    display: grid;
    place-items: center;
    width: 2.75rem;
    height: 2.75rem;
    padding: 0;
    background: none;
    border: none;
    color: var(--taubenblau);
    cursor: pointer;
  }
  .design-zeile {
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
    cursor: pointer;
    text-align: left;
  }
  .design-zeile:hover {
    background: var(--weiss);
  }
</style>
