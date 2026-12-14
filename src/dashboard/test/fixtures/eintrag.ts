import type { AbrechnungBuchung, AbrechnungEintrag } from '../../src/utils/abrechnung';

/**
 * Eine Eingabe für {@link eintrag}: ein Teil einer Abrechnungs-Zeile oder ein
 * Buchungs-Entwurf, dessen optionale Felder genauso fehlen dürfen.
 */
type EintragEingabe = {
  [K in keyof AbrechnungEintrag]?: K extends keyof AbrechnungBuchung
    ? AbrechnungEintrag[K] | AbrechnungBuchung[K]
    : AbrechnungEintrag[K];
};

/**
 * Baut eine vollständige Abrechnungs-Zeile für Tests: GET /api/abrechnung liefert
 * jeden Eintrag komplett, hier ersetzen fehlende Felder dieselben Werte.
 */
export const eintrag = (werte: EintragEingabe): AbrechnungEintrag => ({
  id: werte.id ?? '',
  quelle: werte.quelle ?? 'buchung',
  art: werte.art ?? 'einnahme',
  datum: werte.datum ?? '',
  bezeichnung: werte.bezeichnung ?? '',
  kategorie: werte.kategorie ?? null,
  person: werte.person ?? null,
  notiz: werte.notiz ?? null,
  alpakaIds: werte.alpakaIds ?? [],
  anzahl: werte.anzahl ?? 1,
  einzelpreis: werte.einzelpreis ?? 0,
  betrag: werte.betrag ?? 0,
  bezahlt: werte.bezahlt ?? true,
  gegenbuchungId: werte.gegenbuchungId ?? null,
  privatPerson: werte.privatPerson ?? null,
});
