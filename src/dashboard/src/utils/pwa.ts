/**
 * Die installierte Homescreen-App läuft ohne Browserleiste: es gibt kein
 * Neuladen über die Adresse und die Safari-Zurück-Geste an der linken Kante
 * entfällt, dort ist Platz für eigene Gesten.
 */
export const istInstalliert: boolean =
  typeof window !== 'undefined' &&
  (window.matchMedia('(display-mode: standalone)').matches ||
    (navigator as Navigator & { standalone?: boolean }).standalone === true);

/**
 * Ruft `callback` auf, wenn die App nach mindestens `mindestPause` Millisekunden
 * im Hintergrund wieder sichtbar wird: Auf dem Homescreen bleibt die Seite im
 * Speicher, und ohne das zeigt sie nach dem Zurückholen den alten Stand.
 * Ohne Netz passiert nichts, damit geladene Daten nicht durch Fehler ersetzt
 * werden. Gibt eine Funktion zum Abmelden zurück.
 */
export const beiRueckkehr = (callback: () => void, mindestPause = 5 * 60_000): (() => void) => {
  let verborgenSeit: number | null = document.hidden ? Date.now() : null;

  const beiAenderung = () => {
    if (document.hidden) {
      verborgenSeit ??= Date.now();
      return;
    }
    const pause = verborgenSeit === null ? 0 : Date.now() - verborgenSeit;
    verborgenSeit = null;
    if (pause >= mindestPause && navigator.onLine !== false) callback();
  };

  document.addEventListener('visibilitychange', beiAenderung);
  return () => document.removeEventListener('visibilitychange', beiAenderung);
};
