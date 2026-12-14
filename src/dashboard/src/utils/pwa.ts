/**
 * Die installierte Homescreen-App läuft ohne Browserleiste: es gibt kein
 * Neuladen über die Adresse und die Safari-Zurück-Geste an der linken Kante
 * entfällt, dort ist Platz für eigene Gesten.
 */
export const istInstalliert: boolean =
  typeof window !== 'undefined' &&
  (window.matchMedia('(display-mode: standalone)').matches ||
    (navigator as Navigator & { standalone?: boolean }).standalone === true);
