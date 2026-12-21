<script lang="ts">
  import { onMount } from 'svelte';
  import OverviewDashboard from './components/overview/OverviewDashboard.svelte';
  import AbrechnungPage from './components/abrechnung/AbrechnungPage.svelte';
  import Alpakas from './components/alpakas/Alpakas.svelte';
  import AlpakaDetail from './components/alpakas/AlpakaDetail.svelte';
  import AssistantChat from './components/assistant/AssistantChat.svelte';
  import EinstellungenPage from './components/einstellungen/EinstellungenPage.svelte';
  import ProduktePage from './components/abrechnung/ProduktePage.svelte';
  import GutscheinePage from './components/gutscheine/GutscheinePage.svelte';
  import MessagesPage from './components/messages/MessagesPage.svelte';
  import MessageStatsChart from './components/messages/MessageStatsChart.svelte';
  import PageViewStats from './components/pageviews/PageViewStats.svelte';
  import SessionFlow from './components/pageviews/SessionFlow.svelte';
  import Seiten from './components/website/Seiten.svelte';
  import Veranstaltungen from './components/website/Veranstaltungen.svelte';
  import DashboardNavbar from './components/layout/DashboardNavbar.svelte';
  import MobileDrawerNav from './components/layout/MobileDrawerNav.svelte';
  import { sollSpaNavigationÜbernehmen, titelFürPfad } from './router';
  import { beiRueckkehr, istInstalliert } from './utils/pwa';
  import { ladeUngelesen, uebernimmUngelesen } from './utils/ungelesen';

  let pfad = $state(window.location.pathname);
  let routeKey = $state(window.location.pathname + window.location.search);

  function aktualisiereRoute() {
    pfad = window.location.pathname;
    routeKey = window.location.pathname + window.location.search;
    document.title = titelFürPfad(pfad);
  }

  onMount(() => {
    aktualisiereRoute();

    const routeClick = (event: MouseEvent) => {
      if (
        event.defaultPrevented ||
        event.button !== 0 ||
        event.metaKey ||
        event.ctrlKey ||
        event.shiftKey ||
        event.altKey
      ) {
        return;
      }

      if (!(event.target instanceof Element)) return;
      const anchor = event.target.closest('a[href]');
      if (
        !(anchor instanceof HTMLAnchorElement) ||
        anchor.target ||
        anchor.hasAttribute('download') ||
        anchor.relList.contains('external')
      ) {
        return;
      }

      const url = new URL(anchor.href, window.location.href);
      if (!sollSpaNavigationÜbernehmen(new URL(window.location.href), url)) return;

      event.preventDefault();
      // In der Homescreen-App keine History-Einträge anlegen: Gibt es eine
      // frühere Seite, übernimmt iOS den Wisch von der linken Kante als
      // Zurück-Geste, und der Drawer öffnet nicht zuverlässig.
      if (istInstalliert) window.history.replaceState({}, '', url);
      else window.history.pushState({}, '', url);
      aktualisiereRoute();
      // Navbar und Mobile-Drawer verwenden popstate für ihren aktiven Zustand.
      window.dispatchEvent(new PopStateEvent('popstate'));
    };

    window.addEventListener('click', routeClick);
    window.addEventListener('popstate', aktualisiereRoute);

    if ('serviceWorker' in navigator) {
      navigator.serviceWorker.register('/sw.js').catch((error: unknown) => {
        console.warn('Service Worker konnte nicht registriert werden.', error);
      });
    }

    // Zähler und Badge der ungelesenen Nachrichten: beim Start, beim Zurückholen der App
    // und wenn der Service Worker eine neue Push-Mitteilung meldet.
    ladeUngelesen();
    const abmelden = beiRueckkehr(ladeUngelesen, 30_000);
    const beiWorkerNachricht = (event: MessageEvent) => {
      if (event.data?.type === 'ungelesen' && typeof event.data.anzahl === 'number') {
        uebernimmUngelesen(event.data.anzahl);
      }
    };
    navigator.serviceWorker?.addEventListener('message', beiWorkerNachricht);

    return () => {
      abmelden();
      navigator.serviceWorker?.removeEventListener('message', beiWorkerNachricht);
      window.removeEventListener('click', routeClick);
      window.removeEventListener('popstate', aktualisiereRoute);
    };
  });
</script>

<a href="#main-content" class="skip-link">Zum Inhalt springen</a>
<DashboardNavbar />
<MobileDrawerNav />
<main id="main-content" tabindex="-1">
  {#key routeKey}
    {#if pfad === '/'}<OverviewDashboard />
    {:else if pfad === '/abrechnung'}<AbrechnungPage />
    {:else if pfad === '/alpakas'}<Alpakas />
    {:else if pfad === '/alpakas/detail'}<AlpakaDetail />
    {:else if pfad === '/assistent'}<AssistantChat />
    {:else if pfad === '/einstellungen'}<EinstellungenPage />
    {:else if pfad === '/produkte'}<ProduktePage />
    {:else if pfad === '/gutscheine'}<GutscheinePage />
    {:else if pfad === '/website/messages'}<MessageStatsChart /><MessagesPage />
    {:else if pfad === '/website/pageviews'}<PageViewStats />
    {:else if pfad === '/website/seiten'}<Seiten />
    {:else if pfad === '/website/sitzungen'}<SessionFlow />
    {:else if pfad === '/website/veranstaltungen'}<Veranstaltungen />
    {:else if pfad === '/403.html'}
      <section class="dashboard-page section">
        <div class="container">
          <h2>403 Kein Zutritt</h2>
          <p class="hint">Hier kommen nur Dashboard-Alpakas vorbei. Du scheinst keines zu sein!</p>
          <p style="text-align:center;margin-top:2rem;">
            <a href="https://alpakasoelde.at" class="btn">Zurück zur App</a>
          </p>
        </div>
      </section>
    {:else}<section class="section">
        <div class="container">
          <h2>Seite nicht gefunden</h2>
          <a href="/">Zur Übersicht</a>
        </div>
      </section>{/if}
  {/key}
</main>

<style>
  :global(html),
  :global(body) {
    margin: 0;
    width: 100%;
  }
  .dashboard-page {
    background: var(--backstein);
    color: var(--schurwolle);
    text-align: center;
  }
  .hint {
    font-size: 1.25rem;
    font-weight: 600;
  }
</style>
