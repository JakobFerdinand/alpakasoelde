/**
 * Navigationsstruktur des Dashboards, gemeinsam für Desktop-Navbar
 * (DashboardNavbar.svelte) und Mobile-Drawer (MobileDrawerNav.svelte).
 */

export interface NavLink {
  href: string;
  label: string;
}

export interface NavGruppe {
  label: string;
  links: NavLink[];
}

export const gruppen: NavGruppe[] = [
  {
    label: 'Hof',
    links: [
      { href: '/', label: 'Übersicht' },
      { href: '/alpakas', label: 'Alpakas' },
      { href: '/gutscheine', label: 'Gutscheine' },
      { href: '/abrechnung', label: 'Abrechnung' },
      { href: '/produkte', label: 'Produkte' },
      { href: '/assistent', label: 'Assistent' },
    ],
  },
  {
    label: 'Website',
    links: [
      { href: '/website/messages', label: 'Nachrichten' },
      { href: '/website/veranstaltungen', label: 'Veranstaltungen' },
      { href: '/website/seiten', label: 'Seiten' },
      { href: '/website/pageviews', label: 'Statistik' },
      { href: '/website/sitzungen', label: 'Sitzungen' },
    ],
  },
];

/**
 * Alle Seiten sind statische Dateien, ein Pfad ist aktiv, wenn er mit dem
 * Link-Ziel beginnt (die Übersicht nur bei exakt `/`).
 */
export function istAktiv(href: string, pfad: string): boolean {
  return href === '/' ? pfad === '/' : pfad === href || pfad.startsWith(`${href}/`);
}

/** Titel der aktuellen Seite, für die kompakte Leiste auf dem Handy. */
export function titelFür(pfad: string): string {
  if (istAktiv('/einstellungen', pfad)) return 'Einstellungen';
  return (
    gruppen.flatMap((gruppe) => gruppe.links).find((link) => istAktiv(link.href, pfad))?.label ??
    'Alpakasölde'
  );
}
