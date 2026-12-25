<script lang="ts">
  import { onMount } from 'svelte';
  import {
    ArrowDown,
    ArrowUp,
    ArrowUpDown,
    CheckCheck,
    Mail,
    MailOpen,
    MailX,
    ShieldAlert,
    Trash2,
  } from '@lucide/svelte';
  import MessageCell from './MessageCell.svelte';
  import { formatTimestamp } from '../../utils/formatters';
  import { apiRequest, RequestGate } from '../../utils/api';
  import { beiRueckkehr } from '../../utils/pwa';
  import {
    anliegenLabel,
    anliegenOptionen,
    anzeigeName,
    hatAnliegen,
    istUngelesen,
    mailHref,
    normalizeMessages,
    telHref,
    type Message,
  } from '../../utils/messages';
  import { uebernimmUngelesen } from '../../utils/ungelesen';

  type FilterKey = 'all' | 'unread' | 'legit' | 'spam';
  type SortKey = 'name' | 'message' | 'email' | 'phone' | 'timestamp';
  type SortDir = 'asc' | 'desc';

  const columnCount = 7;
  const collator = new Intl.Collator('de', { sensitivity: 'base', numeric: true });
  const oldMessageAgeMs = 6 * 30 * 24 * 60 * 60 * 1000;

  let messages = $state<Message[]>([]);
  let loading = $state(true);
  let error = $state('');
  let filter = $state<FilterKey>('all');
  let anliegen = $state('');
  let sortKey = $state<SortKey>('timestamp');
  let sortDir = $state<SortDir>('desc');
  let offen = $state<Record<string, boolean>>({});

  const sortOptions: { key: SortKey; label: string }[] = [
    { key: 'timestamp', label: 'Zeitpunkt' },
    { key: 'name', label: 'Name' },
    { key: 'message', label: 'Nachricht' },
    { key: 'email', label: 'Email' },
    { key: 'phone', label: 'Telefon' },
  ];

  function onSortSelect(event: Event) {
    const key = (event.currentTarget as HTMLSelectElement).value as SortKey;
    sortKey = key;
    sortDir = key === 'timestamp' ? 'desc' : 'asc';
  }

  const isOldMessage = (message: Message): boolean =>
    new Date(message.timestamp).getTime() < Date.now() - oldMessageAgeMs;

  function matchesFilter(message: Message): boolean {
    if (filter === 'spam') return message.isSpam;
    if (filter === 'unread') return istUngelesen(message);
    if (filter === 'legit') return !message.isSpam;
    return true;
  }

  function compareMessages(a: Message, b: Message): number {
    let result: number;
    switch (sortKey) {
      case 'name':
        result = collator.compare(a.name, b.name);
        break;
      case 'message':
        result = collator.compare(a.message, b.message);
        break;
      case 'email':
        result = collator.compare(a.email, b.email);
        break;
      case 'phone':
        result = collator.compare(a.phone, b.phone);
        break;
      case 'timestamp':
        result = new Date(a.timestamp).getTime() - new Date(b.timestamp).getTime();
        break;
    }
    return sortDir === 'asc' ? result : -result;
  }

  const visible = $derived(
    messages.filter((m) => matchesFilter(m) && hatAnliegen(m, anliegen)).sort(compareMessages),
  );
  const spamCount = $derived(messages.filter((m) => m.isSpam).length);
  const unreadCount = $derived(messages.filter(istUngelesen).length);
  const summary = $derived(
    messages.length === 0
      ? ''
      : [
          `${messages.length} Nachrichten`,
          unreadCount > 0 ? `${unreadCount} ungelesen` : 'alle gelesen',
          spamCount > 0 ? `${spamCount} Spam` : 'kein Spam',
        ].join(' · '),
  );
  const emptyText = $derived(
    anliegen
      ? 'Keine Nachrichten mit diesem Anliegen.'
      : filter === 'spam'
        ? 'Keine Spam-Nachrichten vorhanden.'
        : filter === 'unread'
          ? 'Keine ungelesenen Nachrichten.'
          : filter === 'legit'
            ? 'Keine gesendeten Nachrichten vorhanden.'
            : 'Keine Nachrichten gefunden.',
  );

  function toggleSort(key: SortKey) {
    if (key === sortKey) {
      sortDir = sortDir === 'asc' ? 'desc' : 'asc';
    } else {
      sortKey = key;
      sortDir = key === 'timestamp' ? 'desc' : 'asc';
    }
  }

  function sortDirFor(key: SortKey): 'ascending' | 'descending' | undefined {
    if (key !== sortKey) return undefined;
    return sortDir === 'asc' ? 'ascending' : 'descending';
  }

  const listGate = new RequestGate();

  // Zähler in der Navigation und Badge am Homescreen-Icon folgen der Liste.
  $effect(() => {
    if (!loading) uebernimmUngelesen(unreadCount);
  });

  async function setRead(message: Message, read: boolean) {
    const vorher = message.isRead;
    messages = messages.map((m) => (m.id === message.id ? { ...m, isRead: read } : m));

    const outcome = await apiRequest(`/api/messages/${message.id}/read`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ read }),
      fallback: 'Nachricht konnte nicht markiert werden.',
    });
    if (!outcome.ok) {
      console.error('Failed to mark message', message.id, outcome);
      messages = messages.map((m) => (m.id === message.id ? { ...m, isRead: vorher } : m));
    }
  }

  async function markAllRead() {
    const outcome = await apiRequest('/api/messages/read-all', {
      method: 'POST',
      fallback: 'Nachrichten konnten nicht markiert werden.',
    });
    if (!outcome.ok) {
      console.error('Failed to mark all messages as read', outcome);
      return;
    }
    messages = messages.map((m) => (m.isSpam ? m : { ...m, isRead: true }));
  }

  async function deleteMessage(id: string) {
    const confirmed = window.confirm('Möchten Sie diese Nachricht wirklich löschen?');
    if (!confirmed) return;

    const outcome = await apiRequest(`/api/messages/${id}`, {
      method: 'DELETE',
      fallback: 'Nachricht konnte nicht gelöscht werden.',
    });
    // 404: die Nachricht ist schon gelöscht, etwa auf einem anderen Gerät.
    if (!outcome.ok && !(outcome.kind === 'status' && outcome.status === 404)) {
      console.error('Failed to delete message', id, outcome);
      return;
    }
    messages = messages.filter((m) => m.id !== id);
  }

  async function loadMessages(leise = false) {
    const signal = listGate.start();
    if (!leise) {
      loading = true;
      error = '';
    }
    const outcome = await apiRequest<unknown>('/api/messages', {
      signal,
      fallback: 'Nachrichten konnten nicht geladen werden.',
    });
    if (!listGate.isCurrent(signal)) return;
    if (outcome.ok) {
      messages = normalizeMessages(outcome.data);
    } else if (outcome.kind !== 'aborted') {
      console.error(outcome.message);
      if (!leise) error = outcome.message;
    }
    loading = false;
  }

  onMount(() => {
    loadMessages();
    const abmelden = beiRueckkehr(() => loadMessages(true));
    return () => {
      abmelden();
      listGate.dispose();
    };
  });
</script>

{#snippet kennzeichen(message: Message)}
  {#if message.spamUnsicher || anliegenLabel(message.anliegen) || message.dringend}
    <span class="kennzeichen">
      {#if message.spamUnsicher}
        <span class="badge badge-backstein">Vielleicht Spam</span>
      {/if}
      {#if anliegenLabel(message.anliegen)}
        <span class="badge badge-himmelblau">{anliegenLabel(message.anliegen)}</span>
      {/if}
      {#if message.dringend}
        <span class="badge badge-backstein">Dringend</span>
      {/if}
    </span>
  {/if}
{/snippet}

<section class="dashboard-page section">
  <div class="container">
    <h2>Eingegangene Nachrichten</h2>
    <div class="toolbar">
      <div class="filter-group" role="group" aria-label="Nachrichten filtern">
        {#each ['all', 'unread', 'legit', 'spam'] as FilterKey[] as key (key)}
          <button
            type="button"
            class="filter-button"
            class:is-active={filter === key}
            aria-pressed={filter === key}
            onclick={() => (filter = key)}
          >
            {key === 'all'
              ? 'Alle'
              : key === 'unread'
                ? 'Ungelesen'
                : key === 'legit'
                  ? 'Gesendet'
                  : 'Spam'}
          </button>
        {/each}
      </div>
      <select class="feld" aria-label="Nach Anliegen filtern" bind:value={anliegen}>
        <option value="">Alle Anliegen</option>
        {#each anliegenOptionen as option (option.wert)}
          <option value={option.wert}>{option.label}</option>
        {/each}
      </select>
      <p id="message-summary" class="message-summary" aria-live="polite">{summary}</p>
      {#if unreadCount > 0}
        <button type="button" class="filter-button read-all" onclick={markAllRead}>
          <CheckCheck class="read-all-icon" aria-hidden="true" />
          Alle gelesen
        </button>
      {/if}
    </div>
    <div class="sort-bar">
      <label for="message-sort">Sortieren nach</label>
      <select id="message-sort" class="feld" value={sortKey} onchange={onSortSelect}>
        {#each sortOptions as option (option.key)}
          <option value={option.key}>{option.label}</option>
        {/each}
      </select>
      <button
        type="button"
        class="icon-button"
        aria-label={sortDir === 'asc' ? 'Aufsteigend sortiert' : 'Absteigend sortiert'}
        title={sortDir === 'asc' ? 'Aufsteigend' : 'Absteigend'}
        onclick={() => (sortDir = sortDir === 'asc' ? 'desc' : 'asc')}
      >
        {#if sortDir === 'asc'}
          <ArrowUp class="delete-icon" aria-hidden="true" />
        {:else}
          <ArrowDown class="delete-icon" aria-hidden="true" />
        {/if}
      </button>
    </div>
    <div class="message-cards">
      {#if loading}
        <p class="cards-status">Lade Nachrichten...</p>
      {:else if error}
        <p class="cards-status error">{error}</p>
      {:else if visible.length === 0}
        <p class="cards-status">{emptyText}</p>
      {:else}
        <ul class="card-list">
          {#each visible as message (message.id)}
            {@const mail = mailHref(message.email)}
            {@const tel = telHref(message.phone)}
            <li
              class="message-card"
              class:is-spam={message.isSpam}
              class:is-old={isOldMessage(message)}
              class:is-unread={istUngelesen(message)}
              class:is-open={offen[message.id]}
            >
              <button
                type="button"
                class="card-main"
                aria-expanded={offen[message.id] === true}
                onclick={() => (offen[message.id] = !offen[message.id])}
              >
                <span class="card-head">
                  <span class="card-name">{anzeigeName(message.name)}</span>
                  <span class="card-markers">
                    {#if istUngelesen(message)}
                      <span class="marker marker-unread" role="img" aria-label="Ungelesen">
                        <Mail class="marker-svg" aria-hidden="true" />
                      </span>
                    {/if}
                    {#if message.isSpam}
                      <span class="marker marker-spam" role="img" aria-label="Als Spam eingestuft">
                        <ShieldAlert class="marker-svg" aria-hidden="true" />
                      </span>
                    {/if}
                    {#if isOldMessage(message)}
                      <span class="marker marker-old" role="img" aria-label="Älter als 6 Monate">
                        <MailX class="marker-svg" aria-hidden="true" />
                      </span>
                    {/if}
                  </span>
                </span>
                <span class="card-time">{formatTimestamp(message.timestamp)}</span>
                {@render kennzeichen(message)}
                <span class="card-text">{message.message || '–'}</span>
              </button>
              <div class="card-foot">
                <div class="card-contacts">
                  {#if mail}
                    <a href={mail}>{message.email}</a>
                  {:else if message.email}
                    <span>{message.email}</span>
                  {/if}
                  {#if tel}
                    <a href={tel}>{message.phone}</a>
                  {:else if message.phone}
                    <span>{message.phone}</span>
                  {/if}
                </div>
                <div class="card-actions">
                  <button
                    type="button"
                    class="icon-button"
                    aria-label={message.isRead
                      ? 'Als ungelesen markieren'
                      : 'Als gelesen markieren'}
                    onclick={() => setRead(message, !message.isRead)}
                  >
                    {#if message.isRead}
                      <Mail class="delete-icon" aria-hidden="true" />
                    {:else}
                      <MailOpen class="delete-icon" aria-hidden="true" />
                    {/if}
                  </button>
                  <button
                    type="button"
                    class="icon-button"
                    aria-label="Nachricht löschen"
                    onclick={() => deleteMessage(message.id)}
                  >
                    <Trash2 class="delete-icon" aria-hidden="true" />
                  </button>
                </div>
              </div>
            </li>
          {/each}
        </ul>
      {/if}
    </div>
    <div class="table-wrapper">
      <table class="message-table data-table">
        <thead>
          <tr>
            <th scope="col" class="marker-header" aria-label="Markierungen"></th>
            <th scope="col" aria-sort={sortDirFor('name')}>
              <button type="button" class="sort-button" onclick={() => toggleSort('name')}>
                Name
                <span class="sort-icon" aria-hidden="true">
                  {#if sortKey === 'name'}
                    {#if sortDir === 'asc'}
                      <ArrowUp class="sort-icon-svg" />
                    {:else}
                      <ArrowDown class="sort-icon-svg" />
                    {/if}
                  {:else}
                    <ArrowUpDown class="sort-icon-svg" />
                  {/if}
                </span>
              </button>
            </th>
            <th scope="col" aria-sort={sortDirFor('message')}>
              <button type="button" class="sort-button" onclick={() => toggleSort('message')}>
                Nachricht
                <span class="sort-icon" aria-hidden="true">
                  {#if sortKey === 'message'}
                    {#if sortDir === 'asc'}
                      <ArrowUp class="sort-icon-svg" />
                    {:else}
                      <ArrowDown class="sort-icon-svg" />
                    {/if}
                  {:else}
                    <ArrowUpDown class="sort-icon-svg" />
                  {/if}
                </span>
              </button>
            </th>
            <th scope="col" aria-sort={sortDirFor('email')}>
              <button type="button" class="sort-button" onclick={() => toggleSort('email')}>
                Email
                <span class="sort-icon" aria-hidden="true">
                  {#if sortKey === 'email'}
                    {#if sortDir === 'asc'}
                      <ArrowUp class="sort-icon-svg" />
                    {:else}
                      <ArrowDown class="sort-icon-svg" />
                    {/if}
                  {:else}
                    <ArrowUpDown class="sort-icon-svg" />
                  {/if}
                </span>
              </button>
            </th>
            <th scope="col" aria-sort={sortDirFor('phone')}>
              <button type="button" class="sort-button" onclick={() => toggleSort('phone')}>
                Telefon
                <span class="sort-icon" aria-hidden="true">
                  {#if sortKey === 'phone'}
                    {#if sortDir === 'asc'}
                      <ArrowUp class="sort-icon-svg" />
                    {:else}
                      <ArrowDown class="sort-icon-svg" />
                    {/if}
                  {:else}
                    <ArrowUpDown class="sort-icon-svg" />
                  {/if}
                </span>
              </button>
            </th>
            <th scope="col" aria-sort={sortDirFor('timestamp')}>
              <button type="button" class="sort-button" onclick={() => toggleSort('timestamp')}>
                Zeitpunkt
                <span class="sort-icon" aria-hidden="true">
                  {#if sortKey === 'timestamp'}
                    {#if sortDir === 'asc'}
                      <ArrowUp class="sort-icon-svg" />
                    {:else}
                      <ArrowDown class="sort-icon-svg" />
                    {/if}
                  {:else}
                    <ArrowUpDown class="sort-icon-svg" />
                  {/if}
                </span>
              </button>
            </th>
            <th scope="col" class="actions-header">Aktionen</th>
          </tr>
        </thead>
        <tbody id="message-table-body">
          {#if loading}
            <tr>
              <td colspan={columnCount}>Lade Nachrichten...</td>
            </tr>
          {:else if error}
            <tr>
              <td colspan={columnCount} class="error">{error}</td>
            </tr>
          {:else if visible.length === 0}
            <tr>
              <td colspan={columnCount}>{emptyText}</td>
            </tr>
          {:else}
            {#each visible as message (message.id)}
              <tr
                class:is-spam={message.isSpam}
                class:is-old={isOldMessage(message)}
                class:is-unread={istUngelesen(message)}
              >
                <td class="marker-cell">
                  {#if istUngelesen(message)}
                    <span
                      class="marker marker-unread"
                      role="img"
                      title="Ungelesen"
                      aria-label="Ungelesen"
                    >
                      <Mail class="marker-svg" aria-hidden="true" />
                    </span>
                  {/if}
                  {#if message.isSpam}
                    <span
                      class="marker marker-spam"
                      role="img"
                      title="Als Spam eingestuft"
                      aria-label="Als Spam eingestuft"
                    >
                      <ShieldAlert class="marker-svg" aria-hidden="true" />
                    </span>
                  {/if}
                  {#if isOldMessage(message)}
                    <span
                      class="marker marker-old"
                      role="img"
                      title="Älter als 6 Monate"
                      aria-label="Älter als 6 Monate"
                    >
                      <MailX class="marker-svg" aria-hidden="true" />
                    </span>
                  {/if}
                </td>
                <td class="name-cell">
                  {message.name}
                  {@render kennzeichen(message)}
                </td>
                <td class="message-cell">
                  <MessageCell message={message.message} />
                </td>
                <td>{message.email}</td>
                <td>{message.phone || '–'}</td>
                <td class="nowrap">{formatTimestamp(message.timestamp)}</td>
                <td class="action-cell">
                  <button
                    type="button"
                    class="icon-button"
                    aria-label={message.isRead
                      ? 'Als ungelesen markieren'
                      : 'Als gelesen markieren'}
                    title={message.isRead ? 'Als ungelesen markieren' : 'Als gelesen markieren'}
                    onclick={() => setRead(message, !message.isRead)}
                  >
                    {#if message.isRead}
                      <Mail class="delete-icon" aria-hidden="true" />
                    {:else}
                      <MailOpen class="delete-icon" aria-hidden="true" />
                    {/if}
                  </button>
                  <button
                    type="button"
                    class="icon-button"
                    aria-label="Nachricht löschen"
                    onclick={() => deleteMessage(message.id)}
                  >
                    <Trash2 class="delete-icon" aria-hidden="true" />
                  </button>
                </td>
              </tr>
            {/each}
          {/if}
        </tbody>
      </table>
    </div>
  </div>
</section>

<style>
  .dashboard-page {
    background-color: var(--flaeche-auwasser);
    color: var(--taubenblau);
  }

  .dashboard-page .container {
    max-width: none;
  }

  .message-table {
    width: 100%;
  }

  .message-table th {
    position: sticky;
    top: 0;
    z-index: 1;
  }

  .message-table tbody tr.is-old td {
    background-color: color-mix(in srgb, var(--fehler) 10%, transparent);
  }

  .message-table tbody tr.is-spam td {
    background-color: rgba(215, 133, 75, 0.2);
  }

  .marker-header,
  .marker-cell {
    width: 2.25rem;
    vertical-align: middle;
    padding-left: 0.75rem;
    padding-right: 0.25rem;
  }

  .marker {
    display: inline-flex;
    align-items: center;
    justify-content: center;
  }

  .marker + .marker {
    margin-left: 0.35rem;
  }

  :global(.marker-svg) {
    width: 1.1rem;
    height: 1.1rem;
    stroke: currentColor;
    fill: none;
  }

  .marker-spam {
    color: var(--backstein);
  }

  .marker-unread {
    color: var(--weidegruen);
  }

  .message-table tbody tr.is-unread td {
    font-weight: 700;
  }

  .read-all {
    display: inline-flex;
    align-items: center;
    gap: 0.4rem;
    border-radius: 0.5rem;
    border: 1px solid rgb(var(--tinte) / 0.15);
  }

  :global(.read-all-icon) {
    width: 1rem;
    height: 1rem;
    stroke: currentColor;
    fill: none;
  }

  .marker-old {
    color: var(--fehler);
  }

  .message-cell {
    white-space: pre-wrap;
    word-break: break-word;
    max-width: 22rem;
  }

  .name-cell {
    max-width: 16rem;
    overflow-wrap: anywhere;
  }

  .kennzeichen {
    display: flex;
    flex-wrap: wrap;
    gap: 0.3rem;
    margin-top: 0.25rem;
  }

  .nowrap {
    white-space: nowrap;
  }

  .actions-header,
  .action-cell {
    text-align: center;
    width: 5rem;
  }

  .action-cell {
    white-space: nowrap;
  }

  .sort-button {
    display: inline-flex;
    align-items: center;
    gap: 0.35rem;
    padding: 0;
    border: none;
    background: none;
    font-family: inherit;
    font-size: inherit;
    font-weight: inherit;
    color: inherit;
    cursor: pointer;
  }

  .sort-button:hover {
    text-decoration: underline;
  }

  .sort-button:focus-visible {
    outline: 2px solid var(--schurwolle);
    outline-offset: 2px;
  }

  .sort-icon {
    display: inline-flex;
    align-items: center;
    opacity: 0.55;
  }

  th[aria-sort='ascending'] .sort-icon,
  th[aria-sort='descending'] .sort-icon {
    opacity: 1;
  }

  :global(.sort-icon-svg) {
    width: 1rem;
    height: 1rem;
    stroke: currentColor;
    fill: none;
  }

  .toolbar {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: 0.75rem;
    margin-bottom: 0.5rem;
  }

  .filter-group {
    display: inline-flex;
    border-radius: 0.5rem;
    overflow: hidden;
    border: 1px solid rgb(var(--tinte) / 0.15);
  }

  .filter-button {
    border: none;
    background-color: var(--schurwolle);
    color: var(--taubenblau);
    padding: 0.5rem 1rem;
    font-family: inherit;
    font-size: 0.9rem;
    font-weight: 600;
    cursor: pointer;
  }

  .filter-button + .filter-button {
    border-left: 1px solid rgb(var(--tinte) / 0.15);
  }

  .filter-button:hover {
    background-color: var(--himmelblau);
  }

  .filter-button.is-active {
    background-color: var(--weidegruen);
    color: var(--schurwolle);
  }

  .filter-button:focus-visible {
    outline: 2px solid var(--taubenblau);
    outline-offset: -2px;
  }

  .message-summary {
    margin: 0;
    font-weight: 600;
  }

  .message-cards,
  .sort-bar {
    display: none;
  }

  .card-list {
    list-style: none;
    margin: 0;
    padding: 0;
    display: flex;
    flex-direction: column;
    gap: 0.6rem;
  }

  .message-card {
    background-color: var(--weiss);
    border: 1px solid rgb(var(--tinte) / 0.15);
    border-left: 5px solid transparent;
    border-radius: 0.6rem;
    overflow: hidden;
  }

  .message-card.is-unread {
    border-left-color: var(--weidegruen);
  }

  .message-card.is-spam {
    opacity: 0.7;
    background-color: color-mix(in srgb, var(--backstein) 12%, var(--weiss));
  }

  .message-card.is-old {
    border-left-color: var(--fehler);
  }

  .card-main {
    display: flex;
    flex-direction: column;
    gap: 0.2rem;
    width: 100%;
    padding: 0.75rem 0.85rem 0.4rem;
    border: none;
    background: none;
    font-family: inherit;
    font-size: 0.95rem;
    color: inherit;
    text-align: left;
    cursor: pointer;
    min-height: 44px;
  }

  .card-main:focus-visible {
    outline: 2px solid var(--taubenblau);
    outline-offset: -2px;
  }

  .card-head {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 0.5rem;
  }

  .card-name {
    min-width: 0;
    font-weight: 500;
    overflow-wrap: anywhere;
    display: -webkit-box;
    line-clamp: 2;
    -webkit-line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .is-unread .card-name {
    font-weight: 800;
  }

  .card-markers {
    display: inline-flex;
    flex-shrink: 0;
    gap: 0.35rem;
  }

  .card-time {
    font-size: 0.8rem;
    opacity: 0.75;
  }

  .card-text {
    margin-top: 0.2rem;
    white-space: pre-wrap;
    overflow-wrap: anywhere;
    display: -webkit-box;
    line-clamp: 3;
    -webkit-line-clamp: 3;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .is-open .card-name,
  .is-open .card-text {
    line-clamp: unset;
    -webkit-line-clamp: unset;
    display: block;
  }

  .card-foot {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 0.5rem;
    padding: 0 0.4rem 0.4rem 0.85rem;
  }

  .card-contacts {
    display: flex;
    flex-direction: column;
    min-width: 0;
    font-size: 0.875rem;
    overflow-wrap: anywhere;
  }

  .card-contacts a {
    display: inline-flex;
    align-items: center;
    min-height: 44px;
    color: inherit;
    text-decoration: underline;
  }

  .card-actions {
    display: flex;
    flex-shrink: 0;
  }

  .card-actions .icon-button,
  .sort-bar .icon-button {
    min-width: 44px;
    min-height: 44px;
  }

  .cards-status {
    margin: 0.5rem 0;
  }

  .sort-bar {
    align-items: center;
    gap: 0.5rem;
    margin-bottom: 0.5rem;
    font-size: 0.875rem;
    font-weight: 600;
  }

  .sort-bar select {
    flex: 1;
  }

  @media (max-width: 700px) {
    .table-wrapper {
      display: none;
    }

    .message-cards {
      display: block;
    }

    .sort-bar {
      display: flex;
    }

    .message-cards {
      padding-bottom: env(safe-area-inset-bottom, 0px);
    }

    .filter-group {
      display: flex;
      width: 100%;
      overflow-x: auto;
    }

    .filter-group .filter-button {
      flex: 1;
      min-height: 44px;
      white-space: nowrap;
    }

    .read-all {
      min-height: 44px;
    }
  }
</style>
