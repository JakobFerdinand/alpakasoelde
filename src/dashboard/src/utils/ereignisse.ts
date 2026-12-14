/**
 * Ein Ereignis eines Alpakas, so wie GET /api/alpakas/{id} es liefert
 * (ADR 0003: Ereignisse sind Abrechnungs-Ausgaben mit Tierbezug).
 */

export type Ereignis = {
  id: string;
  eventType: string;
  eventDate: string;
  comment: string | null;
  cost: number | null;
};

export const EVENT_TYPE_ICON_KEYS: Record<string, string> = {
  entwurmen: 'worm',
  'nägel schneiden': 'scissors',
  'naegel schneiden': 'scissors',
  scheren: 'shears',
  impfen: 'syringe',
  gesundheitscheck: 'stethoscope',
  'heu kaufen': 'wheat',
};
