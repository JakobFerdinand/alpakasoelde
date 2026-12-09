<script lang="ts">
  // PROTOTYPE (wegwerfbar): Schwebende Leiste zum Umschalten der
  // Abrechnungs-Varianten über ?variant= und die Pfeiltasten.
  export type Variante = { key: string; name: string };

  let {
    varianten,
    current,
    cycle,
  }: {
    varianten: Variante[];
    current: string;
    cycle: (richtung: 1 | -1) => void;
  } = $props();

  const aktuellerName = $derived(
    varianten.find((variante) => variante.key === current)?.name ?? current,
  );
</script>

<div class="switcher" role="group" aria-label="Prototyp-Variante wählen">
  <button type="button" aria-label="Vorherige Variante" onclick={() => cycle(-1)}>←</button>
  <span class="label">
    <strong>{current.toUpperCase()}</strong> ({aktuellerName})
  </span>
  <button type="button" aria-label="Nächste Variante" onclick={() => cycle(1)}>→</button>
</div>

<style>
  .switcher {
    position: fixed;
    bottom: 1rem;
    left: 50%;
    transform: translateX(-50%);
    display: flex;
    align-items: center;
    gap: 0.75rem;
    background-color: var(--schwarz);
    color: var(--schurwolle);
    padding: 0.5rem 0.9rem;
    border-radius: 999px;
    box-shadow: 0 6px 20px rgba(0, 0, 0, 0.35);
    z-index: 900;
    font-size: 0.95rem;
  }

  .switcher button {
    background: none;
    border: none;
    color: var(--bluetenhonig);
    font-size: 1.2rem;
    cursor: pointer;
    padding: 0 0.4rem;
    line-height: 1;
  }

  .switcher button:hover {
    color: var(--schurwolle);
  }

  .label {
    white-space: nowrap;
  }

  .label strong {
    color: var(--bluetenhonig);
    font-weight: 700;
  }
</style>
