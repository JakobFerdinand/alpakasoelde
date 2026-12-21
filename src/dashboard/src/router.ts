/**
 * Kleine History-API-Routing-Helfer für die statische Svelte-SPA.
 * Die eigentlichen Seiten bleiben in App.svelte registriert.
 */

const PAGE_TITLES: Record<string, string> = {
  '/': 'Dashboard',
  '/abrechnung': 'Abrechnung',
  '/alpakas': 'Alpakas',
  '/alpakas/detail': 'Alpaka Detail',
  '/assistent': 'Assistent',
  '/einstellungen': 'Einstellungen',
  '/gutscheine': 'Gutscheine',
  '/produkte': 'Produkte',
  '/website/messages': 'Nachrichten',
  '/website/pageviews': 'Seitenaufrufe',
  '/website/seiten': 'Seiten',
  '/website/sitzungen': 'Sitzungen',
  '/website/veranstaltungen': 'Veranstaltungen',
  '/403.html': '403 Kein Zutritt',
};

export function titelFürPfad(path: string): string {
  return PAGE_TITLES[path] ?? 'Alpakasölde Dashboard';
}

/**
 * Entscheidet, ob ein Link von der SPA übernommen werden darf.
 * Hash-Sprünge auf derselben Seite bleiben bewusst beim Browser (z. B.
 * Skip-Link), während API/Auth-Aufrufe und Dateien normal navigieren.
 */
export function sollSpaNavigationÜbernehmen(current: URL, target: URL): boolean {
  if (target.origin !== current.origin) return false;
  if (target.pathname === current.pathname && target.search === current.search) return false;
  if (target.pathname === '/api' || target.pathname.startsWith('/api/')) return false;
  if (target.pathname === '/.auth' || target.pathname.startsWith('/.auth/')) return false;

  // Statische Dateien wie PDFs, Bilder oder Downloads nicht als SPA-Routen behandeln.
  if (target.pathname !== '/403.html' && /\.[a-z0-9]{1,8}$/i.test(target.pathname)) {
    return false;
  }

  return true;
}
