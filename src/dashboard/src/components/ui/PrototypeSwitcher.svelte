<script lang="ts">
  // PROTOTYPE: schwebende Varianten-Leiste, nur im Dev-Build. Wegwerfen.
  let { varianten, aktuell }: { varianten: { key: string; name: string }[]; aktuell: string } =
    $props();

  const wechseln = (richtung: number) => {
    const index = varianten.findIndex((v) => v.key === aktuell);
    const neu = varianten[(index + richtung + varianten.length) % varianten.length];
    const url = new URL(window.location.href);
    url.searchParams.set('variant', neu.key);
    window.history.replaceState(null, '', url);
    window.dispatchEvent(new PopStateEvent('popstate'));
  };

  const taste = (event: KeyboardEvent) => {
    const ziel = event.target as HTMLElement;
    if (ziel.closest('input, textarea, select, [contenteditable]')) return;
    if (event.key === 'ArrowLeft') wechseln(-1);
    if (event.key === 'ArrowRight') wechseln(1);
  };

  const name = $derived(varianten.find((v) => v.key === aktuell));
</script>

<svelte:window onkeydown={taste} />

{#if import.meta.env.DEV || new URLSearchParams(window.location.search).has('variant')}
  <div class="switcher">
    <button type="button" onclick={() => wechseln(-1)} aria-label="Vorherige Variante">←</button>
    <span>{aktuell}{name ? ` (${name.name})` : ''}</span>
    <button type="button" onclick={() => wechseln(1)} aria-label="Nächste Variante">→</button>
  </div>
{/if}

<style>
  .switcher {
    position: fixed;
    bottom: 1rem;
    left: 50%;
    transform: translateX(-50%);
    z-index: 1000;
    display: flex;
    align-items: center;
    gap: 0.75rem;
    padding: 0.4rem 0.6rem;
    border-radius: 999px;
    background: #1f1f1d;
    color: #fff;
    box-shadow: 0 4px 16px rgb(0 0 0 / 0.35);
    font:
      600 0.9rem system-ui,
      sans-serif;
    white-space: nowrap;
  }
  button {
    background: none;
    border: none;
    color: inherit;
    font-size: 1.2rem;
    cursor: pointer;
    padding: 0.2rem 0.6rem;
  }
</style>
