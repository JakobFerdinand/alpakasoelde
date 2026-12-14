import type { AbrechnungBuchung, AbrechnungEintrag } from './abrechnung';
import { istKassenBuchung, istSystemprodukt, type Buchungsart } from './kassenbuch';
import { parseGermanNumber as toZahl } from './formatters';
import type { Produkt } from './produkte';

/**
 * Buchungsregeln des Kassenbuchs an einem Ort.
 *
 * Der Server (`AbrechnungValidierung.cs` mit `KassenVerknuepfungen.cs` und
 * `KassenPersonen.cs`) bleibt die Autorität; dieses Modul spiegelt dieselben
 * Regeln für die sofortige Rückmeldung im Dashboard: die Prüfung
 * ({@link validiereBuchung}), die Übersetzung eines Editor-Entwurfs in die
 * API-Payload ({@link buchungVonEntwurf}), die KassenArt-Zuordnung der
 * Verknüpfungen (ADR 0005) und die gültigen Kassen-Personen (ADR 0004).
 * `test/buchungsregeln.test.ts` hält beide Seiten in der Parität.
 */

export type Modus = 'buchung' | 'gutschein';

/** Der Editor-Entwurf: alle Eingaben als Text, wie die Felder sie halten. */
export interface Entwurf {
  art: Buchungsart;
  datum: string;
  bezeichnung: string;
  kategorie: string;
  person: string;
  notiz: string;
  /** Tierbezug: Ereignisse sind Ausgaben mit mindestens einem Alpaka. */
  alpakaIds: string[];
  anzahl: string;
  einzelpreis: string;
  betrag: string;
  bezahlt: boolean;
  gegenbuchungId: string | null;
  privatPerson: string;
  gegenbuchungAuswahl: string;
  verknuepfungLoesen: boolean;
  /** Zuletzt vorgeschlagenes Produkt; manuelle Preisänderungen bleiben erhalten. */
  preisProduktId: string | null;
}

export const leererEntwurf = (art: Buchungsart): Entwurf => ({
  art,
  datum: '',
  bezeichnung: '',
  kategorie: '',
  person: '',
  notiz: '',
  alpakaIds: [],
  anzahl: '1',
  einzelpreis: '',
  betrag: '',
  bezahlt: true,
  gegenbuchungId: null,
  privatPerson: '',
  gegenbuchungAuswahl: '',
  verknuepfungLoesen: false,
  preisProduktId: null,
});

/** Übernimmt eine bestehende Zeile in den Editor (ohne Produktvorschlag). */
export const entwurfVonEintrag = (eintrag: AbrechnungEintrag): Entwurf => ({
  art: eintrag.art,
  datum: eintrag.datum,
  bezeichnung: eintrag.bezeichnung,
  kategorie: eintrag.kategorie ?? '',
  person: kassenPerson(eintrag.art, eintrag.person) ?? '',
  notiz: eintrag.notiz ?? '',
  alpakaIds: [...eintrag.alpakaIds],
  anzahl: String(eintrag.anzahl),
  einzelpreis: String(eintrag.einzelpreis),
  betrag: String(eintrag.betrag),
  bezahlt: eintrag.bezahlt,
  gegenbuchungId: eintrag.gegenbuchungId ?? null,
  privatPerson: eintrag.privatPerson ?? '',
  gegenbuchungAuswahl: eintrag.gegenbuchungId ?? '',
  verknuepfungLoesen: false,
  preisProduktId: null,
});

/** Rundet Anzahl × Einzelpreis auf zwei Nachkommastellen (Cent-Arithmetik). */
export const rundeBetrag = (anzahl: number, einzelpreis: number): number =>
  Math.round(anzahl * einzelpreis * 100) / 100;

/** Der deutsche Wortlaut jeder Regel; gepinnt im Paritätstest. */
export const regelMeldungen = {
  datum: 'Bitte ein Datum angeben.',
  bezeichnung: 'Bitte eine Bezeichnung angeben.',
  einnahmeAnzahl: 'Die Anzahl muss größer als 0 sein.',
  einnahmeEinzelpreis: 'Der Einzelpreis muss größer als 0 sein.',
  kassenPerson: 'Bitte eine Person auswählen.',
  kassenBetrag: 'Der Betrag muss größer als 0 sein.',
  ausgabeBetrag: 'Der Betrag darf nicht negativ sein.',
  ausgabeEreignis: 'Bei Betrag 0 bitte mindestens ein Alpaka auswählen.',
  ausgabeKategorie: 'Bitte eine Kategorie angeben.',
  verknuepfungPerson: 'Bitte eine Person für die Verknüpfung auswählen.',
  verknuepfungAuswahl: 'Bitte eine vorhandene Kassenbewegung auswählen oder eine neue anlegen.',
  verknuepfungOffeneEinnahme:
    'Eine offene Einnahme kann noch nicht mit einer Barentnahme verknüpft werden.',
  verknuepfungBetrag: 'Für eine Verknüpfung muss der Betrag größer als 0 sein.',
  gutscheinBetrag: 'Der Betrag muss größer als 0 sein.',
} as const;

export type RegelId = keyof typeof regelMeldungen;

export interface RegelVerstoss {
  regel: RegelId;
  meldung: string;
}

/**
 * Prüft einen Buchungs-Entwurf gegen alle Regeln und sammelt die Verstöße in
 * Prioritätsreihenfolge; der erste gilt als Meldung. `gutschein` prüft nur
 * Datum, Bezeichnung, Verknüpfung und Betrag — der Rest gehört der
 * Gutscheintabelle.
 */
export const validiereBuchung = (entwurf: Entwurf, modus: Modus = 'buchung'): RegelVerstoss[] => {
  const verstoesse: RegelVerstoss[] = [];
  const verstoß = (regel: RegelId): void => {
    verstoesse.push({ regel, meldung: regelMeldungen[regel] });
  };

  if (!entwurf.datum) verstoß('datum');
  if (!entwurf.bezeichnung.trim()) verstoß('bezeichnung');
  if (
    !istKassenBuchung(entwurf.art) &&
    !entwurf.verknuepfungLoesen &&
    (entwurf.privatPerson || entwurf.gegenbuchungId)
  ) {
    if (!istKassenPerson(entwurf.privatPerson)) verstoß('verknuepfungPerson');
    if (!entwurf.gegenbuchungAuswahl) verstoß('verknuepfungAuswahl');
    if (entwurf.art === 'einnahme' && !entwurf.bezahlt) verstoß('verknuepfungOffeneEinnahme');
    if (entwurf.art === 'ausgabe' && toZahl(entwurf.betrag) <= 0) verstoß('verknuepfungBetrag');
  }
  if (modus === 'gutschein') {
    if (toZahl(entwurf.betrag) <= 0) verstoß('gutscheinBetrag');
    return verstoesse;
  }
  if (entwurf.art === 'einnahme') {
    if (toZahl(entwurf.anzahl) <= 0) verstoß('einnahmeAnzahl');
    if (toZahl(entwurf.einzelpreis) <= 0) verstoß('einnahmeEinzelpreis');
  } else if (istKassenBuchung(entwurf.art)) {
    if (!istKassenPerson(entwurf.person)) verstoß('kassenPerson');
    if (toZahl(entwurf.betrag) <= 0) verstoß('kassenBetrag');
  } else {
    if (toZahl(entwurf.betrag) < 0) verstoß('ausgabeBetrag');
    // Betrag 0 ist ein reines Ereignis ohne Kosten und braucht einen Tierbezug.
    if (toZahl(entwurf.betrag) === 0 && entwurf.alpakaIds.length === 0) verstoß('ausgabeEreignis');
    if (toZahl(entwurf.betrag) > 0 && !entwurf.kategorie.trim()) verstoß('ausgabeKategorie');
  }
  return verstoesse;
};

/** Die Kassenbewegung, die eine Einnahme/Ausgabe begleitet (ADR 0005). */
export const kassenArtVon = (art: AbrechnungEintrag['art']): 'bareinlage' | 'barentnahme' | null =>
  art === 'ausgabe' ? 'bareinlage' : art === 'einnahme' ? 'barentnahme' : null;

export const KASSEN_PERSONEN = ['Marlene Diermair', 'Jakob Wegenschimmel'] as const;

export const istKassenPerson = (person: string | null | undefined): boolean =>
  KASSEN_PERSONEN.some((name) => name === person?.trim());

/** Alle Kassenbewegungen vor Einführung der Personenzuordnung stammen von Marlene. */
export const kassenPerson = (art: string, person: string | null | undefined): string | null =>
  (art === 'bareinlage' || art === 'barentnahme') && !person?.trim()
    ? KASSEN_PERSONEN[0]
    : (person ?? null);

/** Übersetzt den Verknüpfungswunsch des Entwurfs in die API-Payload. */
export const verknuepfungVonEntwurf = (
  entwurf: Entwurf,
): AbrechnungBuchung['kassenVerknuepfung'] => {
  if (entwurf.verknuepfungLoesen) return { loesen: true };
  if (istKassenBuchung(entwurf.art) || !entwurf.privatPerson) return undefined;
  return {
    person: entwurf.privatPerson,
    buchungId: entwurf.gegenbuchungAuswahl === 'neu' ? null : entwurf.gegenbuchungAuswahl,
  };
};

/** Überführt einen validierten Buchungs-Entwurf in die API-Payload. */
export const buchungVonEntwurf = (entwurf: Entwurf): AbrechnungBuchung => {
  if (istKassenBuchung(entwurf.art)) {
    return {
      art: entwurf.art,
      datum: entwurf.datum,
      bezeichnung: entwurf.bezeichnung.trim(),
      person: entwurf.person.trim(),
      notiz: entwurf.notiz.trim() || null,
      betrag: toZahl(entwurf.betrag),
      kassenVerknuepfung: verknuepfungVonEntwurf(entwurf),
    };
  }
  return entwurf.art === 'einnahme'
    ? {
        art: 'einnahme',
        datum: entwurf.datum,
        bezeichnung: entwurf.bezeichnung.trim(),
        person: entwurf.person.trim() || null,
        anzahl: toZahl(entwurf.anzahl),
        einzelpreis: toZahl(entwurf.einzelpreis),
        betrag: rundeBetrag(toZahl(entwurf.anzahl), toZahl(entwurf.einzelpreis)),
        bezahlt: entwurf.bezahlt,
        kassenVerknuepfung: verknuepfungVonEntwurf(entwurf),
      }
    : {
        art: 'ausgabe',
        datum: entwurf.datum,
        bezeichnung: entwurf.bezeichnung.trim(),
        kategorie: entwurf.kategorie.trim() || null,
        notiz: entwurf.notiz.trim() || null,
        alpakaIds: entwurf.alpakaIds.length > 0 ? entwurf.alpakaIds : null,
        betrag: toZahl(entwurf.betrag),
        kassenVerknuepfung: verknuepfungVonEntwurf(entwurf),
      };
};

/** Einmalige Bezeichnungen der bestehenden Einträge, nach Buchungsart, für die Vorschläge des Bezeichnungs-Dropdowns. */
const bezeichnungsVorschlaege = (
  eintraege: AbrechnungEintrag[],
  art: AbrechnungEintrag['art'],
): string[] =>
  [
    ...new Set(
      eintraege.filter((eintrag) => eintrag.art === art).map((eintrag) => eintrag.bezeichnung),
    ),
  ].sort((x, y) => x.localeCompare(y, 'de'));

export interface BezeichnungsVorschlag {
  text: string;
  hinweis?: string;
}

/**
 * Bezeichnungs-Vorschläge für Einnahmen: Produkte im Sortiment immer zuerst
 * (alphabetisch, mit dezentem „Produkt“-Hinweis), danach die übrigen
 * einmaligen Bezeichnungen der Einnahme-Einträge.
 */
export const einnahmeBezeichnungen = (
  eintraege: AbrechnungEintrag[],
  produkte: Produkt[],
): BezeichnungsVorschlag[] => {
  const produkteImSortiment = produkte
    .filter((produkt) => produkt.sortimentAus === null && !istSystemprodukt(produkt.name))
    .map((produkt) => produkt.name)
    .sort((x, y) => x.localeCompare(y, 'de'));
  const produktNamen = new Set(produkteImSortiment.map((name) => name.trim().toLowerCase()));
  return [
    { text: 'Bareinlage', hinweis: 'System' },
    ...produkteImSortiment.map((name) => ({ text: name, hinweis: 'Produkt' })),
    ...bezeichnungsVorschlaege(eintraege, 'einnahme')
      .filter((name) => !istSystemprodukt(name) && !produktNamen.has(name.trim().toLowerCase()))
      .map((name) => ({ text: name })),
  ];
};

/** Systemprodukt plus bisherige Ausgaben, ohne doppelte Systemnamen. */
export const ausgabeBezeichnungen = (eintraege: AbrechnungEintrag[]): BezeichnungsVorschlag[] => [
  { text: 'Barentnahme', hinweis: 'System' },
  ...bezeichnungsVorschlaege(eintraege, 'ausgabe')
    .filter((name) => !istSystemprodukt(name))
    .map((text) => ({ text })),
];

/** Feste Ausgaben-Kategorien plus bereits verwendete eigene. */
export const kategorieVorschlaege = (eintraege: AbrechnungEintrag[]): string[] => {
  const feste = ['Futter', 'Tierarzt', 'Produkte', 'Utensilien', 'Weiteres'];
  const eigene = new Set(
    eintraege
      .filter((eintrag) => eintrag.art === 'ausgabe' && eintrag.kategorie)
      .map((eintrag) => eintrag.kategorie as string),
  );
  return [
    ...feste,
    ...[...eigene]
      .filter((kategorie) => !feste.includes(kategorie))
      .sort((x, y) => x.localeCompare(y, 'de')),
  ];
};

/** Bestehende Kunden aus Einnahmen-Zeilen (inkl. Gutschein-Käufern). */
export const kundenVorschlaege = (eintraege: AbrechnungEintrag[]): string[] => {
  const kunden = new Set(
    eintraege
      .filter((eintrag) => eintrag.art === 'einnahme' && eintrag.person)
      .map((eintrag) => eintrag.person as string),
  );
  return [...kunden].sort((x, y) => x.localeCompare(y, 'de'));
};
