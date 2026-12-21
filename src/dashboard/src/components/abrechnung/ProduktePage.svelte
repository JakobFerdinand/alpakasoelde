<script lang="ts">
  // Eigene Seite für die Produktverwaltung (Stammdaten der Warenwirtschaft):
  // Produkte laden, anlegen und ändern; die Tabelle selbst ist Produkte.svelte.
  import { onMount } from 'svelte';
  import { apiRequest } from '../../utils/api';
  import { devProdukte } from '../../utils/devdaten';
  import { sortProdukte, type Produkt, type ProduktBuchung } from '../../utils/produkte';
  import Produkte from './Produkte.svelte';

  let produkte = $state<Produkt[] | null>(null);
  let fehler = $state('');
  let status = $state('');
  let statusIstFehler = $state(false);

  const statusAnzeigen = (nachricht: string, istFehler = false) => {
    status = nachricht;
    statusIstFehler = istFehler;
  };

  async function produkteLaden() {
    fehler = '';
    const outcome = await apiRequest<Produkt[]>('/api/produkte', {
      fallback: 'Die Produkte konnten nicht geladen werden.',
    });
    if (outcome.ok && Array.isArray(outcome.data)) {
      produkte = sortProdukte(outcome.data);
    } else if (!import.meta.env.PROD) {
      // Dev ohne API: Beispieldaten, damit die Seite bedienbar bleibt.
      produkte = devProdukte;
      statusAnzeigen('Beispieldaten — die API ist im Dev-Server nicht erreichbar.');
    } else if (outcome.ok || outcome.kind !== 'aborted') {
      fehler = 'Die Produkte konnten nicht geladen werden.';
    }
  }

  /** Legt ein Produkt an oder ändert es; null bei Erfolg, sonst die Fehlermeldung der API. */
  async function produktSpeichern(produkt: ProduktBuchung, id?: string): Promise<string | null> {
    const outcome = await apiRequest<Produkt>(
      id ? `/api/produkte/${encodeURIComponent(id)}` : '/api/produkte',
      {
        method: id ? 'PUT' : 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(produkt),
        fallback: 'Das Produkt konnte nicht gespeichert werden.',
      },
    );
    if (!outcome.ok) {
      if (outcome.kind === 'aborted') return 'Die Anfrage wurde abgebrochen.';
      console.error(outcome.message);
      statusAnzeigen(outcome.message, true);
      return outcome.message;
    }

    const gespeichert = outcome.data;
    produkte = sortProdukte(
      id
        ? (produkte ?? []).map((bestand) => (bestand.id === id ? gespeichert : bestand))
        : [...(produkte ?? []), gespeichert],
    );
    statusAnzeigen(
      id ? 'Produkt wurde aktualisiert.' : `Produkt "${gespeichert.name}" wurde angelegt.`,
    );
    return null;
  }

  onMount(produkteLaden);
</script>

<section class="section">
  <div class="container">
    <h2 class="titel">Produkte</h2>

    {#if status}
      <p class="status-message" class:error={statusIstFehler}>{status}</p>
    {/if}

    {#if produkte === null && fehler}
      <p class="error">{fehler}</p>
      <button type="button" class="ghost-button" onclick={produkteLaden}> Erneut versuchen </button>
    {:else}
      <Produkte {produkte} onSpeichern={produktSpeichern} />
    {/if}
  </div>
</section>

<style>
  .titel {
    margin: 0 0 1.25rem;
    text-align: left;
  }
</style>
