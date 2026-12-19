<!--
  Knopf für die Navigation: wechselt bei jedem Tipp zwischen automatisch, hell und dunkel.
  Das Icon zeigt die aktuelle Wahl.
-->
<script lang="ts">
  import { Moon, Sun, SunMoon } from '@lucide/svelte';
  import { ladeDesign, naechstesDesign, speichereDesign, type Design } from '../../utils/design';

  let design = $state<Design>(ladeDesign());
  const label: Record<Design, string> = { automatisch: 'Automatisch', hell: 'Hell', dunkel: 'Dunkel' };

  function wechseln() {
    design = naechstesDesign(design);
    speichereDesign(design);
  }
</script>

<button
  type="button"
  class="design-btn"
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
</style>
