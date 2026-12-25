import type { Entwurf } from './buchungsregeln';

export type KategorieAntwort = { kategorie: string | null; wahrscheinlichkeit: number };

/** Ab dieser Wahrscheinlichkeit wird ein Vorschlag vorausgewählt. */
const SCHWELLE = 0.8;

/** Die Bezeichnung, zu der eine Kategorie erfragt werden soll, sonst `null`. */
export const kategorieAnfrage = (entwurf: Entwurf): string | null =>
  entwurf.art === 'ausgabe' && !entwurf.kategorie.trim()
    ? entwurf.bezeichnung.trim() || null
    : null;

/** Übernimmt die Antwort nur, wenn die Frage noch offen ist und das Modell sicher genug ist. */
export const vorschlagUebernehmen = (
  entwurf: Entwurf,
  bezeichnung: string,
  antwort: KategorieAntwort | undefined,
): void => {
  if (kategorieAnfrage(entwurf) !== bezeichnung) return;
  if (!antwort?.kategorie || antwort.wahrscheinlichkeit < SCHWELLE) return;
  entwurf.kategorie = antwort.kategorie;
  entwurf.kategorieIstVorschlag = true;
};

/** Nimmt zurück, was die App eingetragen hat; Getipptes bleibt. */
export const vorschlagVerwerfen = (entwurf: Entwurf): void => {
  if (!entwurf.kategorieIstVorschlag) return;
  entwurf.kategorie = '';
  entwurf.kategorieIstVorschlag = false;
};

/** Eine Eingabe von Hand gehört dem Benutzer, auch wenn sie dem Vorschlag gleicht. */
export const kategorieSetzen = (entwurf: Entwurf, wert: string): void => {
  entwurf.kategorie = wert;
  entwurf.kategorieIstVorschlag = false;
};
