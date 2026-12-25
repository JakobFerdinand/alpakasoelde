import type { AbrechnungEintrag } from './abrechnung';
import { gegenbuchungIds, kassenArtVon, kassenPerson } from './buchungsregeln';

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

/** Ob die Buchung zu einer Sammelverknüpfung gehört, als Kassenbewegung oder als Teil davon. */
export const istSammelVerknuepft = (
  eintrag: AbrechnungEintrag,
  eintraege: AbrechnungEintrag[],
): boolean => {
  if (gegenbuchungIds(eintrag).length > 1) return true;
  const partner = eintraege.find((buchung) => buchung.id === eintrag.gegenbuchungId);
  return !!partner && gegenbuchungIds(partner).length > 1;
};

/** Buchungen, die zu dieser Kassenbewegung gehören dürfen: frei oder schon mit ihr verknüpft. */
export const sammelKandidaten = (
  eintraege: AbrechnungEintrag[],
  kasse: AbrechnungEintrag,
): AbrechnungEintrag[] =>
  eintraege
    .filter(
      (eintrag) =>
        eintrag.quelle === 'buchung' &&
        kassenArtVon(eintrag.art) === kasse.art &&
        eintrag.bezahlt &&
        eintrag.betrag > 0 &&
        (!eintrag.gegenbuchungId || eintrag.gegenbuchungId === kasse.id),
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
 * Einnahmen/Ausgaben zuerst, ihre explizit verknüpfte Kassenbewegung direkt danach.
 * Die Gruppe wird nach ihrer ersten Einnahme/Ausgabe sortiert. Partner außerhalb der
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
    const kasse = kassenArtVon(eintrag.art) ? nachId.get(eintrag.gegenbuchungId ?? '') : eintrag;
    // Der Server schreibt Verknüpfungen nur atomisch; gegenseitig gesetzt und von passender Kassenart genügt hier.
    const mitglieder = (kasse ? gegenbuchungIds(kasse) : [])
      .map((id) => nachId.get(id))
      .filter(
        (buchung): buchung is AbrechnungEintrag =>
          !!buchung &&
          buchung.gegenbuchungId === kasse?.id &&
          kassenArtVon(buchung.art) === kasse?.art,
      )
      .toSorted(vergleicheBuchungen);
    const verbunden =
      !!kasse && (kasse === eintrag ? mitglieder.length > 0 : mitglieder.includes(eintrag));
    const buchungen = verbunden && kasse ? [...mitglieder, kasse] : [eintrag];
    gruppen.push(
      buchungen.map((buchung, index) => {
        gesehen.add(buchung.id);
        return {
          eintrag: buchung,
          verbunden,
          gegenbuchung: index > 0,
          nurKontext: !auswahlIds.has(buchung.id),
        };
      }),
    );
  }
  return gruppen.toSorted((a, b) => vergleicheBuchungen(a[0].eintrag, b[0].eintrag)).flat();
};
