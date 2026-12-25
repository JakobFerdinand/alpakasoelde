<script lang="ts">
  import { ungelesen } from '../../utils/ungelesen';
  import { onMount } from 'svelte';
  import { Globe } from '@lucide/svelte';
  import Logo from '../../images/AS_Symbolik_Backstein.svg?url';
  import DesignUmschalter from './DesignUmschalter.svelte';
  import { gruppen, istAktiv } from './nav-links';

  let userName = $state('');

  async function loadUser(): Promise<void> {
    try {
      const res = await fetch('/.auth/me');
      if (!res.ok) return;
      const data = await res.json();
      const principal = data.clientPrincipal;
      if (!principal) return;
      userName = principal.userDetails || 'User';
    } catch {
      /* ignore */
    }
  }

  onMount(loadUser);
  let pfad = $state(window.location.pathname);
  onMount(() => {
    const aktualisierePfad = () => (pfad = window.location.pathname);
    window.addEventListener('popstate', aktualisierePfad);
    return () => window.removeEventListener('popstate', aktualisierePfad);
  });
</script>

<nav class="navbar">
  <div class="container">
    <a href="/" class="logo" aria-label="Dashboard Startseite">
      <img style="width:60px;height:60px" src={Logo} alt="Alpakasölde Logo" />
    </a>
    <a href="https://alpakasoelde.at" class="app-link" aria-label="Zur App" title="Zur App">
      <Globe aria-hidden="true" />
    </a>
    <div class="nav-links">
      {#each gruppen as group (group.label)}
        <div class="nav-group">
          <span class="group-label">{group.label}</span>
          <ul class="group-links">
            {#each group.links as link (link.href)}
              <li>
                <a href={link.href} class:aktiv={istAktiv(link.href, pfad)}>
                  {link.label}
                  {#if link.href === '/website/messages' && $ungelesen > 0}
                    <span class="zaehler" aria-label={`${$ungelesen} ungelesen`}>{$ungelesen}</span>
                  {/if}
                </a>
              </li>
            {/each}
          </ul>
        </div>
      {/each}
      <DesignUmschalter />
      <a href="/einstellungen" class="user-info" aria-label="Einstellungen">
        <span class="user-name">{userName}</span>
        <img
          class="avatar"
          src={userName ? `https://github.com/${userName}.png` : undefined}
          alt=""
        />
      </a>
    </div>
  </div>
</nav>

<style>
  .navbar {
    position: sticky;
    top: 0;
    z-index: 1000;
    background-color: var(--schurwolle);
    padding: calc(0.5rem + env(safe-area-inset-top, 0px)) 0 0.5rem;
  }
  .navbar .container {
    display: flex;
    align-items: center;
    /* Volle Breite: in den 1200 px des Inhalts haben nicht alle Links Platz. */
    max-width: none;
  }
  .nav-links {
    display: flex;
    gap: 1.25rem;
    margin: 0;
    padding: 0;
    margin-left: auto;
    align-items: center;
  }
  .nav-group {
    display: flex;
    flex-direction: column;
    gap: 0.1rem;
  }
  .group-label {
    font-size: 0.65rem;
    font-weight: 700;
    text-transform: uppercase;
    letter-spacing: 0.08em;
    color: var(--weidegruen);
    line-height: 1;
  }
  .group-links {
    list-style: none;
    display: flex;
    gap: 1rem;
    margin: 0;
    padding: 0;
    align-items: center;
  }
  .nav-links a {
    text-decoration: none;
    color: var(--taubenblau);
    font-weight: 600;
    white-space: nowrap;
  }
  .nav-links a.aktiv {
    color: var(--backstein);
  }
  .app-link {
    display: grid;
    place-items: center;
    width: 2.75rem;
    height: 2.75rem;
    margin-left: 0.25rem;
    color: var(--taubenblau);
  }
  .user-info {
    background: none;
    border: none;
    padding: 0;
    font: inherit;
    color: inherit;
    cursor: pointer;
    text-decoration: none;
    display: flex;
    align-items: center;
    gap: 0.5rem;
    font-weight: 600;
  }
  .avatar {
    width: 40px;
    height: 40px;
    border-radius: 50%;
  }

  /* Platz für den Namen ist erst auf breiten Bildschirmen, sonst reicht das Bild. */
  @media (max-width: 1499px) {
    .user-name {
      display: none;
    }
  }

  /* Auf Handy und iPad hochkant übernimmt der Drawer (MobileDrawerNav.svelte),
     der dieselbe Grenze verwendet. */
  @media (max-width: 1279px) {
    .navbar {
      display: none;
    }
  }

  .zaehler {
    display: inline-block;
    min-width: 1.25rem;
    margin-left: 0.35rem;
    padding: 0 0.35rem;
    border-radius: 999px;
    background: var(--backstein);
    color: var(--schurwolle);
    font-size: 0.75rem;
    font-weight: 700;
    line-height: 1.25rem;
    text-align: center;
  }
</style>
