import type { AbrechnungBuchung } from './abrechnung';
import type { Produkt } from './produkte';

export type Buchungsart = AbrechnungBuchung['art'];

export const istEinnahme = (art: Buchungsart): boolean =>
  art === 'einnahme' || art === 'bareinlage';

export const istKassenBuchung = (art: Buchungsart): boolean =>
  art === 'bareinlage' || art === 'barentnahme';

export const KASSEN_PERSONEN = ['Marlene Diermair', 'Jakob Wegenschimmel'] as const;

export const istKassenPerson = (person: string | null | undefined): boolean =>
  KASSEN_PERSONEN.some((name) => name === person?.trim());

/** Alle Kassenbewegungen vor Einführung der Personenzuordnung stammen von Marlene. */
export const kassenPerson = (art: string, person: string | null | undefined): string | null =>
  (art === 'bareinlage' || art === 'barentnahme') && !person?.trim()
    ? KASSEN_PERSONEN[0]
    : (person ?? null);

const normalisiere = (text: string): string => text.trim().toLowerCase();

export const istSystemprodukt = (name: string): boolean =>
  ['bareinlage', 'barentnahme'].includes(normalisiere(name));

/** Die Auswahl bleibt in der gewählten Richtung; alte Kassenbuchtexte bleiben erhalten. */
export const artNachBezeichnung = (
  art: Buchungsart,
  vorher: string,
  bezeichnung: string,
): Buchungsart => {
  const systemArt = istEinnahme(art) ? 'bareinlage' : 'barentnahme';
  if (normalisiere(bezeichnung) === systemArt) return systemArt;
  if (istKassenBuchung(art) && !istSystemprodukt(vorher)) return art;
  return istEinnahme(art) ? 'einnahme' : 'ausgabe';
};

export interface PreisEntwurf {
  art: Buchungsart;
  bezeichnung: string;
  einzelpreis: string;
  preisProduktId: string | null;
}

/** Ein Preisvorschlag gilt einmal pro Produktauswahl, nie bei einer Preisänderung. */
export const produktVorschlagen = (entwurf: PreisEntwurf, produkte: Produkt[]): void => {
  if (entwurf.art !== 'einnahme') {
    entwurf.preisProduktId = null;
    return;
  }
  const produkt = produkte.find(
    (produkt) =>
      produkt.sortimentAus === null &&
      normalisiere(produkt.name) === normalisiere(entwurf.bezeichnung),
  );
  if (!produkt) {
    entwurf.preisProduktId = null;
    return;
  }
  if (entwurf.preisProduktId === produkt.id) return;
  entwurf.einzelpreis = produkt.preis.toFixed(2).replace('.', ',');
  entwurf.preisProduktId = produkt.id;
};
