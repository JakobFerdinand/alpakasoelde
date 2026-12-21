<script lang="ts">
  // Einmalige Einrichtung der beiden Kassen-Personen. Die Namen stehen danach
  // nur in der Tabelle `personen`; Buchungen tragen sie als Text und darum
  // sind sie hier nicht mehr änderbar.
  import { apiRequest } from '../../utils/api';
  import { ANZAHL_KASSEN_PERSONEN } from '../../utils/kassenPersonen';

  let { onGespeichert }: { onGespeichert: (namen: string[]) => void } = $props();

  let namen = $state<string[]>(Array.from({ length: ANZAHL_KASSEN_PERSONEN }, () => ''));
  let fehler = $state('');
  let laeuft = $state(false);

  const fertig = $derived(namen.every((name) => name.trim() !== ''));

  async function speichern(event: SubmitEvent) {
    event.preventDefault();
    fehler = '';
    laeuft = true;
    const outcome = await apiRequest<string[]>('/api/personen', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ namen: namen.map((name) => name.trim()) }),
      fallback: 'Die Personen konnten nicht gespeichert werden.',
    });
    laeuft = false;
    if (outcome.ok && Array.isArray(outcome.data)) onGespeichert(outcome.data);
    else if (!outcome.ok && outcome.kind !== 'aborted') fehler = outcome.message;
  }
</script>

<form class="card einrichtung" onsubmit={speichern}>
  <h3>Personen einrichten</h3>
  <p class="hinweis">
    Die Kasse gehört zwei Personen. Die Namen werden einmal gespeichert und danach nicht mehr
    geändert, weil Buchungen sie tragen. Die erste Person erhält alte Kassenbewegungen ohne
    Zuordnung.
  </p>
  {#each namen as _, index (index)}
    <div class="form-field">
      <label for="person-{index}">Person {index + 1}</label>
      <input id="person-{index}" type="text" maxlength="100" bind:value={namen[index]} required />
    </div>
  {/each}
  {#if fehler}<p class="error">{fehler}</p>{/if}
  <button type="submit" class="ghost-button" disabled={!fertig || laeuft}>
    {laeuft ? 'Speichert …' : 'Speichern'}
  </button>
</form>

<style>
  .einrichtung {
    display: flex;
    flex-direction: column;
    gap: 1rem;
    max-width: 28rem;
  }
</style>
