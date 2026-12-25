<script lang="ts">
  import { onMount } from 'svelte';
  import FormField from '../ui/FormField.svelte';
  import Modal from '../ui/Modal.svelte';
  import { calculateAge } from '../../utils/formatters';
  import { apiRequest, RequestGate } from '../../utils/api';
  import { beiRueckkehr, istInstalliert } from '../../utils/pwa';

  type Alpaka = {
    id: string;
    geburtsdatum: string;
    imageUrl: string | null;
    name: string;
  };

  const MAX_FILE_SIZE = 15 * 1024 * 1024;

  const alpakaGate = new RequestGate();

  let alpakaModalOpen = $state(false);
  let eventModalOpen = $state(false);
  let alpacas = $state<Alpaka[]>([]);
  let loading = $state(true);

  let alpakaName = $state('');
  let alpakaGeburtsdatum = $state('');
  let photoFile = $state<File | null>(null);

  let eventType = $state('');
  let selectedAlpakaIds = $state<string[]>([]);
  let eventDate = $state('');
  let eventCost = $state('');
  let eventComment = $state('');
  let eventSubmitting = $state(false);

  let eventTypeSelect: HTMLSelectElement | undefined = $state();
  let eventAlpakasSelect: HTMLSelectElement | undefined = $state();
  let eventDateInput: HTMLInputElement | undefined = $state();

  const sortedAlpacas = $derived(alpacas.toSorted((a, b) => a.name.localeCompare(b.name)));

  function navigateToAlpaka(id: string) {
    const ziel = `/alpakas/detail?id=${encodeURIComponent(id)}`;
    // In der Homescreen-App ohne History-Eintrag, damit die linke Kante dem Drawer bleibt.
    if (istInstalliert) window.location.replace(ziel);
    else window.location.href = ziel;
  }

  function ensureAlpakaSelection() {
    if (selectedAlpakaIds.length === 0 && alpacas.length > 0) {
      selectedAlpakaIds = [alpacas[0].id];
    }
  }

  function openEventLightbox() {
    const today = new Date();
    const date = new Date(today.getTime() - today.getTimezoneOffset() * 60000);
    eventDate = date.toISOString().split('T')[0];
    ensureAlpakaSelection();
    eventModalOpen = true;
  }

  function onAddAlpakaSubmit(event: SubmitEvent) {
    if (photoFile && photoFile.size > MAX_FILE_SIZE) {
      event.preventDefault();
      alert(`File is too large. Maximum size is ${MAX_FILE_SIZE / (1024 * 1024)}MB.`);
    }
  }

  async function onAddEventSubmit(event: SubmitEvent) {
    event.preventDefault();
    if (!eventTypeSelect || !eventAlpakasSelect || !eventDateInput) return;

    if (!eventType) {
      eventTypeSelect.setCustomValidity('Bitte ein Ereignis auswählen.');
      eventTypeSelect.reportValidity();
      return;
    }
    eventTypeSelect.setCustomValidity('');

    if (selectedAlpakaIds.length === 0) {
      eventAlpakasSelect.setCustomValidity('Mindestens ein Alpaka auswählen.');
      eventAlpakasSelect.reportValidity();
      return;
    }
    eventAlpakasSelect.setCustomValidity('');

    if (!eventDate) {
      eventDateInput.setCustomValidity('Bitte ein Datum angeben.');
      eventDateInput.reportValidity();
      return;
    }
    eventDateInput.setCustomValidity('');

    const betrag = eventCost ? Number(eventCost) : 0;

    // Ereignisse sind Abrechnungs-Ausgaben mit Tierbezug; der Ereignistyp
    // dient als Kategorie, wenn Kosten anfallen.
    const payload = {
      art: 'ausgabe',
      datum: eventDate,
      bezeichnung: eventType,
      kategorie: betrag > 0 ? eventType : null,
      notiz: eventComment.trim() || null,
      alpakaIds: selectedAlpakaIds,
      betrag,
    };

    eventSubmitting = true;
    const outcome = await apiRequest<unknown>('/api/abrechnung', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
      fallback: 'Das Ereignis konnte nicht gespeichert werden.',
    });

    if (!outcome.ok) {
      if (outcome.kind !== 'aborted') {
        console.error('Fehler beim Speichern des Ereignisses', outcome);
        alert(outcome.message);
      }
    } else {
      eventType = '';
      selectedAlpakaIds = [];
      eventDate = '';
      eventCost = '';
      eventComment = '';
      eventModalOpen = false;
      alert('Ereignis erfolgreich gespeichert.');
    }

    eventSubmitting = false;
  }

  async function loadAlpakas(leise = false) {
    const signal = alpakaGate.start();
    if (!leise) loading = true;
    const outcome = await apiRequest<Alpaka[]>('/api/alpakas', { signal });
    if (!alpakaGate.isCurrent(signal)) return;
    if (outcome.ok) {
      alpacas = outcome.data;
    } else if (outcome.kind !== 'aborted') {
      console.error('Failed to load alpacas:', outcome.message);
    }
    loading = false;
  }

  onMount(() => {
    loadAlpakas();
    const abmelden = beiRueckkehr(() => loadAlpakas(true));
    return () => {
      abmelden();
      alpakaGate.dispose();
    };
  });
</script>

<section class="dashboard-alpaka section">
  <div class="container">
    <div class="alpaka-header">
      <h2>Alpakas</h2>
      <div class="alpaka-actions">
        <button
          id="add-event-toggle"
          class="add-btn"
          aria-label="Neues Ereignis erfassen"
          title="Ereignis erfassen"
          onclick={openEventLightbox}
        >
          <span aria-hidden="true">&#128197;</span>
        </button>
        <button
          id="add-alpaka-toggle"
          class="add-btn"
          aria-label="Neues Alpaka hinzufügen"
          onclick={() => (alpakaModalOpen = true)}
        >
          +
        </button>
      </div>
    </div>
    <table id="alpaka-table" class="alpaka-table">
      <thead>
        <tr>
          <th></th>
          <th>Name</th>
          <th>Alter</th>
        </tr>
      </thead>
      <tbody id="alpaka-list">
        {#if loading}
          <tr>
            <td colspan="3" class="alpaka-loading loading">Lade Daten...</td>
          </tr>
        {:else}
          {#each alpacas as alpaka}
            <tr
              class="alpaka-item"
              tabindex="0"
              role="link"
              aria-label={`Details für ${alpaka.name} anzeigen`}
              onclick={() => navigateToAlpaka(alpaka.id)}
              onkeydown={(event) => {
                if (event.key === 'Enter' || event.key === ' ') {
                  event.preventDefault();
                  navigateToAlpaka(alpaka.id);
                }
              }}
            >
              <td>
                {#if alpaka.imageUrl}
                  <img class="alpaka-profile-photo" src={alpaka.imageUrl} alt={alpaka.name} />
                {:else}
                  <div class="alpaka-profile-placeholder">
                    {alpaka.name.charAt(0).toUpperCase()}
                  </div>
                {/if}
              </td>
              <td class="alpaka-name">{alpaka.name}</td>
              <td class="alpaka-age">{calculateAge(alpaka.geburtsdatum)}</td>
            </tr>
          {/each}
        {/if}
      </tbody>
    </table>
  </div>

  <Modal bind:open={alpakaModalOpen} label="Neues Alpaka hinzufügen">
    <form
      id="add-alpaka-form"
      class="alpaka-form"
      method="post"
      action="/api/alpakas"
      enctype="multipart/form-data"
      onsubmit={onAddAlpakaSubmit}
    >
      <FormField label="Name" id="alpaka-name" required>
        <input
          id="alpaka-name"
          name="name"
          type="text"
          maxlength="100"
          required
          bind:value={alpakaName}
        />
      </FormField>
      <FormField label="Geburtsdatum" id="alpaka-geburtsdatum" required>
        <input
          id="alpaka-geburtsdatum"
          name="geburtsdatum"
          type="date"
          required
          bind:value={alpakaGeburtsdatum}
        />
      </FormField>
      <FormField label="Foto" id="alpaka-photo">
        <input
          id="alpaka-photo"
          name="photo"
          type="file"
          accept=".png,.jpg,.jpeg"
          onchange={(event) =>
            (photoFile = (event.currentTarget as HTMLInputElement).files?.[0] ?? null)}
        />
      </FormField>
      <button type="submit" class="primary-button">Neues Alpaka anlegen</button>
    </form>
  </Modal>

  <Modal bind:open={eventModalOpen} label="Neues Ereignis erfassen">
    <form id="add-event-form" class="alpaka-form" novalidate onsubmit={onAddEventSubmit}>
      <FormField label="Ereignis" id="event-type" required>
        <select
          id="event-type"
          name="eventType"
          required
          bind:value={eventType}
          bind:this={eventTypeSelect}
        >
          <option value="">Bitte auswählen</option>
          <option value="Entwurmen">Entwurmen</option>
          <option value="Nägel schneiden">Nägel schneiden</option>
          <option value="Scheren">Scheren</option>
          <option value="Impfen">Impfen</option>
          <option value="Gesundheitscheck">Gesundheitscheck</option>
          <option value="Heu kaufen">Heu kaufen</option>
          <option value="Sonstiges">Sonstiges</option>
        </select>
      </FormField>
      <FormField
        label="Alpakas"
        id="event-alpakas"
        hint={matchMedia('(pointer: coarse)').matches
          ? 'Mehrere Alpakas sind möglich.'
          : 'Mit gedrückter STRG/Cmd Taste mehrere Alpakas auswählen.'}
        required
      >
        <select
          id="event-alpakas"
          name="alpakaIds"
          multiple
          size="5"
          required
          bind:value={selectedAlpakaIds}
          bind:this={eventAlpakasSelect}
        >
          {#each sortedAlpacas as alpaka}
            <option value={alpaka.id}>{alpaka.name}</option>
          {/each}
        </select>
      </FormField>
      <FormField label="Datum" id="event-date" required>
        <input
          id="event-date"
          name="eventDate"
          type="date"
          required
          bind:value={eventDate}
          bind:this={eventDateInput}
        />
      </FormField>
      <FormField label="Kosten (optional)" id="event-cost">
        <input
          id="event-cost"
          name="cost"
          type="number"
          min="0"
          step="0.01"
          inputmode="decimal"
          placeholder="0,00"
          bind:value={eventCost}
        />
      </FormField>
      <FormField label="Notiz" id="event-comment">
        <textarea
          id="event-comment"
          name="comment"
          rows="3"
          placeholder="Details zum Ereignis"
          bind:value={eventComment}></textarea>
      </FormField>
      <button type="submit" class="primary-button" disabled={eventSubmitting}>
        Ereignis speichern
      </button>
    </form>
  </Modal>
</section>

<style>
  .dashboard-alpaka {
    background-color: var(--flaeche-himmelblau);
    color: var(--auf-himmelblau);
  }

  .alpaka-header {
    display: flex;
    justify-content: space-between;
    align-items: center;
    margin-bottom: 1.5rem;
  }

  .alpaka-table {
    width: 100%;
    border-collapse: collapse;
    background-color: var(--schurwolle);
    color: var(--taubenblau);
    border-radius: 0.5rem;
    overflow: hidden;
  }

  .alpaka-table th,
  .alpaka-table td {
    padding: 0.75rem 1rem;
    text-align: left;
    border-bottom: 1px solid var(--taubenblau);
  }

  .alpaka-table tr:last-child td {
    border-bottom: none;
  }

  /* Die Bildspalte nur so breit wie das Bild. */
  .alpaka-table th:first-child {
    width: 5rem;
  }

  .alpaka-name {
    font-weight: 600;
  }

  .alpaka-age {
    text-align: right;
    white-space: nowrap;
  }

  .alpaka-loading {
    text-align: center;
  }

  .alpaka-actions {
    display: flex;
    gap: 0.5rem;
  }

  .alpaka-form {
    display: flex;
    flex-direction: column;
    gap: 1.5rem;
  }

  .alpaka-item {
    transition: background-color 0.3s ease;
    cursor: pointer;
  }

  .alpaka-item:hover,
  .alpaka-item:focus-visible {
    background-color: var(--auwasser);
  }

  .alpaka-item:focus-visible {
    outline: 2px solid var(--weidegruen);
    outline-offset: -2px;
  }

  @media (max-width: 768px) {
    .alpaka-table {
      font-size: 0.9rem;
    }

    .alpaka-age {
      text-align: left;
    }
  }
</style>
