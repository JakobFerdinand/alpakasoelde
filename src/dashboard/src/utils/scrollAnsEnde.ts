/**
 * Scrollt ans Seitenende und bleibt dort, solange nachgeladene Daten die Seite
 * noch wachsen lassen — bis selbst gescrollt, getippt oder geklickt wird,
 * spätestens nach `dauer` Millisekunden. Liefert eine Funktion zum Abbrechen.
 */
export function amEndeHalten(dauer = 3000): () => void {
  const eingriffe = ['pointerdown', 'touchstart', 'wheel', 'keydown'] as const;
  const scrollen = () =>
    window.scrollTo({ top: document.documentElement.scrollHeight, behavior: 'instant' });
  // Meldet sich auch gleich beim Start einmal und übernimmt so den ersten Sprung.
  const beobachter = new ResizeObserver(scrollen);

  const stoppen = () => {
    beobachter.disconnect();
    clearTimeout(frist);
    for (const name of eingriffe) window.removeEventListener(name, stoppen, true);
  };

  const frist = setTimeout(stoppen, dauer);
  for (const name of eingriffe) {
    window.addEventListener(name, stoppen, { capture: true, passive: true });
  }
  beobachter.observe(document.body);
  return stoppen;
}
