import type { AbrechnungEintrag } from './abrechnung';
import { kassenArtVon, kassenPerson } from './buchungsregeln';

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
        eintrag.art === kassenArtVon(art) &&
        !eintrag.gegenbuchungId &&
        kassenPerson(eintrag.art, eintrag.person) === person &&
        eintrag.betrag === betrag,
    )
    .toSorted((a, b) => b.datum.localeCompare(a.datum) || a.id.localeCompare(b.id));

const namenVergleich = new Intl.Collator('de-AT', { sensitivity: 'base', numeric: true });
const kaeufer = (eintrag: AbrechnungEintrag): string =>
  eintrag.art === 'einnahme' ? (eintrag.person?.trim() ?? '') : '';

const vergleicheBuchungen = (a: AbrechnungEintrag, b: AbrechnungEintrag): number => {
  const nameA = kaeufer(a);
  const nameB = kaeufer(b);
  return (
    a.datum.localeCompare(b.datum) ||
    Number(!nameA) - Number(!nameB) ||
    namenVergleich.compare(nameA, nameB) ||
    namenVergleich.compare(a.bezeichnung, b.bezeichnung) ||
    a.id.localeCompare(b.id)
  );
};

/** Aufsteigend nach Datum, dann Käufer; Einträge ohne Käufer folgen am selben Tag zuletzt. */
export const sortiereBuchungen = (eintraege: AbrechnungEintrag[]): AbrechnungEintrag[] =>
  eintraege.toSorted(vergleicheBuchungen);

export interface KassenbuchZeile {
  eintrag: AbrechnungEintrag;
  verbunden: boolean;
  gegenbuchung: boolean;
  nurKontext: boolean;
}

/**
 * Einnahme/Ausgabe zuerst, ihre explizit verknüpfte Kassenbewegung direkt danach.
 * Das Paar wird nach der Einnahme/Ausgabe sortiert. Partner außerhalb der
 * Auswahl bleiben als Kontext sichtbar; Summen verwenden weiterhin die Auswahl.
 */
export const kassenbuchZeilen = (
  auswahl: AbrechnungEintrag[],
  alleEintraege: AbrechnungEintrag[] = auswahl,
): KassenbuchZeile[] => {
  const nachId = new Map([...alleEintraege, ...auswahl].map((eintrag) => [eintrag.id, eintrag]));
  const auswahlIds = new Set(auswahl.map((eintrag) => eintrag.id));
  const gesehen = new Set<string>();
  const gruppen: KassenbuchZeile[][] = [];

  for (const eintrag of auswahl) {
    if (gesehen.has(eintrag.id)) continue;
    const partner = nachId.get(eintrag.gegenbuchungId ?? '');
    const verbunden =
      !!partner &&
      partner.id !== eintrag.id &&
      (eintrag.quelle === 'buchung' || eintrag.art === 'einnahme') &&
      (partner.quelle === 'buchung' || partner.art === 'einnahme') &&
      partner.gegenbuchungId === eintrag.id &&
      (kassenArtVon(eintrag.art) === partner.art || kassenArtVon(partner.art) === eintrag.art);
    const buchungen = verbunden
      ? kassenArtVon(eintrag.art)
        ? [eintrag, partner]
        : [partner, eintrag]
      : [eintrag];
    gruppen.push(
      buchungen.map((buchung, index) => {
        gesehen.add(buchung.id);
        return {
          eintrag: buchung,
          verbunden,
          gegenbuchung: index === 1,
          nurKontext: !auswahlIds.has(buchung.id),
        };
      }),
    );
  }
  return gruppen.toSorted((a, b) => vergleicheBuchungen(a[0].eintrag, b[0].eintrag)).flat();
};
