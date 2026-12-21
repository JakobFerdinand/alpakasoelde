/**
 * Die beiden Personen der Kasse. Ihre Namen kommen aus der API (Tabelle `personen`)
 * und stehen nirgends im Code. Die Abrechnungsseite setzt sie, bevor sie ihre
 * Ansichten zeigt; bis dahin ist die Liste leer.
 */

let namen: readonly string[] = [];

export const ANZAHL_KASSEN_PERSONEN = 2;

export const setzeKassenPersonen = (liste: readonly string[]): void => {
  namen = [...liste];
};

/** Die Namen in fester Reihenfolge; leer, solange die Personen nicht eingerichtet sind. */
export const kassenPersonen = (): readonly string[] => namen;
