import { istKassenBuchung } from './kassenbuch';
import { kassenPerson } from './buchungsregeln';
import { kassenPersonen } from './kassenPersonen';

/**
 * Abrechnung type definitions.
 *
 * The API merges two sources into one list: own book entries ("buchung",
 * editable — Ereignisse sind Ausgaben mit Alpaka-Bezug darunter) and sold
 * vouchers ("gutschein", read-only). GET /api/abrechnung answers every field
 * in camelCase, so this interface is the payload shape one to one.
 */

export interface AbrechnungEintrag {
  id: string;
  quelle: 'buchung' | 'gutschein';
  art: 'einnahme' | 'ausgabe' | 'bareinlage' | 'barentnahme';
  datum: string;
  bezeichnung: string;
  kategorie: string | null;
  person: string | null;
  notiz: string | null;
  alpakaIds: string[];
  anzahl: number;
  einzelpreis: number;
  betrag: number;
  bezahlt: boolean;
  gegenbuchungId?: string | null;
  privatPerson?: string | null;
}

export interface AbrechnungBuchung {
  art: 'einnahme' | 'ausgabe' | 'bareinlage' | 'barentnahme';
  datum: string;
  bezeichnung: string;
  kategorie?: string | null;
  person?: string | null;
  notiz?: string | null;
  alpakaIds?: string[] | null;
  anzahl?: number | null;
  einzelpreis?: number | null;
  betrag?: number | null;
  bezahlt?: boolean | null;
  kassenVerknuepfung?: { person?: string; buchungId?: string | null; loesen?: boolean };
}

/** Eine vorhandene Zeile als Buchung, für Änderungen an einzelnen Feldern (PUT). */
export const buchungVonEintrag = (eintrag: AbrechnungEintrag): AbrechnungBuchung => ({
  art: eintrag.art,
  datum: eintrag.datum,
  bezeichnung: eintrag.bezeichnung,
  kategorie: eintrag.kategorie,
  person: eintrag.person,
  notiz: eintrag.notiz,
  alpakaIds: eintrag.alpakaIds,
  anzahl: eintrag.anzahl,
  einzelpreis: eintrag.einzelpreis,
  betrag: eintrag.betrag,
  bezahlt: eintrag.bezahlt,
});

/**
 * Bareinlagen erhöhen die Kasse wie Einnahmen, Barentnahmen mindern sie wie
 * Ausgaben — der Saldo des Kassenbuchs bleibt so der Kassenbestand.
 */
export const einnahmenSumme = (eintraege: AbrechnungEintrag[]): number =>
  eintraege
    .filter((eintrag) => eintrag.art === 'einnahme' || eintrag.art === 'bareinlage')
    .reduce((summe, eintrag) => summe + eintrag.betrag, 0);

export const ausgabenSumme = (eintraege: AbrechnungEintrag[]): number =>
  eintraege
    .filter((eintrag) => eintrag.art === 'ausgabe' || eintrag.art === 'barentnahme')
    .reduce((summe, eintrag) => summe + eintrag.betrag, 0);

export const offeneSumme = (eintraege: AbrechnungEintrag[]): number =>
  eintraege
    .filter((eintrag) => eintrag.art === 'einnahme' && !eintrag.bezahlt)
    .reduce((summe, eintrag) => summe + eintrag.betrag, 0);

export interface Summierung {
  schluessel: string;
  betrag: number;
}

/** Einnahmen grouped by product (own entries by description, vouchers together). */
export const nachProdukt = (eintraege: AbrechnungEintrag[]): Summierung[] => {
  const map = new Map<string, number>();
  for (const eintrag of eintraege) {
    if (eintrag.art !== 'einnahme') continue;
    const produkt = eintrag.quelle === 'gutschein' ? 'Gutschein' : eintrag.bezeichnung;
    map.set(produkt, (map.get(produkt) ?? 0) + eintrag.betrag);
  }
  return [...map.entries()]
    .map(([schluessel, betrag]) => ({ schluessel, betrag }))
    .sort((x, y) => y.betrag - x.betrag);
};

/** Ausgaben grouped by category (own entries by category, events by event type). */
export const nachKategorie = (eintraege: AbrechnungEintrag[]): Summierung[] => {
  const map = new Map<string, number>();
  for (const eintrag of eintraege) {
    if (eintrag.art !== 'ausgabe') continue;
    const kategorie = eintrag.kategorie || 'Weiteres';
    map.set(kategorie, (map.get(kategorie) ?? 0) + eintrag.betrag);
  }
  return [...map.entries()]
    .map(([schluessel, betrag]) => ({ schluessel, betrag }))
    .sort((x, y) => y.betrag - x.betrag);
};

export interface MonatsSummen {
  einnahmen: number;
  ausgaben: number;
  bareinlagen: number;
  barentnahmen: number;
}

export const monatsSummen = (eintraege: AbrechnungEintrag[]): MonatsSummen[] => {
  const monate = Array.from({ length: 12 }, () => ({
    einnahmen: 0,
    ausgaben: 0,
    bareinlagen: 0,
    barentnahmen: 0,
  }));
  for (const eintrag of eintraege) {
    const monat = Number(eintrag.datum.slice(5, 7)) - 1;
    if (!Number.isInteger(monat) || monat < 0 || monat > 11) continue;
    switch (eintrag.art) {
      case 'einnahme':
        monate[monat].einnahmen += eintrag.betrag;
        break;
      case 'ausgabe':
        monate[monat].ausgaben += eintrag.betrag;
        break;
      case 'bareinlage':
        monate[monat].bareinlagen += eintrag.betrag;
        break;
      case 'barentnahme':
        monate[monat].barentnahmen += eintrag.betrag;
        break;
    }
  }
  return monate;
};

export const kassenbewegungenNachPerson = (eintraege: AbrechnungEintrag[]) =>
  kassenPersonen().map((person) => {
    const buchungen = eintraege
      .filter(
        (eintrag) =>
          istKassenBuchung(eintrag.art) && kassenPerson(eintrag.art, eintrag.person) === person,
      )
      .toSorted((a, b) => a.datum.localeCompare(b.datum) || a.id.localeCompare(b.id));
    const bareinlagen = einnahmenSumme(buchungen);
    const barentnahmen = ausgabenSumme(buchungen);
    return { person, buchungen, bareinlagen, barentnahmen, saldo: bareinlagen - barentnahmen };
  });
