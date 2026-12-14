/**
 * PROTOTYPE: Mobile Navigation für die installierte iOS-App (Homescreen-PWA).
 * Drei Varianten, umschaltbar über ?variant=A|B|C – siehe DashboardLayout.astro.
 * Wegwerfen, sobald eine Variante (oder eine Mischform) umgesetzt ist.
 */

export interface NavLink {
  href: string;
  label: string;
}

export const groups: { label: string; links: NavLink[] }[] = [
  {
    label: 'Hof',
    links: [
      { href: '/', label: 'Übersicht' },
      { href: '/alpakas', label: 'Alpakas' },
      { href: '/gutscheine', label: 'Gutscheine' },
      { href: '/abrechnung', label: 'Abrechnung' },
      { href: '/assistent', label: 'Assistent' },
    ],
  },
  {
    label: 'Website',
    links: [
      { href: '/website/messages', label: 'Nachrichten' },
      { href: '/website/pageviews', label: 'Statistik' },
      { href: '/website/sitzungen', label: 'Sitzungen' },
    ],
  },
];

/** Neue App-Icon-Entwürfe, je Variante einer (Head.astro tauscht apple-touch-icon). */
export const varianten = {
  A: { name: 'Tab-Leiste (ChatGPT-Stil)', icon: '/prototype-icons/icon-a.png' },
  B: { name: 'Drawer (Claude-Stil)', icon: '/prototype-icons/icon-b.png' },
  C: { name: 'Dock', icon: '/prototype-icons/icon-c.png' },
} as const;

export type Variante = keyof typeof varianten;

export function istAktiv(href: string, pfad: string): boolean {
  return href === '/' ? pfad === '/' : pfad.startsWith(href);
}
