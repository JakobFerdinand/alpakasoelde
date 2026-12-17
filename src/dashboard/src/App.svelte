<script lang="ts">
  import { onMount } from 'svelte';
  import OverviewDashboard from './components/overview/OverviewDashboard.svelte';
  import AbrechnungPage from './components/abrechnung/AbrechnungPage.svelte';
  import Alpakas from './components/alpakas/Alpakas.svelte';
  import AlpakaDetail from './components/alpakas/AlpakaDetail.svelte';
  import AssistantChat from './components/assistant/AssistantChat.svelte';
  import GutscheinePage from './components/gutscheine/GutscheinePage.svelte';
  import MessagesPage from './components/messages/MessagesPage.svelte';
  import MessageStatsChart from './components/messages/MessageStatsChart.svelte';
  import PageViewStats from './components/pageviews/PageViewStats.svelte';
  import SessionFlow from './components/pageviews/SessionFlow.svelte';
  import Seiten from './components/website/Seiten.svelte';
  import Veranstaltungen from './components/website/Veranstaltungen.svelte';
  import DashboardNavbar from './components/layout/DashboardNavbar.svelte';
  import MobileDrawerNav from './components/layout/MobileDrawerNav.svelte';

  let pfad = $state(window.location.pathname);
  let routeKey = $state(window.location.pathname + window.location.search);
  function aktualisiereRoute() {
    pfad = window.location.pathname;
    routeKey = window.location.pathname + window.location.search;
    document.title = titelFürPfad(pfad);
  }
  function titelFürPfad(path: string): string {
    const titel: Record<string, string> = {
      '/': 'Dashboard', '/abrechnung': 'Abrechnung', '/alpakas': 'Alpakas',
      '/alpakas/detail': 'Alpaka Detail', '/assistent': 'Assistent',
      '/gutscheine': 'Gutscheine', '/website/messages': 'Nachrichten',
      '/website/pageviews': 'Seitenaufrufe', '/website/seiten': 'Seiten',
      '/website/sitzungen': 'Sitzungen', '/website/veranstaltungen': 'Veranstaltungen',
      '/403.html': '403 Kein Zutritt'
    };
    return titel[path] ?? 'Alpakasölde Dashboard';
  }
  onMount(() => {
    const routeClick = (event: MouseEvent) => {
      if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
      if (!(event.target instanceof Element)) return;
      const anchor = event.target.closest('a[href]');
      if (!(anchor instanceof HTMLAnchorElement) || anchor.target || anchor.hasAttribute('download')) return;
      const url = new URL(anchor.href, window.location.href);
      if (url.origin !== window.location.origin || url.pathname.startsWith('/api/') || url.pathname.startsWith('/.auth/')) return;
      event.preventDefault();
      if (url.pathname !== window.location.pathname || url.search !== window.location.search) {
        window.history.pushState({}, '', url);
        aktualisiereRoute();
        window.dispatchEvent(new PopStateEvent('popstate'));
      }
    };
    window.addEventListener('click', routeClick);
    window.addEventListener('popstate', aktualisiereRoute);
    if ('serviceWorker' in navigator) navigator.serviceWorker.register('/sw.js');
    return () => { window.removeEventListener('click', routeClick); window.removeEventListener('popstate', aktualisiereRoute); };
  });
</script>
<a href="#main-content" class="skip-link">Zum Inhalt springen</a>
<DashboardNavbar />
<MobileDrawerNav />
<main id="main-content">
  {#key routeKey}
  {#if pfad === '/'}<OverviewDashboard />
  {:else if pfad === '/abrechnung'}<AbrechnungPage />
  {:else if pfad === '/alpakas'}<Alpakas />
  {:else if pfad === '/alpakas/detail'}<AlpakaDetail />
  {:else if pfad === '/assistent'}<AssistantChat />
  {:else if pfad === '/gutscheine'}<GutscheinePage />
  {:else if pfad === '/website/messages'}<MessageStatsChart /><MessagesPage />
  {:else if pfad === '/website/pageviews'}<PageViewStats />
  {:else if pfad === '/website/seiten'}<Seiten />
  {:else if pfad === '/website/sitzungen'}<SessionFlow />
  {:else if pfad === '/website/veranstaltungen'}<Veranstaltungen />
  {:else if pfad === '/403.html'}
    <section class="dashboard-page section"><div class="container">
      <h2>403 Kein Zutritt</h2><p class="hint">Hier kommen nur Dashboard-Alpakas vorbei. Du scheinst keines zu sein!</p>
      <p style="text-align:center;margin-top:2rem;"><a href="https://alpakasoelde.at" class="btn">Zurück zur App</a></p>
    </div></section>
  {:else}<section class="section"><div class="container"><h2>Seite nicht gefunden</h2><a href="/">Zur Übersicht</a></div></section>{/if}
  {/key}
</main>
<style>
  :global(html), :global(body) { margin: 0; width: 100%; }
  .dashboard-page { background: var(--backstein); color: var(--schurwolle); text-align: center; }
  .hint { font-size: 1.25rem; font-weight: 600; }
</style>
