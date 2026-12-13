import { kassenbewegungenNachPerson, type AbrechnungEintrag } from './abrechnung';
import { istEinnahme } from './kassenbuch';

/** Abgeschlossene Jahre bis Jahresende, das laufende und künftige Jahre nur bis heute am Hof. */
export const rueckzahlungsStichtag = (jahr: number, jetzt = new Date()): string => {
  const teile = new Intl.DateTimeFormat('en', {
    timeZone: 'Europe/Vienna',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(jetzt);
  const teil = (typ: Intl.DateTimeFormatPartTypes) =>
    teile.find((wert) => wert.type === typ)!.value;
  const heute = `${teil('year')}-${teil('month')}-${teil('day')}`;
  const jahresende = `${jahr}-12-31`;
  return jahresende < heute ? jahresende : heute;
};

const cent = (betrag: number): number => Math.round(betrag * 100);

/**
 * Bestand aus allen bezahlten Buchungen bis zum Stichtag, Startwert 0.
 * Entnahmen gelten als Rückzahlungen an die zugeordnete Person. Eine
 * Überentnahme reduziert niemals die offene Einlage einer anderen Person.
 */
export const rueckzahlungsrechnung = (eintraege: AbrechnungEintrag[], stichtag: string) => {
  const buchungen = eintraege.filter(
    (eintrag) => eintrag.bezahlt && eintrag.datum !== '' && eintrag.datum <= stichtag,
  );
  const bestandCent = buchungen.reduce(
    (summe, eintrag) => summe + (istEinnahme(eintrag.art) ? 1 : -1) * cent(eintrag.betrag),
    0,
  );
  const personen = kassenbewegungenNachPerson(buchungen).map((gruppe) => {
    const eingelegtCent = cent(gruppe.bareinlagen);
    const entnommenCent = cent(gruppe.barentnahmen);
    const saldoCent = eingelegtCent - entnommenCent;
    return {
      ...gruppe,
      bareinlagen: eingelegtCent / 100,
      barentnahmen: entnommenCent / 100,
      saldo: saldoCent / 100,
      nochEingelegt: Math.max(saldoCent, 0) / 100,
      mehrEntnommen: Math.max(-saldoCent, 0) / 100,
    };
  });
  const offenCent = personen.reduce((summe, person) => summe + cent(person.nochEingelegt), 0);
  return {
    personen,
    bestand: bestandCent / 100,
    offeneEinlagen: offenCent / 100,
    verbleibend: (bestandCent - offenCent) / 100,
    fehlbetrag: Math.max(offenCent - bestandCent, 0) / 100,
  };
};
