export type Design = 'automatisch' | 'hell' | 'dunkel';

const SCHLUESSEL = 'alpakasoelde-design';
export const DESIGNS: readonly Design[] = ['automatisch', 'hell', 'dunkel'];

export function ladeDesign(): Design {
  try {
    const wert = localStorage.getItem(SCHLUESSEL);
    if (wert === 'hell' || wert === 'dunkel') return wert;
  } catch {
    /* Speicher nicht verfügbar: Standard */
  }
  return 'automatisch';
}

export function naechstesDesign(design: Design): Design {
  return DESIGNS[(DESIGNS.indexOf(design) + 1) % DESIGNS.length]!;
}

/** Setzt `data-theme` (bei „automatisch“ entfernt, dann entscheidet das Gerät) und färbt die Browserleiste passend. */
export function wendeDesignAn(design: Design): void {
  const wurzel = document.documentElement;
  if (design === 'automatisch') delete wurzel.dataset.theme;
  else wurzel.dataset.theme = design === 'hell' ? 'light' : 'dark';
  aktualisiereThemeColor();
}

export function speichereDesign(design: Design): void {
  try {
    if (design === 'automatisch') localStorage.removeItem(SCHLUESSEL);
    else localStorage.setItem(SCHLUESSEL, design);
  } catch {
    /* nicht speicherbar: gilt dann nur bis zum Neuladen */
  }
  wendeDesignAn(design);
}

function aktualisiereThemeColor(): void {
  const farbe = getComputedStyle(document.documentElement).getPropertyValue('--schurwolle').trim();
  if (farbe) document.querySelector('meta[name="theme-color"]')?.setAttribute('content', farbe);
}

/** Beim Start anwenden und bei „automatisch“ dem Gerätedesign folgen. */
export function startDesign(): void {
  wendeDesignAn(ladeDesign());
  window
    .matchMedia('(prefers-color-scheme: dark)')
    .addEventListener('change', () => ladeDesign() === 'automatisch' && aktualisiereThemeColor());
}
