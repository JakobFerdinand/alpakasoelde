/**
 * Editor state of the Kassenbuch: the drafts of the entry sheet, the Gutschein
 * form, the row editor and the cell editor, the Art switching between them, the
 * three save intents with their checks, and the follow-ups ("add as product?",
 * Gutschein retry, category suggestion). No Svelte: all state lives in the plain
 * `zustand` object, which the component passes in as `$state` so that binding and
 * rendering follow; tests pass a plain one. Read nested objects through
 * `zustand` after assigning them, never through the value that was assigned
 * (`$state` wraps it in a proxy).
 */

import { RequestGate, type ApiResult } from './api';
import { buchungVonEintrag, type AbrechnungBuchung, type AbrechnungEintrag } from './abrechnung';
import type { AbrechnungSitzung } from './abrechnungSitzung';
import {
  buchungVonEntwurf,
  entwurfVonEintrag,
  gegenbuchungIds,
  istKassenPerson,
  kassenPerson,
  leererEntwurf,
  regelMeldungen,
  rundeBetrag,
  validiereBuchung,
  verknuepfungVonEntwurf,
  type Entwurf,
  type Modus,
} from './buchungsregeln';
import {
  formatCurrency,
  formatDate,
  formatDateForInput,
  parseGermanDate,
  parseGermanNumber as toZahl,
} from './formatters';
import {
  artNachBezeichnung,
  istEinnahme,
  istKassenBuchung,
  istSystemprodukt,
  produktVorschlagen,
  type Buchungsart,
} from './kassenbuch';
import {
  kategorieAnfrage,
  kategorieSetzen,
  vorschlagUebernehmen,
  vorschlagVerwerfen,
  type KategorieAntwort,
} from './kategorieVorschlag';
import type { Produkt } from './produkte';

export type Richtung = 'einnahme' | 'ausgabe';
export type ChipArt = Buchungsart | 'gutschein';
export type ZellenFeld =
  'datum' | 'bezeichnung' | 'person' | 'kategorie' | 'anzahl' | 'einzelpreis' | 'betrag';

export interface BuchungsEditorZustand {
  sheetOffen: boolean;
  /** „Gespeichert: …“ der letzten Buchung aus dem Sheet. */
  sheetZuletzt: string;
  /** The permanent entry draft of the sheet. */
  erfassung: Entwurf;
  /** Set while the sheet shows the form for a new Gutschein. */
  gutschein: Entwurf | null;
  /** Row open in the row editor, with its draft. */
  bearbeiteId: string | null;
  bearbeitungsEntwurf: Entwurf;
  zelle: { id: string; feld: ZellenFeld; wert: string } | null;
  zelleSenden: boolean;
  senden: boolean;
  formFehler: string;
  /** Open question „„Bezeichnung“ als Produkt anlegen?“. */
  produktFrage: { name: string; preis: number } | null;
  /** Row whose delete button waits for the confirming second click. */
  loeschBestaetigung: string | null;
}

const heute = (): string => formatDateForInput(new Date().toISOString());

const neueErfassung = (art: Buchungsart, datum: string): Entwurf => ({
  ...leererEntwurf(istEinnahme(art) ? 'einnahme' : 'ausgabe'),
  datum,
});

export const leererEditorZustand = (): BuchungsEditorZustand => ({
  sheetOffen: false,
  sheetZuletzt: '',
  erfassung: neueErfassung('einnahme', heute()),
  gutschein: null,
  bearbeiteId: null,
  bearbeitungsEntwurf: leererEntwurf('einnahme'),
  zelle: null,
  zelleSenden: false,
  senden: false,
  formFehler: '',
  produktFrage: null,
  loeschBestaetigung: null,
});

/** The amount a draft would book, formatted; empty while there is none. */
export const vorschauBetrag = (entwurf: Entwurf): string => {
  const betrag =
    entwurf.art === 'einnahme'
      ? rundeBetrag(toZahl(entwurf.anzahl), toZahl(entwurf.einzelpreis))
      : toZahl(entwurf.betrag);
  return betrag > 0 ? formatCurrency(betrag) : '';
};

export interface BuchungsEditorOptionen {
  zustand: BuchungsEditorZustand;
  /** Selected year, for quick date input without a year in the row. */
  jahr: () => number;
  /** All entries of all years. */
  alleEintraege: () => AbrechnungEintrag[];
  produkte: () => Produkt[] | null;
  /** The write operations of the Abrechnung session. */
  speichern: AbrechnungSitzung['speichern'];
  loeschen: AbrechnungSitzung['loeschen'];
  gutscheinSpeichern: AbrechnungSitzung['gutscheinSpeichern'];
  gutscheinVerknuepfen: AbrechnungSitzung['gutscheinVerknuepfen'];
  sammelVerknuepfen: AbrechnungSitzung['sammelVerknuepfen'];
  produktAnlegen: (produkt: { name: string; preis: number }) => Promise<string | null>;
  jahrWechseln: (jahr: number) => void;
  /** Same signature as `apiRequest`, for the category suggestion. */
  request: <T>(path: string, options?: RequestInit) => Promise<ApiResult<T>>;
  /** The sheet saved a booking and is ready for the next one. */
  erfasst: () => void;
  /** The cursor is in the Kategorie field, so no suggestion may be written into it. */
  kategorieImFokus: () => boolean;
}

export const erstelleBuchungsEditor = (optionen: BuchungsEditorOptionen) => {
  const { zustand } = optionen;
  const kategorieAnfragen = new RequestGate();

  const findeProdukt = (name: string): Produkt | undefined =>
    (optionen.produkte() ?? []).find(
      (produkt) => produkt.name.trim().toLowerCase() === name.trim().toLowerCase(),
    );

  const entwurfVon = (eintrag: AbrechnungEintrag): Entwurf => ({
    ...entwurfVonEintrag(eintrag),
    // Beim Öffnen des Editors keinen Preis überschreiben: der gemerkte
    // Produktvorschlag entspricht der vorhandenen Bezeichnung.
    preisProduktId: findeProdukt(eintrag.bezeichnung)?.id ?? null,
  });

  const verknuepfungZuruecksetzen = (entwurf: Entwurf) => {
    entwurf.privatPerson = '';
    entwurf.gegenbuchungAuswahl = '';
  };

  // Art switching

  const bezeichnungWaehlen = (entwurf: Entwurf, bezeichnung: string) => {
    const vorherigeArt = entwurf.art;
    entwurf.art = artNachBezeichnung(entwurf.art, entwurf.bezeichnung, bezeichnung);
    if (entwurf.art !== vorherigeArt && !entwurf.gegenbuchungId) verknuepfungZuruecksetzen(entwurf);
    entwurf.bezeichnung = bezeichnung;
    if (istKassenBuchung(entwurf.art) && !istKassenPerson(entwurf.person)) entwurf.person = '';
  };

  /** Switches the direction of the entry draft, also for Kassenbewegungen. */
  const erfassungArtWaehlen = (richtung: Richtung) => {
    const erfassung = zustand.erfassung;
    if (istEinnahme(erfassung.art) === istEinnahme(richtung)) return;
    if (istSystemprodukt(erfassung.bezeichnung)) erfassung.bezeichnung = '';
    erfassung.art = richtung;
    verknuepfungZuruecksetzen(erfassung);
  };

  const gutscheinVerlassen = () => {
    zustand.gutschein = null;
    zustand.formFehler = '';
  };

  /** Neuer Gutschein: fixe Bezeichnung, speichert in die Gutscheine-Tabelle. */
  const startNeuGutschein = () => {
    zustand.gutschein = {
      ...leererEntwurf('einnahme'),
      bezeichnung: 'Gutschein',
      datum: zustand.erfassung.datum,
    };
    zustand.bearbeiteId = null;
    zustand.formFehler = '';
  };

  /** Richtung des Sheets; ein Gutschein ist eine Einnahme. */
  const richtungWaehlen = (richtung: Richtung) => {
    if (zustand.gutschein) {
      if (richtung === 'einnahme') return;
      gutscheinVerlassen();
    }
    erfassungArtWaehlen(richtung);
  };

  const artChipWaehlen = (art: ChipArt) => {
    if (art === 'gutschein') {
      startNeuGutschein();
      return;
    }
    gutscheinVerlassen();
    const richtung: Richtung = istEinnahme(art) ? 'einnahme' : 'ausgabe';
    erfassungArtWaehlen(richtung);
    const erfassung = zustand.erfassung;
    if (istKassenBuchung(art)) {
      bezeichnungWaehlen(erfassung, art === 'bareinlage' ? 'Bareinlage' : 'Barentnahme');
    } else if (istKassenBuchung(erfassung.art)) {
      erfassung.bezeichnung = '';
      erfassung.art = richtung;
      verknuepfungZuruecksetzen(erfassung);
    }
  };

  // Opening and closing

  const sheetOeffnen = () => {
    zustand.zelle = null;
    zustand.bearbeiteId = null;
    zustand.formFehler = '';
    zustand.sheetZuletzt = '';
    zustand.sheetOffen = true;
  };

  /** Closes the sheet and every open editor. */
  const abbrechen = () => {
    zustand.sheetOffen = false;
    zustand.gutschein = null;
    zustand.bearbeiteId = null;
    zustand.zelle = null;
    zustand.formFehler = '';
  };

  const erfassungLeeren = () => {
    zustand.erfassung = neueErfassung(zustand.erfassung.art, heute());
    zustand.formFehler = '';
  };

  /** Opens the row editor. */
  const zeileBearbeiten = (eintrag: AbrechnungEintrag) => {
    optionen.jahrWechseln(Number(eintrag.datum.slice(0, 4)));
    zustand.gutschein = null;
    zustand.sheetOffen = false;
    zustand.zelle = null;
    zustand.bearbeitungsEntwurf = entwurfVon(eintrag);
    zustand.formFehler = '';
    zustand.bearbeiteId = eintrag.id;
  };

  // Checks and follow-ups shared by the save intents

  /** Reports the first violated rule, if any. */
  const pruefen = (entwurf: Entwurf, modus: Modus = 'buchung'): boolean => {
    const verstoss = validiereBuchung(entwurf, modus)[0];
    if (verstoss) zustand.formFehler = verstoss.meldung;
    return !verstoss;
  };

  /** Runs one write of the sheet or row editor; resolves to whether it succeeded. */
  const absenden = async (schreiben: () => Promise<string | null>): Promise<boolean> => {
    zustand.senden = true;
    const fehler = await schreiben();
    zustand.senden = false;
    if (fehler) zustand.formFehler = fehler;
    return !fehler;
  };

  /**
   * Gespeicherte Einnahme ohne passendes Produkt: nach dem Anlegen fragen. Die
   * Frage prüft gegen alle Produkte, auch die nicht mehr im Sortiment.
   */
  const produktNachfragen = (art: Buchungsart, entwurf: Entwurf) => {
    const name = entwurf.bezeichnung.trim();
    if (art !== 'einnahme' || istSystemprodukt(name) || findeProdukt(name)) return;
    zustand.produktFrage = { name, preis: toZahl(entwurf.einzelpreis) };
  };

  // Save intent: entry sheet

  const erfassungSpeichern = async () => {
    const entwurf = zustand.erfassung;
    const art = entwurf.art;
    const fehlt = !entwurf.datum
      ? 'Bitte ein Datum angeben.'
      : art === 'einnahme' && entwurf.einzelpreis.trim() === ''
        ? 'Bitte Anzahl und Einzelpreis eintragen.'
        : art !== 'einnahme' && entwurf.betrag.trim() === ''
          ? 'Bitte den Betrag eintragen.'
          : null;
    if (fehlt) {
      zustand.formFehler = fehlt;
      return;
    }
    if (!pruefen(entwurf)) return;
    if (!(await absenden(() => optionen.speichern(buchungVonEntwurf(entwurf))))) return;
    produktNachfragen(art, entwurf);
    // Datum und Richtung bleiben stehen: Buchungsserien laufen ohne Umschalten.
    zustand.sheetZuletzt = `Gespeichert: ${entwurf.bezeichnung.trim()} (${vorschauBetrag(entwurf)})`;
    zustand.erfassung = neueErfassung(art, entwurf.datum);
    zustand.formFehler = '';
    optionen.erfasst();
  };

  const gutscheinAnlegen = async (entwurf: Entwurf) => {
    if (!entwurf.person.trim()) {
      zustand.formFehler = 'Bitte den Käufer angeben.';
      return;
    }
    if (!pruefen(entwurf, 'gutschein')) return;
    const gespeichert = await absenden(async () => {
      const ergebnis = await optionen.gutscheinSpeichern({
        datum: entwurf.datum,
        betrag: toZahl(entwurf.betrag),
        verkauftAn: entwurf.person.trim(),
        kassenVerknuepfung: verknuepfungVonEntwurf(entwurf),
      });
      if (ergebnis.fehler && ergebnis.id) {
        // Gutschein bereits gespeichert: beim Wiederholen nur die Zuordnung versuchen.
        zustand.gutschein = null;
        zustand.bearbeiteId = ergebnis.id;
        zustand.bearbeitungsEntwurf = { ...entwurf };
        optionen.jahrWechseln(Number(entwurf.datum.slice(0, 4)));
      }
      return ergebnis.fehler ?? null;
    });
    if (gespeichert) abbrechen();
  };

  /** Saves what the sheet shows: a new Gutschein or the entry draft. */
  const sheetSpeichern = () =>
    zustand.gutschein ? gutscheinAnlegen(zustand.gutschein) : erfassungSpeichern();

  // Save intent: row editor

  const zeileSpeichern = async () => {
    const id = zustand.bearbeiteId;
    if (id === null) return;
    const entwurf = zustand.bearbeitungsEntwurf;
    const modus: Modus = id.startsWith('g:') ? 'gutschein' : 'buchung';
    if (!pruefen(entwurf, modus)) return;

    // Sammelverknüpfung einer Kassenbewegung: vor jedem Schreiben die Summe prüfen.
    const alle = optionen.alleEintraege();
    const vorher = alle.find((eintrag) => eintrag.id === id);
    const sammelGeaendert =
      !!vorher &&
      istKassenBuchung(entwurf.art) &&
      !entwurf.verknuepfungLoesen &&
      [...entwurf.sammelIds].sort().join() !== gegenbuchungIds(vorher).sort().join();
    if (sammelGeaendert && entwurf.sammelIds.length > 0) {
      const summe = alle
        .filter((eintrag) => entwurf.sammelIds.includes(eintrag.id))
        .reduce((wert, eintrag) => wert + eintrag.betrag, 0);
      if (rundeBetrag(1, summe) !== rundeBetrag(1, toZahl(entwurf.betrag))) {
        zustand.formFehler = regelMeldungen.sammelSumme;
        return;
      }
    }

    const gespeichert = await absenden(async () => {
      if (modus === 'gutschein') {
        const wunsch = verknuepfungVonEntwurf(entwurf);
        return wunsch ? optionen.gutscheinVerknuepfen(id, wunsch) : null;
      }
      let fehler = await optionen.speichern(buchungVonEntwurf(entwurf), id);
      if (!fehler && sammelGeaendert) {
        fehler = await optionen.sammelVerknuepfen(id, [...entwurf.sammelIds]);
      }
      if (!fehler) produktNachfragen(entwurf.art, entwurf);
      return fehler;
    });
    if (gespeichert) abbrechen();
  };

  // Save intent: cell editor

  const zelleOeffnen = (eintrag: AbrechnungEintrag, feld: ZellenFeld) => {
    if (
      eintrag.gegenbuchungId &&
      istKassenBuchung(eintrag.art) &&
      (feld === 'betrag' || feld === 'person')
    ) {
      const partner = optionen
        .alleEintraege()
        .find((buchung) => buchung.id === eintrag.gegenbuchungId);
      zeileBearbeiten(partner ?? eintrag);
      return;
    }
    zustand.gutschein = null;
    zustand.bearbeiteId = null;
    zustand.formFehler = '';
    const werte: Record<ZellenFeld, string> = {
      datum: formatDate(eintrag.datum),
      bezeichnung: eintrag.bezeichnung,
      person: kassenPerson(eintrag.art, eintrag.person) ?? '',
      kategorie: eintrag.kategorie ?? '',
      anzahl: String(eintrag.anzahl),
      einzelpreis: String(eintrag.einzelpreis).replace('.', ','),
      betrag: String(eintrag.betrag).replace('.', ','),
    };
    zustand.zelle = { id: eintrag.id, feld, wert: werte[feld] };
    geoeffneterWert = werte[feld];
  };

  /** Value of the open cell before any typing. */
  let geoeffneterWert = '';

  /** Writes the typed value into `geaendert`; returns why it cannot be read, if so. */
  const zelleUebernehmen = (
    geaendert: AbrechnungEintrag,
    eintrag: AbrechnungEintrag,
    feld: ZellenFeld,
    wert: string,
  ): string | null => {
    switch (feld) {
      case 'datum': {
        // Schnelleingabe gilt für das Jahr der bestehenden Zeile.
        const jahr = Number(eintrag.datum.slice(0, 4)) || optionen.jahr();
        const iso = parseGermanDate(wert, jahr);
        if (iso) geaendert.datum = iso;
        else if (wert.trim() !== '') {
          return 'Das Datum konnte nicht gelesen werden — z. B. 412 für 4.12.';
        }
        break;
      }
      case 'bezeichnung': {
        const text = wert.trim();
        if (!text) return 'Die Bezeichnung darf nicht leer sein.';
        geaendert.art = artNachBezeichnung(eintrag.art, eintrag.bezeichnung, text);
        geaendert.bezeichnung = text;
        if (istKassenBuchung(geaendert.art)) {
          geaendert.alpakaIds = [];
          geaendert.kategorie = null;
          if (!istKassenPerson(geaendert.person)) geaendert.person = null;
        }
        break;
      }
      case 'person':
      case 'kategorie':
        geaendert[feld] = wert.trim() || null;
        break;
      case 'anzahl':
      case 'einzelpreis':
        geaendert[feld] = toZahl(wert);
        geaendert.betrag = rundeBetrag(geaendert.anzahl, geaendert.einzelpreis);
        break;
      case 'betrag':
        geaendert.betrag = toZahl(wert);
        break;
    }
    return null;
  };

  const zelleSpeichern = async () => {
    const edit = zustand.zelle;
    if (!edit || zustand.zelleSenden) return;
    const eintrag = optionen
      .alleEintraege()
      .find((e) => e.id === edit.id && e.quelle === 'buchung');
    if (!eintrag) {
      zustand.zelle = null;
      return;
    }
    const geaendert: AbrechnungEintrag = {
      ...eintrag,
      person: kassenPerson(eintrag.art, eintrag.person),
    };
    // Ungültige Eingaben: Hinweis setzen und die Zelle offen lassen, damit
    // sich der Wert korrigieren lässt (Escape setzt zurück).
    const unlesbar = zelleUebernehmen(geaendert, eintrag, edit.feld, edit.wert);
    if (unlesbar) {
      zustand.formFehler = unlesbar;
      return;
    }
    if (istKassenBuchung(geaendert.art) && !istKassenPerson(geaendert.person)) {
      // Eine Umwandlung zur Kassenbewegung verlangt zuerst die Personenauswahl.
      zustand.bearbeitungsEntwurf = { ...entwurfVon(geaendert), person: '' };
      zustand.bearbeiteId = geaendert.id;
      zustand.zelle = null;
      zustand.formFehler = regelMeldungen.kassenPerson;
      return;
    }
    // Unveränderte Zelle: nur schließen, nicht speichern.
    if (
      JSON.stringify(buchungVonEintrag(geaendert)) === JSON.stringify(buchungVonEintrag(eintrag))
    ) {
      zustand.zelle = null;
      return;
    }
    // Dieselben Regeln wie der Stift-Editor.
    if (!pruefen(entwurfVonEintrag(geaendert))) return;
    zustand.zelleSenden = true;
    const fehler = await optionen.speichern(buchungVonEintrag(geaendert), geaendert.id);
    zustand.zelleSenden = false;
    zustand.formFehler = fehler ?? '';
    if (!fehler) zustand.zelle = null;
    // Abgelehnt: die Zelle bleibt mit der Eingabe offen. Eine inzwischen angeklickte, noch
    // unveränderte Zelle weicht ihr; bereits Getipptes bleibt stehen.
    else if (!zustand.zelle || zustand.zelle.wert === geoeffneterWert) zustand.zelle = edit;
  };

  // Further actions on the table and the sheet

  /** The first call asks for confirmation, the second one for the same row deletes. */
  const loeschen = async (id: string) => {
    if (zustand.loeschBestaetigung !== id) {
      zustand.loeschBestaetigung = id;
      return;
    }
    zustand.loeschBestaetigung = null;
    const mitGegenbuchung = !!optionen.alleEintraege().find((eintrag) => eintrag.id === id)
      ?.gegenbuchungId;
    const fehler = await optionen.loeschen(id, mitGegenbuchung);
    if (fehler) zustand.formFehler = fehler;
  };

  const produktAnlegen = async () => {
    const frage = zustand.produktFrage;
    if (!frage) return;
    zustand.produktFrage = null;
    await optionen.produktAnlegen(frage);
  };

  const produktAblehnen = () => {
    zustand.produktFrage = null;
  };

  /**
   * Prefills the price of a newly chosen product in the open drafts. Price and
   * quantity changes and opening existing bookings keep the typed price.
   */
  const preiseVorschlagen = () => {
    const produkte = optionen.produkte() ?? [];
    if (zustand.bearbeiteId !== null) produktVorschlagen(zustand.bearbeitungsEntwurf, produkte);
    produktVorschlagen(zustand.erfassung, produkte);
  };

  /**
   * Kategorie-Vorschlag für neue Ausgaben: nach einer Tipppause erfragt. Call it
   * again after every change of the entry draft, its Bezeichnung or Art, or the
   * visibility of the sheet: it drops the previous suggestion. The returned
   * function cancels the pending request.
   */
  const kategorieVorschlagen = (): (() => void) | undefined => {
    const entwurf = zustand.erfassung;
    vorschlagVerwerfen(entwurf);
    const offen = zustand.sheetOffen && !zustand.gutschein;
    const bezeichnung = offen ? kategorieAnfrage(entwurf) : null;
    if (!bezeichnung) return;
    const signal = kategorieAnfragen.start();
    const pause = setTimeout(async () => {
      const antwort = await optionen.request<KategorieAntwort>(
        '/api/abrechnung/kategorie-vorschlag',
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ bezeichnung }),
          signal,
        },
      );
      // Ein Fehlschlag bleibt still: es ist nur ein Vorschlag.
      const gilt =
        kategorieAnfragen.isCurrent(signal) && zustand.erfassung === entwurf && !zustand.senden;
      if (antwort.ok && gilt && !optionen.kategorieImFokus()) {
        vorschlagUebernehmen(entwurf, bezeichnung, antwort.data);
      }
    }, 600);
    return () => {
      clearTimeout(pause);
      kategorieAnfragen.dispose();
    };
  };

  /** Wer selbst tippt, will keine Antwort mehr, auch nicht nach dem Leeren. */
  const kategorieEingeben = (entwurf: Entwurf, wert: string) => {
    kategorieAnfragen.dispose();
    kategorieSetzen(entwurf, wert);
  };

  return {
    sheetOeffnen,
    abbrechen,
    erfassungLeeren,
    zeileBearbeiten,
    zelleOeffnen,
    richtungWaehlen,
    artChipWaehlen,
    bezeichnungWaehlen,
    kategorieEingeben,
    sheetSpeichern,
    zeileSpeichern,
    zelleSpeichern,
    loeschen,
    produktAnlegen,
    produktAblehnen,
    preiseVorschlagen,
    kategorieVorschlagen,
  };
};
