<script lang="ts">
  // Editierbare Eingabetabelle mit einer gemeinsamen Betragsspalte.
  // Der +/−-Umschalter wählt Einnahme/Ausgabe; Bareinlage und Barentnahme
  // stehen als Systemprodukte in der jeweiligen Bezeichnungs-Auswahl.
  // Bestehende Zeilen werden per Klick in den
  // Zellen geändert oder über den Stift komplett bearbeitet (Notiz, Alpakas,
  // bezahlt). Eine Ausgabe mit Alpaka-Auswahl ist ein Ereignis, mit Betrag 0
  // ein reines Ereignis ohne Kosten. Verkaufte Gutscheine erscheinen
  // mit Herkunfts-Badge; nur ihre Barentnahme-Zuordnung ist editierbar.
  import {
    formatCurrency,
    formatDate,
    formatDateForInput,
    parseGermanDate,
    parseGermanNumber as toZahl,
  } from '../../utils/formatters';
  import {
    ausgabenSumme,
    buchungVonEintrag,
    einnahmenSumme,
    type AbrechnungBuchung,
    type AbrechnungEintrag,
  } from '../../utils/abrechnung';
  import type { Produkt } from '../../utils/produkte';
  import {
    artNachBezeichnung,
    istEinnahme,
    istKassenBuchung,
    istKassenPerson,
    kassenPerson,
    KASSEN_PERSONEN,
    istSystemprodukt,
    produktVorschlagen,
    type Buchungsart as Art,
  } from '../../utils/kassenbuch';
  import VorschlagsEingabe from './VorschlagsEingabe.svelte';
  import AlpakaAuswahl from './AlpakaAuswahl.svelte';
  import KassenVerknuepfungAuswahl from './KassenVerknuepfungAuswahl.svelte';
  import KassenbuchVorschau from './KassenbuchVorschau.svelte';
  import { kassenbuchZeilen } from '../../utils/verknuepfungen';
  import { onEditorRowKeydown } from '../../utils/tableEditor';
  import type { Snippet } from 'svelte';
  import { Check, Pencil, Plus, Trash2, X } from '@lucide/svelte';

  let {
    jahr,
    eintraege,
    alleEintraege = eintraege,
    onJahrWechsel = () => {},
    alpakas,
    produkte,
    onSpeichern,
    onLoeschen,
    onGutscheinSpeichern,
    onGutscheinVerknuepfung,
    onProduktAnlegen,
  }: {
    jahr: number;
    eintraege: AbrechnungEintrag[];
    alleEintraege?: AbrechnungEintrag[];
    onJahrWechsel?: (jahr: number) => void;
    alpakas: { id: string; name: string }[] | null;
    produkte: Produkt[] | null;
    onSpeichern: (buchung: AbrechnungBuchung, id?: string) => Promise<string | null>;
    onLoeschen: (id: string, mitGegenbuchung?: boolean) => Promise<string | null>;
    onGutscheinSpeichern: (gutschein: {
      datum: string;
      betrag: number;
      verkauftAn: string;
      kassenVerknuepfung?: AbrechnungBuchung['kassenVerknuepfung'];
    }) => Promise<{ id?: string; fehler?: string }>;
    onGutscheinVerknuepfung: (
      id: string,
      wunsch: NonNullable<AbrechnungBuchung['kassenVerknuepfung']>,
    ) => Promise<string | null>;
    onProduktAnlegen: (produkt: { name: string; preis: number }) => Promise<string | null>;
  } = $props();

  type Modus = 'buchung' | 'gutschein';

  /** Badge-Text der Kassenbewegungen, für Kassenbuch und Monatsraster. */
  const kassenLabel = (art: Art): string => (art === 'bareinlage' ? 'Bareinlage' : 'Barentnahme');

  type Entwurf = {
    art: Art;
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
  };

  const leererEntwurf = (art: Art): Entwurf => ({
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

  const entwurfVon = (eintrag: AbrechnungEintrag): Entwurf => {
    const passendesProdukt = findeProdukt(eintrag.bezeichnung, false);
    return {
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
      // Beim Öffnen des Editors keinen Preis überschreiben: der gemerkte
      // Produktvorschlag entspricht der vorhandenen Bezeichnung.
      preisProduktId: passendesProdukt?.id ?? null,
    };
  };

  let neuOffen = $state(false);
  let neuerModus = $state<'buchung' | 'gutschein'>('buchung');
  let neuerEntwurf = $state<Entwurf>(leererEntwurf('einnahme'));
  let bearbeiteId = $state<string | null>(null);
  let bearbeitungsEntwurf = $state<Entwurf>(leererEntwurf('einnahme'));
  let loeschBestaetigung = $state<string | null>(null);
  let detailsId = $state<string | null>(null);
  let formFehler = $state('');
  let senden = $state(false);

  /**
   * Offene Frage „„Bezeichnung“ als Produkt anlegen?“ nach dem Speichern einer
   * Einnahme, deren Bezeichnung keinem Produkt entspricht; im Stil der
   * Zwei-Klick-Bestätigungen als Inline-Zeile in der Tabelle.
   */
  let produktFrage = $state<{ name: string; preis: number } | null>(null);

  const einnahmen = $derived(einnahmenSumme(eintraege));
  const ausgaben = $derived(ausgabenSumme(eintraege));
  const saldo = $derived(einnahmen - ausgaben);
  const zeilen = $derived(kassenbuchZeilen(eintraege, alleEintraege));
  const hatKontext = $derived(zeilen.some((zeile) => zeile.nurKontext));

  /** Neue Gutschein-Zeile: fixe Bezeichnung, speichert in die Gutscheine-Tabelle. */
  const startNeuGutschein = () => {
    const entwurf = leererEntwurf('einnahme');
    entwurf.bezeichnung = 'Gutschein';
    neuerEntwurf = entwurf;
    neuerModus = 'gutschein';
    bearbeiteId = null;
    formFehler = '';
    neuOffen = true;
  };

  const startBearbeiten = (eintrag: AbrechnungEintrag) => {
    onJahrWechsel(Number(eintrag.datum.slice(0, 4)));
    neuOffen = false;
    zelle = null;
    bearbeitungsEntwurf = entwurfVon(eintrag);
    formFehler = '';
    bearbeiteId = eintrag.id;
  };

  const abbrechen = () => {
    neuOffen = false;
    neuerModus = 'buchung';
    bearbeiteId = null;
    zelle = null;
    formFehler = '';
  };

  /**
   * Permanente Erfassungszeile: steht unten in der Tabelle; Enter legt an
   * und hält die Zeile offen (Datum bleibt stehen, Fokus springt auf die
   * Bezeichnung) — für schnelle Buchungsfolgen. Die gewählte Buchungsart
   * entscheidet über Einnahme/Ausgabe, nicht die Betragseingabe.
   */
  const heute = () => formatDateForInput(new Date().toISOString());
  let erfassung = $state({ ...leererEntwurf('einnahme'), datum: heute() });
  let erfassungDatumEingabe = $state(formatDate(heute()));

  /**
   * Die Buchungsart der Erfassungszeile steht am Zeilenanfang: + = Einnahme,
   * − = Ausgabe (klickbar und per Taste), auch für Kassenbewegungen.
   */
  const erfassungArtWaehlen = (art: 'einnahme' | 'ausgabe') => {
    if (istEinnahme(erfassung.art) === istEinnahme(art)) return;
    if (istSystemprodukt(erfassung.bezeichnung)) erfassung.bezeichnung = '';
    erfassung.art = art;
    erfassung.privatPerson = '';
    erfassung.gegenbuchungAuswahl = '';
  };

  const bezeichnungWaehlen = (entwurf: Entwurf, bezeichnung: string) => {
    const vorherigeArt = entwurf.art;
    entwurf.art = artNachBezeichnung(entwurf.art, entwurf.bezeichnung, bezeichnung);
    if (entwurf.art !== vorherigeArt && !entwurf.gegenbuchungId) {
      entwurf.privatPerson = '';
      entwurf.gegenbuchungAuswahl = '';
    }
    entwurf.bezeichnung = bezeichnung;
    if (istKassenBuchung(entwurf.art) && !istKassenPerson(entwurf.person)) entwurf.person = '';
  };

  /** Übernimmt die Schnelleingabe ins Entwurfs-Datum und zeigt es formatiert. */
  const erfassungDatumUebernehmen = () => {
    const iso = parseGermanDate(erfassungDatumEingabe, jahr);
    if (iso) {
      erfassung.datum = iso;
      erfassungDatumEingabe = formatDate(iso);
    }
  };

  /** Live-Vorschau der Schnelleingabe; verschwindet, sobald das Datum übernommen ist. */
  const erfassungDatumVorschau = $derived.by(() => {
    if (erfassungDatumEingabe.trim() === '') return '';
    const iso = parseGermanDate(erfassungDatumEingabe, jahr);
    return iso && iso !== erfassung.datum ? `→ ${formatDate(iso)}` : '';
  });

  const erfassungLeeren = () => {
    erfassung = {
      ...leererEntwurf(istEinnahme(erfassung.art) ? 'einnahme' : 'ausgabe'),
      datum: heute(),
    };
    erfassungDatumEingabe = formatDate(heute());
    formFehler = '';
  };

  /**
   * + und − schalten die Buchungsart der Erfassungszeile, solange der Fokus
   * in der Zeile ist. In Zahl- und leeren Textfeldern wird die Taste
   * abgefangen; in gefüllten Textfeldern tippt sie als Zeichen (Bindestrich
   * in „Anna-Lena“), damit Namen nicht plötzlich die Buchungsart ändern.
   */
  const artWahlKeydown = (event: KeyboardEvent) => {
    if (event.key !== '+' && event.key !== '-') return;
    if (event.ctrlKey || event.metaKey || event.altKey) return;
    const ziel = event.target;
    const schaltbar =
      ziel instanceof HTMLButtonElement
        ? true
        : ziel instanceof HTMLInputElement
          ? ziel.inputMode === 'decimal' || ziel.inputMode === 'numeric' || ziel.value.trim() === ''
          : false;
    if (!schaltbar) return;
    event.preventDefault();
    erfassungArtWaehlen(event.key === '+' ? 'einnahme' : 'ausgabe');
  };

  /** Fokus auf die Bezeichnung der Erfassungszeile — die nächste Buchung beginnt. */
  let erfassungsBezeichnung = $state<null | { fokusieren: () => void }>(null);
  const fokusErfassung = () => erfassungsBezeichnung?.fokusieren();

  /** Überführt einen validierten Buchungs-Entwurf in die API-Payload. */
  const verknuepfungVonEntwurf = (entwurf: Entwurf): AbrechnungBuchung['kassenVerknuepfung'] => {
    if (entwurf.verknuepfungLoesen) return { loesen: true };
    if (istKassenBuchung(entwurf.art) || !entwurf.privatPerson) return undefined;
    return {
      person: entwurf.privatPerson,
      buchungId: entwurf.gegenbuchungAuswahl === 'neu' ? null : entwurf.gegenbuchungAuswahl,
    };
  };

  const buchungVonEntwurf = (entwurf: Entwurf): AbrechnungBuchung => {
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
          betrag: Math.round(toZahl(entwurf.anzahl) * toZahl(entwurf.einzelpreis) * 100) / 100,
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

  async function erfassungSpeichern() {
    const art = erfassung.art;
    if (!erfassung.datum) {
      formFehler = 'Bitte ein Datum angeben.';
      return;
    }
    if (art === 'einnahme' && erfassung.einzelpreis.trim() === '') {
      formFehler = 'Bitte Anzahl und Einzelpreis eintragen.';
      return;
    }
    if ((art === 'ausgabe' || istKassenBuchung(art)) && erfassung.betrag.trim() === '') {
      formFehler = 'Bitte den Betrag eintragen.';
      return;
    }
    const entwurf: Entwurf = erfassung;
    const fehler = validiere(entwurf, 'buchung');
    if (fehler) {
      formFehler = fehler;
      return;
    }
    senden = true;
    const error = await onSpeichern(buchungVonEntwurf(entwurf));
    senden = false;
    if (error) {
      formFehler = error;
      return;
    }
    // Gespeicherte Einnahme ohne passendes Produkt: nach dem Anlegen fragen.
    if (art === 'einnahme' && !produktBekannt(entwurf.bezeichnung)) {
      produktFrage = { name: entwurf.bezeichnung.trim(), preis: toZahl(entwurf.einzelpreis) };
    }
    // Die gewählte Buchungsart bleibt stehen — Buchungsserien derselben Art
    // laufen ohne erneutes Umschalten.
    const datum = entwurf.datum;
    erfassung = { ...leererEntwurf(istEinnahme(art) ? 'einnahme' : 'ausgabe'), datum };
    erfassungDatumEingabe = formatDate(datum);
    formFehler = '';
    fokusErfassung();
  }

  /**
   * Zellen-Klick-Editierung: eine Zelle wird per Klick zum Eingabefeld und
   * speichert als komplette Buchung (PUT) — Enter/Klick daneben übernimmt,
   * Escape setzt zurück. Was keine Zelle abdeckt (Notiz, Alpakas, bezahlt),
   * bleibt im Stift-Editor.
   */
  type ZellenFeld =
    'datum' | 'bezeichnung' | 'person' | 'kategorie' | 'anzahl' | 'einzelpreis' | 'betrag';

  let zelle = $state<{ id: string; feld: ZellenFeld; wert: string } | null>(null);
  let zelleSenden = $state(false);

  const zelleOeffnen = (eintrag: AbrechnungEintrag, feld: ZellenFeld) => {
    if (
      eintrag.gegenbuchungId &&
      istKassenBuchung(eintrag.art) &&
      (feld === 'betrag' || feld === 'person')
    ) {
      const partner = alleEintraege.find((buchung) => buchung.id === eintrag.gegenbuchungId);
      if (partner) startBearbeiten(partner);
      return;
    }
    neuOffen = false;
    bearbeiteId = null;
    formFehler = '';
    const werte: Record<ZellenFeld, string> = {
      datum: formatDate(eintrag.datum),
      bezeichnung: eintrag.bezeichnung,
      person: kassenPerson(eintrag.art, eintrag.person) ?? '',
      kategorie: eintrag.kategorie ?? '',
      anzahl: String(eintrag.anzahl),
      einzelpreis: String(eintrag.einzelpreis).replace('.', ','),
      betrag: String(eintrag.betrag).replace('.', ','),
    };
    zelle = { id: eintrag.id, feld, wert: werte[feld] };
  };

  async function zelleSpeichern() {
    if (!zelle || zelleSenden) return;
    const edit = zelle;
    const eintrag = alleEintraege.find((e) => e.id === edit.id && e.quelle === 'buchung');
    if (!eintrag) {
      zelle = null;
      return;
    }
    const geaendert: AbrechnungEintrag = {
      ...eintrag,
      person: kassenPerson(eintrag.art, eintrag.person),
    };
    // Ungültige Eingaben: Hinweis setzen und die Zelle offen lassen, damit
    // sich der Wert korrigieren lässt (Escape setzt zurück).
    switch (edit.feld) {
      case 'datum': {
        // Schnelleingabe gilt für das Jahr der bestehenden Zeile.
        const iso = parseGermanDate(edit.wert, Number(eintrag.datum.slice(0, 4)) || jahr);
        if (iso) {
          geaendert.datum = iso;
        } else if (edit.wert.trim() !== '') {
          formFehler = 'Das Datum konnte nicht gelesen werden — z. B. 412 für 4.12.';
          return;
        }
        break;
      }
      case 'bezeichnung': {
        const text = edit.wert.trim();
        if (text) {
          geaendert.art = artNachBezeichnung(eintrag.art, eintrag.bezeichnung, text);
          geaendert.bezeichnung = text;
          if (istKassenBuchung(geaendert.art)) {
            geaendert.alpakaIds = [];
            geaendert.kategorie = null;
            if (!istKassenPerson(geaendert.person)) geaendert.person = null;
          }
        } else {
          formFehler = 'Die Bezeichnung darf nicht leer sein.';
          return;
        }
        break;
      }
      case 'person':
        geaendert.person = edit.wert.trim() || null;
        break;
      case 'kategorie':
        geaendert.kategorie = edit.wert.trim() || null;
        break;
      case 'anzahl':
        geaendert.anzahl = toZahl(edit.wert);
        geaendert.betrag = Math.round(geaendert.anzahl * geaendert.einzelpreis * 100) / 100;
        break;
      case 'einzelpreis':
        geaendert.einzelpreis = toZahl(edit.wert);
        geaendert.betrag = Math.round(geaendert.anzahl * geaendert.einzelpreis * 100) / 100;
        break;
      case 'betrag':
        geaendert.betrag = toZahl(edit.wert);
        break;
    }
    if (istKassenBuchung(geaendert.art) && !istKassenPerson(geaendert.person)) {
      // Eine Umwandlung zur Kassenbewegung verlangt zuerst die Personenauswahl.
      bearbeitungsEntwurf = entwurfVon(geaendert);
      bearbeitungsEntwurf.person = '';
      bearbeiteId = geaendert.id;
      zelle = null;
      formFehler = 'Bitte eine Person auswählen.';
      return;
    }
    // Unveränderte Zelle: nur schließen, nicht speichern.
    if (
      JSON.stringify(buchungVonEintrag(geaendert)) === JSON.stringify(buchungVonEintrag(eintrag))
    ) {
      zelle = null;
      return;
    }
    const fehler =
      geaendert.art === 'einnahme' && (geaendert.anzahl <= 0 || geaendert.einzelpreis <= 0)
        ? 'Anzahl und Einzelpreis müssen größer als 0 sein.'
        : geaendert.art === 'ausgabe' && geaendert.betrag < 0
          ? 'Der Betrag darf nicht negativ sein.'
          : istKassenBuchung(geaendert.art) && geaendert.betrag <= 0
            ? 'Der Betrag muss größer als 0 sein.'
            : null;
    if (fehler) {
      formFehler = fehler;
      return;
    }
    zelleSenden = true;
    const error = await onSpeichern(buchungVonEintrag(geaendert), geaendert.id);
    zelleSenden = false;
    formFehler = error ?? '';
    zelle = null;
  }

  /** Fokussiert und markiert das Feld gleich beim Einhängen (Zellen-Editor). */
  const fokussieren = (element: HTMLInputElement | HTMLSelectElement) => {
    element.focus();
    if (element instanceof HTMLInputElement) element.select();
  };

  const zelleKeydown = (event: KeyboardEvent) => {
    if (event.key === 'Enter' && !zelleSenden) {
      event.preventDefault();
      void zelleSpeichern();
    } else if (event.key === 'Escape') {
      zelle = null;
    }
  };

  const vorschauBetrag = (entwurf: Entwurf): string => {
    if (entwurf.art === 'einnahme') {
      const betrag = toZahl(entwurf.anzahl) * toZahl(entwurf.einzelpreis);
      return betrag > 0 ? formatCurrency(Math.round(betrag * 100) / 100) : '';
    }
    return toZahl(entwurf.betrag) > 0 ? formatCurrency(toZahl(entwurf.betrag)) : '';
  };

  const validiere = (entwurf: Entwurf, modus: Modus): string | null => {
    if (!entwurf.datum) return 'Bitte ein Datum angeben.';
    if (!entwurf.bezeichnung.trim()) return 'Bitte eine Bezeichnung angeben.';
    if (
      !istKassenBuchung(entwurf.art) &&
      !entwurf.verknuepfungLoesen &&
      (entwurf.privatPerson || entwurf.gegenbuchungId)
    ) {
      if (!istKassenPerson(entwurf.privatPerson))
        return 'Bitte eine Person für die Verknüpfung auswählen.';
      if (!entwurf.gegenbuchungAuswahl)
        return 'Bitte eine vorhandene Kassenbewegung auswählen oder eine neue anlegen.';
      if (entwurf.art === 'einnahme' && !entwurf.bezahlt)
        return 'Eine offene Einnahme kann noch nicht mit einer Barentnahme verknüpft werden.';
      if (entwurf.art === 'ausgabe' && toZahl(entwurf.betrag) <= 0)
        return 'Für eine Verknüpfung muss der Betrag größer als 0 sein.';
    }
    if (modus === 'gutschein') {
      if (toZahl(entwurf.betrag) <= 0) return 'Der Betrag muss größer als 0 sein.';
      return null;
    }
    if (entwurf.art === 'einnahme') {
      if (toZahl(entwurf.anzahl) <= 0) return 'Die Anzahl muss größer als 0 sein.';
      if (toZahl(entwurf.einzelpreis) <= 0) return 'Der Einzelpreis muss größer als 0 sein.';
    } else if (istKassenBuchung(entwurf.art)) {
      if (!istKassenPerson(entwurf.person)) return 'Bitte eine Person auswählen.';
      if (toZahl(entwurf.betrag) <= 0) return 'Der Betrag muss größer als 0 sein.';
    } else {
      if (toZahl(entwurf.betrag) < 0) return 'Der Betrag darf nicht negativ sein.';
      // Betrag 0 ist ein reines Ereignis ohne Kosten und braucht einen Tierbezug.
      if (toZahl(entwurf.betrag) === 0 && entwurf.alpakaIds.length === 0) {
        return 'Bei Betrag 0 bitte mindestens ein Alpaka auswählen.';
      }
      if (toZahl(entwurf.betrag) > 0 && !entwurf.kategorie.trim()) {
        return 'Bitte eine Kategorie angeben.';
      }
    }
    return null;
  };

  async function entwurfSpeichern(entwurf: Entwurf, id?: string) {
    const modus: Modus = id ? (id.startsWith('g:') ? 'gutschein' : 'buchung') : neuerModus;
    if (modus === 'gutschein' && !id && !entwurf.person.trim()) {
      formFehler = 'Bitte den Käufer angeben.';
      return;
    }
    const fehler = validiere(entwurf, modus);
    if (fehler) {
      formFehler = fehler;
      return;
    }

    senden = true;
    let error: string | null;
    if (modus === 'gutschein') {
      const wunsch = verknuepfungVonEntwurf(entwurf);
      if (id) {
        error = wunsch ? await onGutscheinVerknuepfung(id, wunsch) : null;
      } else {
        const result = await onGutscheinSpeichern({
          datum: entwurf.datum,
          betrag: toZahl(entwurf.betrag),
          verkauftAn: entwurf.person.trim(),
          kassenVerknuepfung: wunsch,
        });
        error = result.fehler ?? null;
        if (error && result.id) {
          // Gutschein bereits gespeichert: beim Wiederholen nur die Zuordnung versuchen.
          neuOffen = false;
          bearbeiteId = result.id;
          bearbeitungsEntwurf = { ...entwurf };
          onJahrWechsel(Number(entwurf.datum.slice(0, 4)));
        }
      }
    } else {
      error = await onSpeichern(buchungVonEntwurf(entwurf), id);

      // Gespeicherte Einnahme ohne passendes Produkt: nach dem Anlegen fragen
      // (Fehlerfall nicht, die Meldung läuft über formFehler/Status).
      if (!error && entwurf.art === 'einnahme' && !produktBekannt(entwurf.bezeichnung)) {
        produktFrage = { name: entwurf.bezeichnung.trim(), preis: toZahl(entwurf.einzelpreis) };
      }
    }

    senden = false;
    if (error) {
      formFehler = error;
      return;
    }
    abbrechen();
  }

  const onZeileKeydown = (event: KeyboardEvent, entwurf: Entwurf, id?: string) =>
    onEditorRowKeydown(event, {
      senden,
      speichern: () => entwurfSpeichern(entwurf, id),
      abbrechen,
    });

  async function produktAnlegen() {
    if (!produktFrage) return;
    const frage = produktFrage;
    produktFrage = null;
    await onProduktAnlegen(frage);
  }

  async function loeschen(id: string) {
    if (loeschBestaetigung !== id) {
      loeschBestaetigung = id;
      return;
    }
    loeschBestaetigung = null;
    const error = await onLoeschen(
      id,
      !!alleEintraege.find((eintrag) => eintrag.id === id)?.gegenbuchungId,
    );
    if (error) formFehler = error;
  }

  const quelleLabel = (quelle: AbrechnungEintrag['quelle']): string =>
    quelle === 'gutschein' ? 'Gutschein' : 'Buchung';

  /** Alpaka-Namen zu den Tier-Ids einer Zeile, für die Darstellung im Kassenbuch. */
  const alpakaNamen = (alpakaIds: string[]): string[] =>
    alpakaIds
      .map((id) => (alpakas ?? []).find((alpaka) => alpaka.id === id)?.name ?? null)
      .filter((name): name is string => name !== null);

  /** Einmalige Bezeichnungen der bestehenden Einträge, nach Buchungsart, für die Vorschläge des Bezeichnungs-Dropdowns. */
  const bezeichnungsVorschlaege = (art: AbrechnungEintrag['art']): string[] =>
    [
      ...new Set(
        eintraege.filter((eintrag) => eintrag.art === art).map((eintrag) => eintrag.bezeichnung),
      ),
    ].sort((x, y) => x.localeCompare(y, 'de'));

  /**
   * Bezeichnungs-Vorschläge für Einnahmen: Produkte im Sortiment immer zuerst
   * (alphabetisch, mit dezentem „Produkt“-Hinweis), danach die übrigen
   * einmaligen Bezeichnungen der Einnahme-Einträge.
   */
  const einnahmeVorschlaege = $derived.by(() => {
    const produkteImSortiment = (produkte ?? [])
      .filter((produkt) => produkt.sortimentAus === null && !istSystemprodukt(produkt.name))
      .map((produkt) => produkt.name)
      .sort((x, y) => x.localeCompare(y, 'de'));
    const produktNamen = new Set(produkteImSortiment.map((name) => name.trim().toLowerCase()));
    return [
      { text: 'Bareinlage', hinweis: 'System' },
      ...produkteImSortiment.map((name) => ({ text: name, hinweis: 'Produkt' })),
      ...bezeichnungsVorschlaege('einnahme')
        .filter((name) => !istSystemprodukt(name) && !produktNamen.has(name.trim().toLowerCase()))
        .map((name) => ({ text: name })),
    ];
  });

  /** Systemprodukt plus bisherige Ausgaben, ohne doppelte Systemnamen. */
  const ausgabeVorschlaege = $derived([
    { text: 'Barentnahme', hinweis: 'System' },
    ...bezeichnungsVorschlaege('ausgabe')
      .filter((name) => !istSystemprodukt(name))
      .map((text) => ({ text })),
  ]);

  /**
   * Findet ein Produkt zur getippten Bezeichnung (case-insensitive, getrimmt);
   * Preisvorschläge gibt es nur für Produkte im Sortiment, die „als Produkt
   * anlegen?“-Frage dagegen prüft gegen alle Produkte.
   */
  const findeProdukt = (wert: string, nurImSortiment: boolean): Produkt | undefined =>
    (produkte ?? []).find(
      (produkt) =>
        (!nurImSortiment || produkt.sortimentAus === null) &&
        produkt.name.trim().toLowerCase() === wert.trim().toLowerCase(),
    );

  /** Ob die Bezeichnung bereits ein Produkt ist (case-insensitive, getrimmt). */
  const produktBekannt = (name: string): boolean =>
    istSystemprodukt(name) || findeProdukt(name, false) !== undefined;

  // Nur eine neue Produktauswahl setzt den Preis. Preis- und Mengenänderungen
  // sowie das Öffnen bestehender Buchungen behalten den eingegebenen Preis.
  $effect(() => {
    if (neuOffen && neuerModus === 'buchung') produktVorschlagen(neuerEntwurf, produkte ?? []);
    if (bearbeiteId !== null) produktVorschlagen(bearbeitungsEntwurf, produkte ?? []);
    produktVorschlagen(erfassung, produkte ?? []);
  });

  /** Feste Ausgaben-Kategorien plus bereits verwendete eigene. */
  const kategorieVorschlaege = $derived.by(() => {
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
  });

  /** Bestehende Kunden aus Einnahmen-Zeilen (inkl. Gutschein-Käufern). */
  const kundenVorschlaege = $derived.by(() => {
    const kunden = new Set(
      eintraege
        .filter((eintrag) => eintrag.art === 'einnahme' && eintrag.person)
        .map((eintrag) => eintrag.person as string),
    );
    return [...kunden].sort((x, y) => x.localeCompare(y, 'de'));
  });
</script>

{#snippet zellenZelle(eintrag: AbrechnungEintrag, feld: ZellenFeld, label: string, lesbar: Snippet)}
  {#if zelle && zelle.id === eintrag.id && zelle.feld === feld}
    <input
      type="text"
      inputmode={feld === 'datum' ? 'numeric' : 'decimal'}
      class="zellen-eingabe"
      class:eingabe-stueck={feld === 'anzahl'}
      class:eingabe-zahl={feld !== 'datum' && feld !== 'anzahl'}
      bind:value={zelle.wert}
      use:fokussieren
      onfocus={(event) => event.currentTarget.select()}
      onkeydown={zelleKeydown}
      onblur={() => void zelleSpeichern()}
      aria-label={label}
    />
  {:else}
    <button type="button" class="zellen-knopf" onclick={() => zelleOeffnen(eintrag, feld)}>
      {@render lesbar()}
    </button>
  {/if}
{/snippet}

{#snippet zellenVorschlag(
  eintrag: AbrechnungEintrag,
  feld: ZellenFeld,
  klein: boolean,
  vorschlaege: (string | { text: string; hinweis?: string })[],
  label: string,
  lesbar: Snippet,
)}
  {#if zelle && zelle.id === eintrag.id && zelle.feld === feld}
    <VorschlagsEingabe
      autofokus
      {klein}
      bind:wert={zelle.wert}
      {vorschlaege}
      ariaLabel={label}
      onKeydown={zelleKeydown}
      onBlur={() => void zelleSpeichern()}
    />
  {:else}
    <button type="button" class="zellen-knopf" onclick={() => zelleOeffnen(eintrag, feld)}>
      {@render lesbar()}
    </button>
  {/if}
{/snippet}

{#snippet feldBuchung(entwurf: Entwurf, modus: Modus, id?: string)}
  <div class="feld feld-buchung">
    {#if modus === 'gutschein'}
      <span class="fix-bezeichnung">Gutschein</span>
      {#if id}
        <span>{entwurf.person || 'Ohne Käufer'}</span>
      {:else}
        <VorschlagsEingabe
          klein
          bind:wert={entwurf.person}
          vorschlaege={kundenVorschlaege}
          placeholder="Verkauft an"
          ariaLabel="Verkauft an"
          onKeydown={(event) => onZeileKeydown(event, entwurf, id)}
        />
      {/if}
    {:else}
      <VorschlagsEingabe
        bind:wert={() => entwurf.bezeichnung, (wert) => bezeichnungWaehlen(entwurf, wert)}
        vorschlaege={istEinnahme(entwurf.art) ? einnahmeVorschlaege : ausgabeVorschlaege}
        placeholder="Bezeichnung"
        ariaLabel="Bezeichnung"
        onKeydown={(event) => onZeileKeydown(event, entwurf, id)}
      />
      {#if entwurf.art === 'einnahme'}
        <VorschlagsEingabe
          klein
          bind:wert={entwurf.person}
          vorschlaege={kundenVorschlaege}
          placeholder="Käufer (optional)"
          ariaLabel="Käufer"
          onKeydown={(event) => onZeileKeydown(event, entwurf, id)}
        />
      {:else}
        <input
          type="text"
          class="eingabe-klein"
          bind:value={entwurf.notiz}
          placeholder="Notiz (optional)"
          aria-label="Notiz"
          onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
        />
      {/if}
    {/if}
  </div>
{/snippet}

{#snippet personAuswahl(entwurf: Entwurf)}
  <select
    class="person-auswahl"
    bind:value={entwurf.person}
    aria-label="Person"
    required
    disabled={!!entwurf.gegenbuchungId && !entwurf.verknuepfungLoesen}
  >
    <option value="" disabled>Person auswählen</option>
    {#each KASSEN_PERSONEN as person (person)}
      <option value={person}>{person}</option>
    {/each}
  </select>
{/snippet}

{#snippet verknuepfungAuswahl(entwurf: Entwurf, modus: Modus = 'buchung')}
  {#if !istKassenBuchung(entwurf.art) || entwurf.gegenbuchungId}
    <details class="verknuepfung-details" open={!!entwurf.gegenbuchungId || !!entwurf.privatPerson}>
      <summary>
        {entwurf.gegenbuchungId
          ? 'Verknüpfte Buchung'
          : entwurf.art === 'ausgabe'
            ? 'Privat bezahlt / Bareinlage zuordnen (optional)'
            : 'Barentnahme zuordnen (optional)'}
      </summary>
      <KassenVerknuepfungAuswahl
        art={entwurf.art}
        betrag={entwurf.art === 'einnahme' && modus !== 'gutschein'
          ? Math.round(toZahl(entwurf.anzahl) * toZahl(entwurf.einzelpreis) * 100) / 100
          : toZahl(entwurf.betrag)}
        eintraege={alleEintraege}
        gegenbuchungId={entwurf.gegenbuchungId}
        festerBetrag={modus === 'gutschein'}
        bind:person={entwurf.privatPerson}
        bind:auswahl={entwurf.gegenbuchungAuswahl}
        bind:loesen={entwurf.verknuepfungLoesen}
      />
    </details>
  {/if}
{/snippet}

{#snippet feldGruppe(entwurf: Entwurf, modus: Modus, id?: string)}
  <div class="feld feld-gruppe">
    {#if modus === 'gutschein'}{:else if entwurf.art === 'einnahme'}
      <label class="checkbox klein">
        <input type="checkbox" bind:checked={entwurf.bezahlt} />
        <span>bezahlt</span>
      </label>
    {:else if entwurf.art === 'ausgabe'}
      <VorschlagsEingabe
        bind:wert={entwurf.kategorie}
        vorschlaege={kategorieVorschlaege}
        placeholder="Kategorie"
        ariaLabel="Kategorie"
        onKeydown={(event) => onZeileKeydown(event, entwurf, id)}
      />
    {:else if istKassenBuchung(entwurf.art)}
      {@render personAuswahl(entwurf)}
    {/if}
  </div>
{/snippet}

{#snippet editorZellen(entwurf: Entwurf, modus: Modus, id?: string)}
  <!-- Platzhalter für die Art-Spalte: hält die Editor-Felder unter den Spalten.
       In den gestapelten Layouts (Tablet/Phone) ist er ausgeblendet. -->
  <div class="feld feld-art" aria-hidden="true"></div>
  <div class="feld feld-datum">
    <input
      type="date"
      bind:value={entwurf.datum}
      aria-label="Datum"
      disabled={modus === 'gutschein' && !!id}
      onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
    />
  </div>
  {@render feldGruppe(entwurf, modus, id)}
  {@render feldBuchung(entwurf, modus, id)}
  <div class="feld feld-alpakas">
    {#if modus === 'buchung' && entwurf.art === 'ausgabe'}
      <AlpakaAuswahl
        bind:wert={entwurf.alpakaIds}
        alpakas={alpakas ?? []}
        placeholder="Alpaka (optional)"
        ariaLabel="Alpakas, Mehrfachauswahl für Ereignisse"
        onKeydown={(event) => onZeileKeydown(event, entwurf, id)}
      />
    {/if}
  </div>
  <div class="feld feld-betrag zahl">
    {#if entwurf.art === 'einnahme' && modus === 'buchung'}
      <div class="betrag-editor">
        <div class="stepper">
          <button
            type="button"
            class="stepper-knopf"
            aria-label="Anzahl verringern (Minimum 1)"
            onclick={() => (entwurf.anzahl = String(Math.max(1, toZahl(entwurf.anzahl) - 1)))}
          >
            −
          </button>
          <input
            type="text"
            inputmode="decimal"
            class="eingabe-stueck"
            bind:value={entwurf.anzahl}
            aria-label="Anzahl"
            onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
          />
          <button
            type="button"
            class="stepper-knopf"
            aria-label="Anzahl erhöhen"
            onclick={() => (entwurf.anzahl = String(toZahl(entwurf.anzahl) + 1))}
          >
            +
          </button>
        </div>
        <span aria-hidden="true">×</span>
        <input
          type="text"
          inputmode="decimal"
          class="eingabe-zahl"
          bind:value={entwurf.einzelpreis}
          aria-label="Einzelpreis in Euro"
          onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
        />
      </div>
      <span class="betrag-vorschau">{vorschauBetrag(entwurf)}</span>
    {:else}
      <input
        type="text"
        inputmode="decimal"
        bind:value={entwurf.betrag}
        placeholder="0,00"
        aria-label="Betrag in Euro"
        disabled={(modus === 'gutschein' && !!id) ||
          (istKassenBuchung(entwurf.art) &&
            !!entwurf.gegenbuchungId &&
            !entwurf.verknuepfungLoesen)}
        onkeydown={(event) => onZeileKeydown(event, entwurf, id)}
      />
    {/if}
  </div>
  <div class="feld feld-aktionen">
    <button
      type="button"
      class="icon-button"
      aria-label={id ? 'Änderungen speichern' : 'Buchung speichern'}
      disabled={senden}
      onclick={() => entwurfSpeichern(entwurf, id)}
    >
      <Check />
    </button>
    <button type="button" class="icon-button" aria-label="Abbrechen" onclick={abbrechen}>
      <X />
    </button>
  </div>
{/snippet}

{#snippet editorZeile(entwurf: Entwurf, modus: Modus, id?: string)}
  <tr class="edit-zeile">
    <td colspan="7" class="editor-zelle">
      <div class="editor-felder">
        {@render editorZellen(entwurf, modus, id)}
      </div>
      {@render verknuepfungAuswahl(entwurf, modus)}
    </td>
  </tr>
{/snippet}

<p class="sortier-hinweis">
  Nach Datum und Käufer sortiert. Verknüpfte Buchungen stehen zusammen; maßgeblich ist die Einnahme
  oder Ausgabe.
  {#if hatKontext}Buchungen aus anderen Jahren sind markiert und zählen nicht zur Jahressumme.{/if}
</p>
<div class="table-wrapper">
  <table class="data-table karten-tabelle buchungen">
    <thead>
      <tr>
        <th class="art-th"><span class="visually-hidden">Einnahme oder Ausgabe</span></th>
        <th>Datum</th>
        <th>Kategorie / Person</th>
        <th>Buchung</th>
        <th>Alpakas</th>
        <th class="zahl">Betrag</th>
        <th class="aktionen-th">
          <span class="visually-hidden">Aktionen</span>
        </th>
      </tr>
    </thead>
    <tbody>
      <tr class="neu-zeile">
        <td colspan="7">
          <div class="neu-leiste">
            <span class="hinweis">
              Neue Buchung: unten in die Leerzeile tippen · +/− oder Taste + und − wählt
              Einnahme/Ausgabe · Bareinlage/Barentnahme unter Bezeichnung auswählen
            </span>
            <button type="button" class="chip-knopf" onclick={startNeuGutschein}>
              <Plus /> Gutschein
            </button>
          </div>
        </td>
      </tr>

      {#if neuOffen}
        {@render editorZeile(neuerEntwurf, neuerModus)}
        {#if formFehler}
          <tr class="fehler-zeile">
            <td colspan="7">{formFehler}</td>
          </tr>
        {/if}
      {/if}

      {#if produktFrage}
        <tr class="produkt-frage">
          <td colspan="7">
            <span class="frage-text">„{produktFrage.name}“ als Produkt anlegen?</span>
            <button type="button" class="chip-knopf" onclick={produktAnlegen}>Anlegen</button>
            <button type="button" class="chip-knopf" onclick={() => (produktFrage = null)}>
              Nein
            </button>
          </td>
        </tr>
      {/if}

      {#each zeilen as zeile (zeile.eintrag.id)}
        {@const eintrag = zeile.eintrag}
        {#if bearbeiteId === eintrag.id}
          {@render editorZeile(bearbeitungsEntwurf, eintrag.quelle, eintrag.id)}
          {#if formFehler}
            <tr class="fehler-zeile">
              <td colspan="7">{formFehler}</td>
            </tr>
          {/if}
        {:else}
          <tr
            class="buchungs-zeile"
            class:details-offen={detailsId === eintrag.id}
            class:mit-stueckpreis={eintrag.art === 'einnahme' && eintrag.quelle === 'buchung'}
            class:offen-zeile={eintrag.art === 'einnahme' && !eintrag.bezahlt}
            class:verknuepft={zeile.verbunden}
            class:gegenbuchung={zeile.gegenbuchung}
            class:jahresfremd={zeile.nurKontext}
          >
            <td class="mobil-uebersicht" colspan="7">
              <KassenbuchVorschau
                {eintrag}
                verbunden={zeile.verbunden}
                nurKontext={zeile.nurKontext}
                {jahr}
                offen={detailsId === eintrag.id}
                onToggle={() => {
                  detailsId = detailsId === eintrag.id ? null : eintrag.id;
                  loeschBestaetigung = null;
                }}
              />
            </td>
            {#if eintrag.quelle === 'gutschein'}
              <td class="art-zelle leer"></td>
              <td class="datum-zelle">
                {formatDate(eintrag.datum)}
                {#if zeile.nurKontext}
                  <span class="kontext-hinweis">
                    Aus {eintrag.datum.slice(0, 4)} · nicht in Jahressumme {jahr}
                  </span>
                {/if}
              </td>
              <td class="gruppe-zelle">
                {eintrag.person ?? '—'}
                <span class="badge badge-himmelblau">{quelleLabel(eintrag.quelle)}</span>
              </td>
              <td class="buchung-zelle" class:hat-details={!!eintrag.gegenbuchungId}>
                <span class="gutschein-titel">
                  {eintrag.bezeichnung}
                </span>
                {#if eintrag.gegenbuchungId}
                  <button
                    class="verknuepfungs-link"
                    type="button"
                    onclick={() => startBearbeiten(eintrag)}
                  >
                    Barentnahme durch {eintrag.privatPerson}
                  </button>
                {/if}
              </td>
              <td class="alpaka-zelle leer"></td>
              <td class="zahl betrag-zelle ein">
                <span class="gesamt-betrag">+{formatCurrency(eintrag.betrag)}</span>
              </td>
              <td class="aktionen">
                <button
                  type="button"
                  class="icon-button"
                  aria-label="Barentnahme zum Gutschein zuordnen"
                  onclick={() => startBearbeiten(eintrag)}
                >
                  <Pencil />
                </button>
              </td>
            {:else}
              <td class="art-zelle leer"></td>
              <td class="datum-zelle">
                {#snippet datumLesbar()}{formatDate(eintrag.datum)}{/snippet}
                {@render zellenZelle(eintrag, 'datum', 'Datum (z. B. 412 für 4.12.)', datumLesbar)}
                {#if zeile.nurKontext}
                  <span class="kontext-hinweis">
                    Aus {eintrag.datum.slice(0, 4)} · nicht in Jahressumme {jahr}
                  </span>
                {/if}
              </td>
              <td class="gruppe-zelle">
                {#if istKassenBuchung(eintrag.art)}
                  {#if zelle?.id === eintrag.id && zelle.feld === 'person'}
                    <select
                      class="person-auswahl"
                      bind:value={zelle.wert}
                      aria-label="Person"
                      use:fokussieren
                      onkeydown={zelleKeydown}
                      onchange={(event) => {
                        if (zelle) zelle.wert = event.currentTarget.value;
                        void zelleSpeichern();
                      }}
                      onblur={() => void zelleSpeichern()}
                    >
                      {#each KASSEN_PERSONEN as person (person)}
                        <option value={person}>{person}</option>
                      {/each}
                    </select>
                  {:else}
                    <button
                      class="zellen-knopf"
                      type="button"
                      onclick={() => zelleOeffnen(eintrag, 'person')}
                    >
                      {kassenPerson(eintrag.art, eintrag.person)}
                    </button>
                  {/if}
                  <span class="badge badge-himmelblau">{kassenLabel(eintrag.art)}</span>
                {:else if eintrag.art === 'einnahme'}
                  {#snippet kaufLesbar()}{eintrag.person ?? 'Käufer …'}{/snippet}
                  {@render zellenVorschlag(
                    eintrag,
                    'person',
                    true,
                    kundenVorschlaege,
                    'Käufer',
                    kaufLesbar,
                  )}
                {:else}
                  {#snippet kategorieLesbar()}{eintrag.kategorie ?? 'Kategorie …'}{/snippet}
                  {@render zellenVorschlag(
                    eintrag,
                    'kategorie',
                    true,
                    kategorieVorschlaege,
                    'Kategorie',
                    kategorieLesbar,
                  )}
                {/if}
              </td>
              <td
                class="buchung-zelle"
                class:hat-details={!!eintrag.notiz || !!eintrag.gegenbuchungId}
              >
                {#if zeile.gegenbuchung}<span class="paar-hinweis">
                    Zugehörige Kassenbewegung
                  </span>{/if}
                {#snippet bezeichnungLesbar()}{eintrag.bezeichnung}{/snippet}
                {@render zellenVorschlag(
                  eintrag,
                  'bezeichnung',
                  false,
                  istEinnahme(eintrag.art) ? einnahmeVorschlaege : ausgabeVorschlaege,
                  'Bezeichnung',
                  bezeichnungLesbar,
                )}
                {#if eintrag.notiz}
                  <span class="neben">· {eintrag.notiz}</span>
                {/if}
                {#if eintrag.gegenbuchungId}
                  {@const partner = alleEintraege.find(
                    (buchung) => buchung.id === eintrag.gegenbuchungId,
                  )}
                  {#if partner}
                    <button
                      class="verknuepfungs-link"
                      type="button"
                      onclick={() => startBearbeiten(partner)}
                    >
                      {eintrag.art === 'ausgabe'
                        ? `Privat bezahlt von ${eintrag.privatPerson}`
                        : eintrag.art === 'einnahme'
                          ? `Barentnahme durch ${eintrag.privatPerson}`
                          : `Zu ${partner.art === 'ausgabe' ? 'Ausgabe' : 'Einnahme'}: ${partner.bezeichnung}`}
                      · {formatDate(partner.datum)}
                    </button>
                  {/if}
                {/if}
                {#if eintrag.art === 'einnahme' && !eintrag.bezahlt}
                  <span class="badge badge-backstein">offen</span>
                {/if}
              </td>
              <td class="alpaka-zelle" class:leer={eintrag.alpakaIds.length === 0}>
                {#if eintrag.alpakaIds.length > 0}
                  {alpakaNamen(eintrag.alpakaIds).join(', ') || 'Ereignis'}
                {/if}
              </td>
              <td
                class="zahl betrag-zelle"
                class:ein={istEinnahme(eintrag.art)}
                class:aus={!istEinnahme(eintrag.art)}
              >
                {#if eintrag.art === 'einnahme'}
                  <span class="gesamt-betrag">+{formatCurrency(eintrag.betrag)}</span>
                  <div class="ein-editor neben">
                    {#snippet stueckLesbar()}{eintrag.anzahl}×{/snippet}
                    {@render zellenZelle(eintrag, 'anzahl', 'Anzahl', stueckLesbar)}
                    {#snippet preisLesbar()}{formatCurrency(eintrag.einzelpreis)}{/snippet}
                    {@render zellenZelle(
                      eintrag,
                      'einzelpreis',
                      'Einzelpreis in Euro',
                      preisLesbar,
                    )}
                  </div>
                {:else}
                  {#snippet betragLesbar()}
                    {istEinnahme(eintrag.art) ? '+' : '−'}{formatCurrency(eintrag.betrag)}
                  {/snippet}
                  {@render zellenZelle(eintrag, 'betrag', 'Betrag in Euro', betragLesbar)}
                {/if}
              </td>
              <td class="aktionen">
                <button
                  type="button"
                  class="icon-button"
                  aria-label="Buchung bearbeiten"
                  onclick={() => startBearbeiten(eintrag)}
                >
                  <Pencil />
                </button>
                <button
                  type="button"
                  class="icon-button"
                  class:loesch-bestaetigen={loeschBestaetigung === eintrag.id}
                  disabled={eintrag.gegenbuchungId?.startsWith('g:')}
                  title={eintrag.gegenbuchungId?.startsWith('g:')
                    ? 'Zum Löschen zuerst die Gutschein-Verknüpfung lösen'
                    : undefined}
                  aria-label={loeschBestaetigung === eintrag.id
                    ? eintrag.gegenbuchungId
                      ? 'Beide Buchungen löschen bestätigen'
                      : 'Löschen bestätigen'
                    : eintrag.gegenbuchungId
                      ? 'Verknüpfte Buchungen löschen'
                      : 'Buchung löschen'}
                  onclick={() => loeschen(eintrag.id)}
                >
                  <Trash2 />
                </button>
                {#if loeschBestaetigung === eintrag.id && eintrag.gegenbuchungId}
                  <span class="loesch-hinweis">Beide verknüpften Buchungen löschen?</span>
                {/if}
              </td>
            {/if}
          </tr>
        {/if}
      {:else}
        <tr>
          <td colspan="7">Keine Buchungen in {jahr}. Tippe unten in die Leerzeile los.</td>
        </tr>
      {/each}

      <!-- Permanente Erfassungszeile: Enter legt an, die Zeile bleibt offen. -->
      <tr
        class="erfassungs-zeile"
        onkeydown={(event) => {
          artWahlKeydown(event);
          if (event.key === 'Enter' && !senden) {
            event.preventDefault();
            erfassungDatumUebernehmen();
            void erfassungSpeichern();
          } else if (event.key === 'Escape') {
            erfassungLeeren();
          }
        }}
      >
        <td class="art-zelle">
          <!-- + und − wählen die Richtung, auch für die Systemprodukte. -->
          <div class="art-wahl" role="group" aria-label="Buchungsart">
            <button
              type="button"
              class="art-knopf ein"
              class:aktiv={istEinnahme(erfassung.art)}
              aria-pressed={istEinnahme(erfassung.art)}
              aria-label="Einnahme"
              title="Einnahme (Taste +)"
              onclick={() => erfassungArtWaehlen('einnahme')}
            >
              +
            </button>
            <button
              type="button"
              class="art-knopf aus"
              class:aktiv={!istEinnahme(erfassung.art)}
              aria-pressed={!istEinnahme(erfassung.art)}
              aria-label="Ausgabe"
              title="Ausgabe (Taste −)"
              onclick={() => erfassungArtWaehlen('ausgabe')}
            >
              −
            </button>
          </div>
        </td>
        <td class="datum-zelle">
          <input
            type="text"
            inputmode="numeric"
            class="datum-schnell"
            bind:value={erfassungDatumEingabe}
            onfocus={(event) => event.currentTarget.select()}
            aria-label="Datum (z. B. 412 für 4.12.)"
            onblur={erfassungDatumUebernehmen}
          />
          {#if erfassungDatumVorschau}
            <span class="datum-vorschau">{erfassungDatumVorschau}</span>
          {/if}
        </td>
        <td class="gruppe-zelle">
          {#if erfassung.art === 'ausgabe'}
            <VorschlagsEingabe
              bind:wert={erfassung.kategorie}
              vorschlaege={kategorieVorschlaege}
              placeholder="Kategorie"
              ariaLabel="Kategorie"
            />
          {:else if istKassenBuchung(erfassung.art)}
            {@render personAuswahl(erfassung)}
            <input
              type="text"
              bind:value={erfassung.notiz}
              placeholder="Notiz (optional)"
              aria-label="Notiz"
            />
          {:else}
            <VorschlagsEingabe
              klein
              bind:wert={erfassung.person}
              vorschlaege={kundenVorschlaege}
              placeholder="Käufer (optional)"
              ariaLabel="Käufer"
            />
          {/if}
        </td>
        <td class="buchung-zelle">
          <VorschlagsEingabe
            bind:this={erfassungsBezeichnung}
            bind:wert={() => erfassung.bezeichnung, (wert) => bezeichnungWaehlen(erfassung, wert)}
            vorschlaege={istEinnahme(erfassung.art) ? einnahmeVorschlaege : ausgabeVorschlaege}
            placeholder="Neue Buchung …"
            ariaLabel="Bezeichnung"
          />
        </td>
        <td class="alpaka-zelle" class:leer={erfassung.art !== 'ausgabe'}>
          {#if erfassung.art === 'ausgabe'}
            <AlpakaAuswahl
              bind:wert={erfassung.alpakaIds}
              alpakas={alpakas ?? []}
              placeholder="Alpaka (optional)"
              ariaLabel="Alpakas, Mehrfachauswahl für Ereignisse"
            />
          {/if}
        </td>
        <td
          class="zahl betrag-zelle"
          class:ein={istEinnahme(erfassung.art)}
          class:aus={!istEinnahme(erfassung.art)}
        >
          {#if erfassung.art === 'einnahme'}
            <div class="betrag-editor">
              <input
                type="text"
                inputmode="decimal"
                class="eingabe-stueck"
                bind:value={erfassung.anzahl}
                aria-label="Anzahl"
              />
              <span aria-hidden="true">×</span>
              <input
                type="text"
                inputmode="decimal"
                class="eingabe-zahl"
                bind:value={erfassung.einzelpreis}
                aria-label="Einzelpreis in Euro"
                placeholder="0,00"
              />
            </div>
            <span class="betrag-vorschau">{vorschauBetrag(erfassung)}</span>
          {:else}
            <input
              type="text"
              inputmode="decimal"
              class="eingabe-zahl"
              bind:value={erfassung.betrag}
              aria-label="Betrag in Euro"
              placeholder="0,00"
            />
          {/if}
        </td>
        <td class="aktionen">
          <button
            type="button"
            class="icon-button"
            aria-label="Buchung anlegen"
            disabled={senden}
            onclick={() => {
              erfassungDatumUebernehmen();
              void erfassungSpeichern();
            }}
          >
            <Check />
          </button>
          <button
            type="button"
            class="icon-button"
            aria-label="Leerzeile leeren"
            onclick={erfassungLeeren}
          >
            <X />
          </button>
        </td>
      </tr>
      {#if !istKassenBuchung(erfassung.art)}
        <tr class="verknuepfung-zeile">
          <td colspan="7">{@render verknuepfungAuswahl(erfassung)}</td>
        </tr>
      {/if}
      {#if formFehler && bearbeiteId === null && !neuOffen}
        <tr class="fehler-zeile">
          <td colspan="7">{formFehler}</td>
        </tr>
      {/if}
    </tbody>
    <tfoot>
      <tr>
        <td class="summen-label" colspan="5">Eingänge {jahr} (Einnahmen + Bareinlagen)</td>
        <td class="zahl ein">+{formatCurrency(einnahmen)}</td>
        <td class="leer"></td>
      </tr>
      <tr>
        <td class="summen-label" colspan="5">Ausgänge {jahr} (Ausgaben + Barentnahmen)</td>
        <td class="zahl aus">−{formatCurrency(ausgaben)}</td>
        <td class="leer"></td>
      </tr>
      <tr>
        <td class="summen-label" colspan="5">Saldo (Eingänge − Ausgänge)</td>
        <td class="zahl saldo">{formatCurrency(saldo)}</td>
        <td class="leer"></td>
      </tr>
    </tfoot>
  </table>
</div>

<style>
  .sortier-hinweis {
    margin: 0 0 0.75rem;
    font-size: 0.85rem;
    color: rgba(0, 32, 73, 0.7);
  }
  .buchungen tr.verknuepft {
    background: rgba(141, 165, 211, 0.08);
  }
  .buchungen tr.verknuepft > td.art-zelle {
    border-left: 3px solid var(--taubenblau);
  }
  .buchungen tr.gegenbuchung > td {
    border-top: 0;
  }
  .kontext-hinweis,
  .paar-hinweis {
    display: block;
    font-size: 0.8rem;
    font-weight: 400;
    color: rgba(0, 32, 73, 0.7);
  }
  .buchungen tr.jahresfremd {
    background: rgba(0, 32, 73, 0.04);
  }
  .mobil-uebersicht {
    display: none;
  }
  .verknuepfung-details {
    margin: 0.6rem 0;
    font-size: 0.9rem;
  }
  .verknuepfung-details summary {
    cursor: pointer;
  }
  .verknuepfungs-link {
    display: block;
    padding: 0.2rem 0;
    border: 0;
    background: transparent;
    color: var(--taubenblau);
    font: inherit;
    font-size: 0.8rem;
    text-decoration: underline;
    text-align: left;
    cursor: pointer;
  }
  .loesch-hinweis {
    display: block;
    color: var(--backstein);
    font-size: 0.8rem;
  }
  .neu-leiste {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    flex-wrap: wrap;
  }

  .hinweis {
    color: rgba(0, 32, 73, 0.6);
    font-size: 0.9rem;
  }

  .badge {
    margin-left: 0.4rem;
  }

  .zahl {
    text-align: right;
    white-space: nowrap;
    font-variant-numeric: tabular-nums;
  }

  .gesamt-betrag {
    display: block;
    padding: 0.15rem 0;
  }

  /* Fixes Layout, damit die Editor-Eingaben nicht über die Spalten hinauslaufen. */
  .buchungen {
    table-layout: fixed;
  }

  .buchungen th:nth-child(1) {
    width: 8%;
  }
  .buchungen th:nth-child(2) {
    width: 12%;
  }
  .buchungen th:nth-child(3) {
    width: 18%;
  }
  .buchungen th:nth-child(4) {
    width: 20%;
  }
  .buchungen th:nth-child(5) {
    width: 16%;
  }
  .buchungen th:nth-child(6) {
    width: 18%;
  }
  .buchungen th:nth-child(7) {
    width: 8%;
  }

  .person-auswahl {
    width: 100%;
    min-width: 0;
    padding: 0.35rem 0.45rem;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.4rem;
    font: inherit;
    font-size: 0.95rem;
    color: var(--taubenblau);
    background: #fff;
  }

  .buchungen td {
    overflow-wrap: break-word;
  }

  .datum-zelle {
    white-space: nowrap;
  }

  /* Zellen-Klick-Editierung: Buttons sehen wie Zelltext aus (Cursor text). */
  .zellen-knopf {
    background: none;
    border: none;
    padding: 0.15rem 0.2rem;
    font-family: inherit;
    font-size: inherit;
    color: inherit;
    text-align: inherit;
    cursor: text;
    border-radius: 0.3rem;
    max-width: 100%;
    overflow-wrap: break-word;
  }

  .zellen-knopf:hover {
    background: rgba(0, 32, 73, 0.06);
  }

  .zahl .zellen-knopf {
    text-align: right;
  }

  .betrag-zelle .zellen-knopf {
    padding-right: 0;
  }

  .neben {
    font-size: 0.85rem;
    color: rgba(0, 32, 73, 0.6);
    font-weight: 400;
  }

  .ein-editor {
    display: inline-flex;
    align-items: center;
    justify-content: flex-end;
    gap: 0.35rem;
  }

  /* Zellen-Klick-Editierung: Eingabefeld in der Zelle. */
  .zellen-eingabe {
    width: 100%;
    min-width: 0;
    max-width: 100%;
    padding: 0.3rem 0.4rem;
    border: 1px solid var(--taubenblau);
    border-radius: 0.35rem;
    background: #fff;
    font-family: inherit;
    font-size: 0.9rem;
    color: var(--taubenblau);
  }

  .zellen-eingabe:focus {
    outline: 2px solid var(--taubenblau);
    outline-offset: 1px;
  }

  td.zahl .zellen-eingabe {
    text-align: right;
  }

  .eingabe-stueck {
    width: 2.2rem !important;
    text-align: center;
  }

  /* Permanente Erfassungszeile: Felder in den Zellen, Datum als Schnell-Eingabe. */
  .erfassungs-zeile td {
    background: rgba(141, 165, 211, 0.12);
    padding: 0.35rem 0.4rem;
    vertical-align: top;
  }

  .erfassungs-zeile input:not([type='checkbox']) {
    width: 100%;
    min-width: 0;
    max-width: 100%;
    padding: 0.35rem 0.45rem;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.4rem;
    font-family: inherit;
    font-size: 0.95rem;
    background: #fff;
    color: var(--taubenblau);
  }

  .erfassungs-zeile input:focus {
    outline: 2px solid var(--taubenblau);
    outline-offset: 1px;
  }

  .erfassungs-zeile .zahl input {
    text-align: right;
  }

  .erfassungs-zeile .eingabe-stueck {
    width: 2.2rem !important;
    text-align: center;
  }

  /* Art-Umschalter links vom Datum: + = Einnahme, − = Ausgabe. */
  .art-wahl {
    display: inline-flex;
    width: 3.6rem;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.4rem;
    background: #fff;
    overflow: hidden;
  }

  .art-knopf {
    width: 1.7rem;
    padding: 0.25rem 0;
    border: none;
    background: none;
    font-family: inherit;
    font-size: 0.95rem;
    font-weight: 700;
    line-height: 1.2;
    color: rgba(0, 32, 73, 0.4);
    cursor: pointer;
  }

  .art-knopf:hover {
    background: rgba(0, 32, 73, 0.06);
  }

  .art-knopf.ein.aktiv {
    background: var(--weidegruen);
    color: #fff;
  }

  .art-knopf.aus.aktiv {
    background: var(--backstein);
    color: #fff;
  }

  .datum-vorschau {
    display: block;
    margin-top: 0.2rem;
    font-size: 0.8rem;
    color: var(--taubenblau);
    white-space: nowrap;
  }

  .ein {
    color: var(--weidegruen);
    font-weight: 700;
  }

  .aus {
    color: var(--backstein);
    font-weight: 700;
  }

  tr.offen-zeile td {
    background: rgba(215, 133, 75, 0.12);
  }

  .neu-zeile td {
    background: rgba(141, 165, 211, 0.12);
  }

  tfoot td {
    border-top: 2px solid var(--taubenblau);
    font-weight: 700;
  }

  .saldo {
    color: var(--taubenblau);
  }

  .aktionen-th {
    width: 5rem;
  }

  .icon-button :global(svg) {
    width: 1.1rem;
    height: 1.1rem;
  }

  .loesch-bestaetigen {
    color: #b00020;
  }

  /* In-place-Editor: eine volle Editor-Zeile (colspan), deren Felder intern
     wie die Tabellenspalten verteilt sind — so kann die Zeile auf schmalen
     Viewports zweispaltig stapeln, ohne das Tabellen-Layout zu sprengen.
     min-width: 0 hält die intrinsische Mindestbreite von Formularfeldern im
     Zaun (WebKit lässt die Felder sonst über ihre Spalte hinauslaufen). */
  .edit-zeile td.editor-zelle {
    padding: 0.35rem 0.5rem;
    vertical-align: top;
  }

  .editor-felder {
    display: grid;
    /* Gleiche Proportionen wie die Tabellenspalten (8/12/18/20/16/18/8); fr
       statt %, damit die Spalten-Abstände mitgerechnet werden und die Zeile
       keinen horizontalen Scrollbalken erzeugt. Die erste Spalte ist der
       Platzhalter für die Art-Zelle. min-width: 0 hält die intrinsische
       Mindestbreite von Formularfeldern im Zaun (WebKit lässt die Felder
       sonst über ihre Spalte hinauslaufen). */
    grid-template-columns: 0.8fr 1.2fr 1.8fr 2fr 1.6fr 1.8fr 0.8fr;
    gap: 0.35rem 0.6rem;
  }

  .feld-aktionen {
    text-align: right;
  }

  /* Der Date-Input trägt in WebKit die stärkste intrinsische Breite. */
  .edit-zeile input[type='date'] {
    min-width: 0;
  }

  .eingabe-klein {
    margin-top: 0.3rem;
    font-size: 0.85rem !important;
  }

  .checkbox {
    display: inline-flex;
    align-items: center;
    gap: 0.3rem;
    margin-top: 0.3rem;
    font-size: 0.85rem;
    font-weight: 600;
    white-space: nowrap;
  }

  .betrag-editor {
    display: flex;
    align-items: center;
    gap: 0.25rem;
    justify-content: flex-end;
  }

  .eingabe-zahl {
    width: 4.5rem !important;
    text-align: right;
  }

  .stepper {
    display: inline-flex;
    align-items: stretch;
    border: 1px solid rgba(0, 32, 73, 0.2);
    border-radius: 0.4rem;
    background: #fff;
    overflow: hidden;
  }

  .stepper-knopf {
    background: var(--schurwolle);
    border: none;
    width: 1.5rem;
    font-size: 1rem;
    font-weight: 700;
    color: var(--taubenblau);
    cursor: pointer;
    padding: 0;
    line-height: 1;
    font-family: inherit;
  }

  .stepper-knopf:hover {
    background: rgba(0, 32, 73, 0.08);
  }

  .edit-zeile .eingabe-stueck {
    width: 2rem;
    text-align: center;
    border: none !important;
    border-radius: 0 !important;
  }

  .eingabe-stueck:focus {
    outline-offset: -2px;
  }

  .betrag-vorschau {
    display: block;
    margin-top: 0.25rem;
    font-size: 0.85rem;
    font-weight: 700;
    color: var(--weidegruen);
    text-align: right;
    white-space: nowrap;
  }

  .fix-bezeichnung {
    /* Gleiche Höhe wie die Editor-Eingaben, damit Label und Datumsfeld auf
       einer Linie stehen (Label vertikal zentriert zur Input-Höhe). */
    display: flex;
    align-items: center;
    min-height: 2.35rem;
    font-weight: 600;
    color: var(--taubenblau);
  }

  /* Inline-Frage „„Bezeichnung“ als Produkt anlegen?“ nach dem Speichern. */
  .produkt-frage td {
    background: rgba(141, 165, 211, 0.16);
    font-size: 0.9rem;
  }

  .frage-text {
    display: block;
    margin-bottom: 0.35rem;
    font-weight: 600;
    color: var(--taubenblau);
  }

  /* Tablet-Portrait (z. B. iPad): die Editor-Zeile stapelt ihre Felder
     zweispaltig, damit die Betragsfelder nicht in schmale Spalten gequetscht
     werden; Phones nutzen die Karten-Variante unten weiter. */
  @media (min-width: 721px) and (max-width: 1000px) {
    .editor-felder {
      grid-template-columns: 1fr 1fr;
    }

    .feld-art {
      display: none;
    }

    .feld-datum {
      grid-column: 1 / 2;
    }

    .feld-buchung {
      grid-column: 1 / 3;
      grid-row: 2;
    }

    .feld-gruppe {
      grid-column: 2 / 3;
      grid-row: 1;
    }

    .feld-alpakas {
      grid-column: 1 / 3;
      grid-row: 3;
    }

    .feld-betrag {
      grid-column: 1 / 3;
      grid-row: 4;
    }

    .feld-aktionen {
      grid-column: 1 / 3;
      grid-row: 5;
    }
  }

  /* Mobile: kompakte Übersicht; zusätzliche Angaben und Aktionen erst beim Aufklappen. */
  @media (max-width: 720px) {
    .buchungen tr.verknuepft {
      border-left: 3px solid var(--taubenblau);
    }
    .buchungen tr.verknuepft > td.art-zelle {
      border-left: 0;
    }
    .editor-felder {
      grid-template-columns: 1fr;
    }

    .feld-art {
      display: none;
    }

    .neu-zeile td,
    .edit-zeile td,
    .fehler-zeile td {
      padding: 0.35rem 0.5rem;
    }

    .buchungen tbody tr.buchungs-zeile {
      display: grid;
      grid-template-columns: minmax(0, 1fr) 7rem;
      grid-template-areas:
        'uebersicht uebersicht'
        'buchung buchung'
        'alpakas alpakas'
        'betrag aktionen';
      padding: 0;
    }

    .buchungen tr.buchungs-zeile > td {
      display: none;
      min-width: 0;
    }

    .buchungen tr.buchungs-zeile > td.mobil-uebersicht {
      display: block;
      grid-area: uebersicht;
      padding: 0;
    }

    .buchungen tr.details-offen > td.buchung-zelle.hat-details,
    .buchungen tr.details-offen > td.alpaka-zelle:not(.leer),
    .buchungen tr.details-offen.mit-stueckpreis > td.betrag-zelle,
    .buchungen tr.details-offen > td.aktionen {
      display: block;
    }

    .buchungen tr.buchungs-zeile .buchung-zelle > .zellen-knopf,
    .buchungen tr.buchungs-zeile .gutschein-titel,
    .buchungen tr.buchungs-zeile .paar-hinweis,
    .buchungen tr.buchungs-zeile .buchung-zelle > .badge,
    .buchungen tr.buchungs-zeile .gesamt-betrag {
      display: none;
    }

    .buchungen tr.details-offen > td.aktionen {
      display: flex;
      align-items: center;
      justify-content: flex-end;
      flex-wrap: wrap;
      gap: 0.25rem;
      padding-bottom: 0.4rem;
    }

    .buchungen tr.details-offen .icon-button {
      min-width: 2.75rem;
      min-height: 2.75rem;
    }

    .buchungen tr.details-offen .loesch-hinweis {
      flex-basis: 100%;
      white-space: normal;
    }

    .buchungen tr.details-offen > td.betrag-zelle {
      align-self: center;
      text-align: left;
    }

    .buchungen tr.details-offen .ein-editor {
      max-width: 100%;
      flex-wrap: wrap;
      justify-content: flex-start;
    }

    .buchungen tr.buchungs-zeile .buchung-zelle {
      font-weight: 400;
    }

    .buchungen tr.buchungs-zeile:hover > td {
      background: transparent;
    }

    .buchungen tr.offen-zeile {
      background: rgba(215, 133, 75, 0.12);
    }

    /* Erfassungszeile: eigene Karte, denn der Art-Umschalter steht links
       neben dem Datum. Der Ausschluss in der Basisregel oben ist nötig, weil
       diese spezifischer wäre; der eigene Selector überstimmt so sicher auch
       display: block aus global.css. */
    .buchungen tbody tr.erfassungs-zeile {
      display: grid;
      grid-template-columns: 1fr 8.5rem;
      grid-template-areas:
        'art datum'
        'gruppe aktionen'
        'buchung buchung'
        'alpakas alpakas'
        'betrag betrag';
      padding: 0.4rem 0;
    }

    .art-zelle {
      grid-area: art;
    }

    /* Gleicher Zellen-Rhythmus wie die übrigen Karten (0.2/0.5rem) statt des
       Desktop-Paddings, damit die Abstände im Stapel einheitlich sind. */
    .buchungen .erfassungs-zeile td {
      padding: 0.25rem 0.5rem;
    }

    .datum-zelle {
      grid-area: datum;
      color: rgba(0, 32, 73, 0.6);
      font-size: 0.85rem;
    }

    .buchung-zelle {
      grid-area: buchung;
      font-weight: 600;
    }

    .gruppe-zelle {
      grid-area: gruppe;
    }

    td.alpaka-zelle {
      grid-area: alpakas;
    }

    td.betrag-zelle {
      grid-area: betrag;
    }

    td.leer {
      display: none;
    }

    .betrag-editor {
      justify-content: flex-start;
    }

    .eingabe-zahl {
      width: 6rem !important;
    }

    .edit-zeile .eingabe-stueck {
      width: 2.5rem;
    }

    .betrag-vorschau {
      text-align: left;
    }

    tfoot .summen-label {
      padding-left: 0.5rem;
    }
  }
</style>
