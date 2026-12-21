/**
 * Beispieldaten für den Dev-Server ohne API: Wenn `pnpm dev` ohne die
 * verlinkte API läuft, zeigt die Abrechnung diese Daten statt einer
 * Fehlermeldung. Ausschließlich für `!import.meta.env.PROD` gedacht und
 * in Production-Builds nie im Spiel.
 */
import type { AbrechnungEintrag } from './abrechnung';
import type { Produkt } from './produkte';

export const devAlpakas = [
  { id: 'a1', name: 'Nugget' },
  { id: 'a2', name: 'Flocke' },
  { id: 'a3', name: 'Muffin' },
  { id: 'a4', name: 'Churro' },
];

/** Beispielnamen für den Dev-Server ohne API. */
export const devPersonen = ['Person Eins', 'Person Zwei'];

export const devProdukte: Produkt[] = [
  { id: 'p1', name: 'Führung', preis: 12, sortimentAus: null },
  { id: 'p2', name: 'Wolle 100 g', preis: 9.5, sortimentAus: null },
  { id: 'p3', name: 'Schnupperbesuch', preis: 25, sortimentAus: null },
  { id: 'p4', name: 'Altes Futter', preis: 3, sortimentAus: '2025-01-01' },
];

export const devEintraege = (jahr: number): AbrechnungEintrag[] => {
  const liste: AbrechnungEintrag[] = [
    {
      id: 'b1',
      quelle: 'buchung',
      art: 'einnahme',
      datum: `${jahr}-07-05`,
      bezeichnung: 'Führung',
      kategorie: null,
      person: 'Familie Huber',
      notiz: null,
      alpakaIds: [],
      anzahl: 2,
      einzelpreis: 12,
      betrag: 24,
      bezahlt: true,
    },
    {
      id: 'g1',
      quelle: 'gutschein',
      art: 'einnahme',
      datum: `${jahr}-07-05`,
      bezeichnung: 'Gutschein',
      kategorie: null,
      person: 'M. Stein',
      notiz: null,
      alpakaIds: [],
      anzahl: 1,
      einzelpreis: 50,
      betrag: 50,
      bezahlt: true,
    },
    {
      id: 'b2',
      quelle: 'buchung',
      art: 'einnahme',
      datum: `${jahr}-07-06`,
      bezeichnung: 'Wolle 100 g',
      kategorie: null,
      person: null,
      notiz: null,
      alpakaIds: [],
      anzahl: 3,
      einzelpreis: 9.5,
      betrag: 28.5,
      bezahlt: false,
    },
    {
      id: 'b3',
      quelle: 'buchung',
      art: 'ausgabe',
      datum: `${jahr}-07-08`,
      bezeichnung: 'Heu',
      kategorie: 'Futter',
      person: null,
      notiz: null,
      alpakaIds: [],
      anzahl: 1,
      einzelpreis: 0,
      betrag: 45,
      bezahlt: true,
    },
    {
      id: 'b4',
      quelle: 'buchung',
      art: 'ausgabe',
      datum: `${jahr}-07-10`,
      bezeichnung: 'Hufpflege',
      kategorie: 'Tierarzt',
      person: null,
      notiz: null,
      alpakaIds: ['a1'],
      anzahl: 1,
      einzelpreis: 0,
      betrag: 60,
      bezahlt: true,
    },
    {
      id: 'b5',
      quelle: 'buchung',
      art: 'ausgabe',
      datum: `${jahr}-07-12`,
      bezeichnung: 'Wanderung mit Volksschule',
      kategorie: null,
      person: null,
      notiz: null,
      alpakaIds: ['a2', 'a3'],
      anzahl: 1,
      einzelpreis: 0,
      betrag: 0,
      bezahlt: true,
    },
  ];
  return liste.toSorted(
    (x, y) =>
      x.datum.localeCompare(y.datum) ||
      x.art.localeCompare(y.art) ||
      x.bezeichnung.localeCompare(y.bezeichnung),
  );
};
