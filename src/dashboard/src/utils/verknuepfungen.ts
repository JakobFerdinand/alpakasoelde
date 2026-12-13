import type { AbrechnungEintrag } from './abrechnung';
import { kassenPerson } from './kassenbuch';

export const gegenbuchungsArt = (art: AbrechnungEintrag['art']) =>
  art === 'ausgabe' ? 'bareinlage' : art === 'einnahme' ? 'barentnahme' : null;

/** Bereits verknüpfte oder anders zugeordnete Beträge dürfen nicht erneut verwendet werden. */
export const passendeKassenbewegungen = (
  eintraege: AbrechnungEintrag[],
  art: AbrechnungEintrag['art'],
  person: string,
  betrag: number,
): AbrechnungEintrag[] =>
  eintraege
    .filter(
      (eintrag) =>
        eintrag.quelle === 'buchung' &&
        eintrag.art === gegenbuchungsArt(art) &&
        !eintrag.gegenbuchungId &&
        kassenPerson(eintrag.art, eintrag.person) === person &&
        eintrag.betrag === betrag,
    )
    .toSorted((a, b) => b.datum.localeCompare(a.datum) || a.id.localeCompare(b.id));
