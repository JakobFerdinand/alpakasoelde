import { setzeKassenPersonen } from '../../src/utils/kassenPersonen';

/** Erfundene Namen der beiden Kassen-Personen; im Code stehen keine echten. */
export const EINS = 'Person Eins';
export const ZWEI = 'Person Zwei';

// Wie die Abrechnungsseite nach dem Laden der API: die Namen sind gesetzt.
setzeKassenPersonen([EINS, ZWEI]);
