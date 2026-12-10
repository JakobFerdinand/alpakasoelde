import { describe, expect, test } from 'vitest';
import {
  buchungVonEintrag,
  normalizeAbrechnungEintrag,
  type AbrechnungEintragRaw,
} from '../src/utils/abrechnung';

describe('buchungVonEintrag', () => {
  test('rundet eine Zeile über die Buchung in dieselbe Zeile zurück', () => {
    const eintrag = normalizeAbrechnungEintrag({
      id: 'x',
      quelle: 'buchung',
      art: 'einnahme',
      datum: '2026-07-05',
      bezeichnung: 'Führung',
      person: 'Familie Huber',
      notiz: null,
      alpakaIds: [],
      anzahl: 2,
      einzelpreis: 12,
      betrag: 24,
      bezahlt: false,
    });
    const buchung = buchungVonEintrag(eintrag);
    expect(buchung).toEqual({
      art: 'einnahme',
      datum: '2026-07-05',
      bezeichnung: 'Führung',
      kategorie: null,
      person: 'Familie Huber',
      notiz: null,
      alpakaIds: [],
      anzahl: 2,
      einzelpreis: 12,
      betrag: 24,
      bezahlt: false,
    });
    // Die API rund-trippt: PUT der Buchung liefert dieselbe Zeile zurück.
    expect(normalizeAbrechnungEintrag({ id: 'x', ...buchung } as AbrechnungEintragRaw)).toEqual(
      eintrag,
    );
  });

  test('behält Ausgabe-Felder inklusive Tierbezug', () => {
    const eintrag = normalizeAbrechnungEintrag({
      id: 'y',
      art: 'ausgabe',
      datum: '2026-07-10',
      bezeichnung: 'Hufpflege',
      kategorie: 'Tierarzt',
      notiz: 'Regelmäßig',
      alpakaIds: ['a1'],
      betrag: 60,
    });
    expect(buchungVonEintrag(eintrag)).toMatchObject({
      art: 'ausgabe',
      kategorie: 'Tierarzt',
      notiz: 'Regelmäßig',
      alpakaIds: ['a1'],
      betrag: 60,
    });
  });
});
