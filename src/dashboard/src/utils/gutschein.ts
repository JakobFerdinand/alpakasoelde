/**
 * Gutschein type definitions. GET /api/gutscheine answers every field in
 * camelCase, so this interface is the payload shape one to one.
 */

export interface Gutschein {
  gutscheinnummer: string;
  kaufdatum: string;
  betrag: number | string | null;
  eingeloestAm: string | null;
  verkauftAn: string | null;
}
