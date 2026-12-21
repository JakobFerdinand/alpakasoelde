<!--
  Schalter für Push-Mitteilungen in den Einstellungen: neue Nachrichten aus dem
  Kontaktformular erscheinen als Mitteilung auf dem Gerät. Jedes Gerät meldet
  sich selbst an.
-->
<script lang="ts">
  import { Bell, BellOff, Send } from '@lucide/svelte';
  import { onMount } from 'svelte';
  import {
    ladePushStatus,
    schaltePushAus,
    schaltePushEin,
    sendeTestmitteilung,
    type PushErgebnis,
    type PushStatus,
  } from '../../utils/push';

  let status = $state<PushStatus | null>(null);
  let beschaeftigt = $state(false);
  let meldung = $state('');

  const hinweise: Partial<Record<PushStatus, string>> = {
    'nur-homescreen': 'Mitteilungen gibt es nur in der Homescreen-App (iOS 16.4 oder neuer).',
    'nicht-unterstuetzt': 'Dieses Gerät unterstützt keine Mitteilungen.',
    'nicht-eingerichtet': 'Mitteilungen sind noch nicht eingerichtet.',
    blockiert: 'Mitteilungen sind blockiert. Das lässt sich in den iOS-Einstellungen ändern.',
  };

  onMount(async () => {
    status = await ladePushStatus().catch(() => 'nicht-unterstuetzt' as const);
  });

  async function ausfuehren(aktion: () => Promise<PushErgebnis>, erfolg = '') {
    beschaeftigt = true;
    meldung = '';
    const ergebnis = await aktion();
    meldung = ergebnis.ok ? erfolg : ergebnis.message;
    status = await ladePushStatus().catch(() => status);
    beschaeftigt = false;
  }
</script>

{#if status === null}
  <p class="hinweis">Mitteilungen werden geprüft …</p>
{:else if status === 'an'}
  <button type="button" disabled={beschaeftigt} onclick={() => ausfuehren(schaltePushAus)}>
    <BellOff aria-hidden="true" />
    Mitteilungen ausschalten
  </button>
  <button
    type="button"
    disabled={beschaeftigt}
    onclick={() =>
      ausfuehren(
        sendeTestmitteilung,
        'Testmitteilung angefordert. Kommt nach einigen Sekunden nichts an, ist Push noch nicht eingerichtet.',
      )}
  >
    <Send aria-hidden="true" />
    Testmitteilung senden
  </button>
{:else if status === 'aus'}
  <button type="button" disabled={beschaeftigt} onclick={() => ausfuehren(schaltePushEin)}>
    <Bell aria-hidden="true" />
    Mitteilungen einschalten
  </button>
{:else}
  <p class="hinweis">{hinweise[status]}</p>
{/if}
{#if meldung}
  <p class="hinweis" role="status">{meldung}</p>
{/if}

<style>
  button {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    width: 100%;
    padding: 0.8rem 0.75rem;
    background: none;
    border: none;
    border-radius: 0.9rem;
    color: var(--taubenblau);
    font: inherit;
    font-weight: 600;
    cursor: pointer;
    text-align: left;
  }
  button:hover:not(:disabled) {
    background: var(--weiss);
  }
  button:disabled {
    opacity: 0.6;
    cursor: default;
  }
  .hinweis {
    margin: 0;
    padding: 0.5rem 0.75rem;
    font-size: 0.9rem;
    color: var(--taubenblau);
  }
</style>
