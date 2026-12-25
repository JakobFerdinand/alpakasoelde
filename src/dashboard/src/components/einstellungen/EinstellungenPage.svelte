<script lang="ts">
  // Einstellungen als eigene Seite: Nutzerprofil, Mitteilungen, App (Neu laden)
  // und der Link zur öffentlichen Website.
  import { Globe, RotateCw } from '@lucide/svelte';
  import { onMount } from 'svelte';
  import { istInstalliert } from '../../utils/pwa';
  import Card from '../ui/Card.svelte';
  import PushSchalter from '../layout/PushSchalter.svelte';

  let userName = $state('');

  onMount(async () => {
    try {
      const res = await fetch('/.auth/me');
      if (!res.ok) return;
      const data = await res.json();
      userName = data.clientPrincipal?.userDetails || '';
    } catch {
      /* ohne Session bleibt das Profil leer */
    }
  });
</script>

<section class="section">
  <div class="container">
    <h2 class="titel">Einstellungen</h2>
    <div class="stapel">
      <Card title="Konto">
        <div class="nutzer">
          {#if userName}
            <img class="avatar" src={`https://github.com/${userName}.png`} alt="" />
          {:else}
            <span class="avatar leer"></span>
          {/if}
          <span class="name">{userName || 'Angemeldet'}</span>
        </div>
      </Card>

      <Card title="Mitteilungen">
        <PushSchalter />
      </Card>

      <Card title="App">
        {#if istInstalliert}
          <p class="hinweis">
            Lädt die App frisch, falls sie nach dem Zurückholen auf den Homescreen einen alten Stand
            zeigt.
          </p>
          <button type="button" class="ghost-button" onclick={() => window.location.reload()}>
            <RotateCw aria-hidden="true" />
            Neu laden
          </button>
        {/if}
        <a class="ghost-button" href="https://alpakasoelde.at" target="_blank" rel="noopener">
          <Globe aria-hidden="true" />
          Zur App
        </a>
      </Card>
    </div>
  </div>
</section>

<style>
  .titel {
    margin: 0 0 1.25rem;
    text-align: left;
  }
  .stapel {
    display: flex;
    flex-direction: column;
    gap: 1rem;
    max-width: 40rem;
  }
  .nutzer {
    display: flex;
    align-items: center;
    gap: 0.75rem;
  }
  .avatar {
    width: 2.5rem;
    height: 2.5rem;
    border-radius: 50%;
  }
  .leer {
    display: inline-block;
    background: var(--himmelblau);
  }
  .name {
    font-weight: 600;
  }
  .hinweis {
    margin-top: 0;
  }
  .ghost-button {
    display: inline-flex;
    align-items: center;
    gap: 0.5rem;
    margin-right: 0.5rem;
    text-decoration: none;
  }

  .container {
    max-width: 40rem;
  }

  .section h2 {
    text-align: left;
  }
</style>
