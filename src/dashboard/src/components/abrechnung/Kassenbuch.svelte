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
    istSystemprodukt,
    produktVorschlagen,
    type Buchungsart as Art,
  } from '../../utils/kassenbuch';
  import {
    ausgabeBezeichnungen,
    buchungVonEntwurf,
    einnahmeBezeichnungen,
    entwurfVonEintrag,
    gegenbuchungIds,
    istKassenPerson,
    kassenPerson,
    kategorieVorschlaege,
    kundenVorschlaege,
    leererEntwurf,
    regelMeldungen,
    rundeBetrag,
    validiereBuchung,
    verknuepfungVonEntwurf,
    type Entwurf,
    type Modus,
  } from '../../utils/buchungsregeln';
  import { kassenPersonen } from '../../utils/kassenPersonen';
  import { apiRequest, RequestGate } from '../../utils/api';
  import {
    kategorieAnfrage,
    kategorieSetzen,
    vorschlagUebernehmen,
    vorschlagVerwerfen,
    type KategorieAntwort,
  } from '../../utils/kategorieVorschlag';
  import VorschlagsEingabe from './VorschlagsEingabe.svelte';
  import AlpakaAuswahl from './AlpakaAuswahl.svelte';
  import KassenVerknuepfungAuswahl from './KassenVerknuepfungAuswahl.svelte';
  import KassenbuchVorschau from './KassenbuchVorschau.svelte';
  import { amEndeHalten } from '../../utils/scrollAnsEnde';
  import { istSammelVerknuepft, kassenbuchZeilen } from '../../utils/verknuepfungen';
  import SammelAuswahl from './SammelAuswahl.svelte';
  import { onEditorRowKeydown } from '../../utils/tableEditor';
  import { onMount, tick, untrack, type Snippet } from 'svelte';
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
    onSammelVerknuepfung,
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
    onSammelVerknuepfung: (kassenId: string, buchungIds: string[]) => Promise<string | null>;
    onProduktAnlegen: (produkt: { name: string; preis: number }) => Promise<string | null>;
  } = $props();

  // Beim Öffnen stehen die neuesten Buchungen und der Saldo im Blick.
  onMount(amEndeHalten);

  /** Badge-Text der Kassenbewegungen, für Kassenbuch und Monatsraster. */
  const kassenLabel = (art: Art): string => (art === 'bareinlage' ? 'Bareinlage' : 'Barentnahme');

  const entwurfVon = (eintrag: AbrechnungEintrag): Entwurf => ({
    ...entwurfVonEintrag(eintrag),
    // Beim Öffnen des Editors keinen Preis überschreiben: der gemerkte
    // Produktvorschlag entspricht der vorhandenen Bezeichnung.
    preisProduktId: findeProdukt(eintrag.bezeichnung, false)?.id ?? null,
  });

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

  /**
   * Erfassung als Bottom-Sheet: Ein Knopf „+ Buchung“ öffnet ein Formular mit
   * dem Betrag zuerst. Einnahme, Ausgabe, Bareinlage, Barentnahme und Gutschein
   * sind dort eine einzige Auswahl; nach dem Anlegen bleibt das Sheet für
   * Buchungsserien offen (Datum und Richtung bleiben stehen).
   */
  let sheetOffen = $state(false);
  let sheetZuletzt = $state('');
  const gutscheinModus = $derived(neuOffen && neuerModus === 'gutschein');

  const sheetOeffnen = () => {
    zelle = null;
    bearbeiteId = null;
    formFehler = '';
    sheetZuletzt = '';
    sheetOffen = true;
    void tick().then(() => fokusErfassung());
  };

  /** Das fokussierte Feld bleibt über der Tastatur im Sheet sichtbar. */
  const feldSichtbar = (event: FocusEvent) => {
    const ziel = event.target;
    if (ziel instanceof HTMLElement) {
      setTimeout(() => ziel.scrollIntoView({ block: 'center', behavior: 'smooth' }), 250);
    }
  };

  const gutscheinVerlassen = () => {
    neuOffen = false;
    neuerModus = 'buchung';
    formFehler = '';
  };

  /** Neuer Gutschein: fixe Bezeichnung, speichert in die Gutscheine-Tabelle. */
  const startNeuGutschein = () => {
    const entwurf = leererEntwurf('einnahme');
    entwurf.bezeichnung = 'Gutschein';
    entwurf.datum = erfassung.datum;
    neuerEntwurf = entwurf;
    neuerModus = 'gutschein';
    bearbeiteId = null;
    formFehler = '';
    neuOffen = true;
  };

  const startBearbeiten = (eintrag: AbrechnungEintrag) => {
    onJahrWechsel(Number(eintrag.datum.slice(0, 4)));
    neuOffen = false;
    sheetOffen = false;
    zelle = null;
    bearbeitungsEntwurf = entwurfVon(eintrag);
    formFehler = '';
    bearbeiteId = eintrag.id;
  };

  const abbrechen = () => {
    sheetOffen = false;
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

  const erfassungLeeren = () => {
    erfassung = {
      ...leererEntwurf(istEinnahme(erfassung.art) ? 'einnahme' : 'ausgabe'),
      datum: heute(),
    };
    formFehler = '';
  };

  /**
   * Kategorie-Vorschlag für neue Ausgaben: nach einer Tipppause erfragt; jede
   * Änderung an Bezeichnung oder Art, ein Leeren, Speichern oder Schließen
   * verwirft die offene Anfrage und den bisherigen Vorschlag.
   */
  const kategorieAnfragen = new RequestGate();
  const erfassteBezeichnung = $derived(erfassung.bezeichnung.trim());
  const erfassteArt = $derived(erfassung.art);
  $effect(() => {
    const entwurf = erfassung;
    const offen = sheetOffen && !gutscheinModus;
    void erfassteBezeichnung;
    void erfassteArt;
    return untrack(() => {
      vorschlagVerwerfen(entwurf);
      const bezeichnung = offen ? kategorieAnfrage(entwurf) : null;
      if (!bezeichnung) return;
      const signal = kategorieAnfragen.start();
      const pause = setTimeout(async () => {
        const antwort = await apiRequest<KategorieAntwort>('/api/abrechnung/kategorie-vorschlag', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ bezeichnung }),
          signal,
        });
        // Ein Fehlschlag bleibt still: es ist nur ein Vorschlag.
        // In ein Feld, in dem gerade der Cursor steht, wird nichts hineingeschrieben.
        const imFeld = document.activeElement?.getAttribute('aria-label') === 'Kategorie';
        const gilt = kategorieAnfragen.isCurrent(signal) && erfassung === entwurf && !senden;
        if (antwort.ok && gilt && !imFeld) {
          vorschlagUebernehmen(entwurf, bezeichnung, antwort.data);
        }
      }, 600);
      return () => {
        clearTimeout(pause);
        kategorieAnfragen.dispose();
      };
    });
  });

  /** Richtung des Sheets: + = Einnahme, − = Ausgabe; ein Gutschein ist eine Einnahme. */
  const richtungWaehlen = (art: 'einnahme' | 'ausgabe') => {
    if (gutscheinModus) {
      if (art === 'einnahme') return;
      gutscheinVerlassen();
    }
    erfassungArtWaehlen(art);
  };

  /** Art-Chips: Einnahme, Gutschein und Bareinlage (+) bzw. Ausgabe und Barentnahme (−). */
  const artChip = (art: ChipArt) => {
    if (art === 'gutschein') {
      startNeuGutschein();
      return;
    }
    gutscheinVerlassen();
    const richtung = art === 'einnahme' || art === 'bareinlage' ? 'einnahme' : 'ausgabe';
    erfassungArtWaehlen(richtung);
    if (art === 'bareinlage' || art === 'barentnahme') {
      bezeichnungWaehlen(erfassung, art === 'bareinlage' ? 'Bareinlage' : 'Barentnahme');
    } else if (istKassenBuchung(erfassung.art)) {
      erfassung.bezeichnung = '';
      erfassung.art = richtung;
      erfassung.privatPerson = '';
      erfassung.gegenbuchungAuswahl = '';
    }
    void tick().then(() => fokusErfassung());
  };

  type ChipArt = 'einnahme' | 'ausgabe' | 'bareinlage' | 'barentnahme' | 'gutschein';
  const EINNAHME_CHIPS: { art: ChipArt; label: string }[] = [
    { art: 'einnahme', label: 'Einnahme' },
    { art: 'gutschein', label: 'Gutschein' },
    { art: 'bareinlage', label: 'Bareinlage' },
  ];
  const AUSGABE_CHIPS: { art: ChipArt; label: string }[] = [
    { art: 'ausgabe', label: 'Ausgabe' },
    { art: 'barentnahme', label: 'Barentnahme' },
  ];

  const chipAktiv = (art: string): boolean =>
    art === 'gutschein' ? gutscheinModus : !gutscheinModus && erfassung.art === art;

  /**
   * + und − schalten die Richtung im Sheet, solange der Fokus
   * darin ist. In Zahl- und leeren Textfeldern wird die Taste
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
    richtungWaehlen(event.key === '+' ? 'einnahme' : 'ausgabe');
  };

  /** Fokus auf die Bezeichnung der Erfassungszeile — die nächste Buchung beginnt. */
  let erfassungsBezeichnung = $state<null | { fokusieren: () => void }>(null);
  const fokusErfassung = () => {
    // Auf Touch-Geräten öffnet ein Fokus sofort die Tastatur und verdeckt das Sheet.
    if (window.matchMedia('(pointer: fine)').matches) erfassungsBezeichnung?.fokusieren();
  };

  const sheetKeydown = (event: KeyboardEvent) => {
    artWahlKeydown(event);
    if (event.defaultPrevented) return;
    if (event.key === 'Escape') {
      event.preventDefault();
      abbrechen();
    } else if (
      event.key === 'Enter' &&
      !senden &&
      event.target instanceof HTMLInputElement &&
      event.target.type !== 'checkbox'
    ) {
      event.preventDefault();
      void (gutscheinModus ? entwurfSpeichern(neuerEntwurf) : erfassungSpeichern());
    }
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
    const verstoß = validiereBuchung(entwurf);
    if (verstoß.length > 0) {
      formFehler = verstoß[0].meldung;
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
    sheetZuletzt = `Gespeichert: ${entwurf.bezeichnung.trim()} (${vorschauBetrag(entwurf)})`;
    erfassung = { ...leererEntwurf(istEinnahme(art) ? 'einnahme' : 'ausgabe'), datum };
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
      startBearbeiten(partner ?? eintrag);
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
        geaendert.betrag = rundeBetrag(geaendert.anzahl, geaendert.einzelpreis);
        break;
      case 'einzelpreis':
        geaendert.einzelpreis = toZahl(edit.wert);
        geaendert.betrag = rundeBetrag(geaendert.anzahl, geaendert.einzelpreis);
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
      formFehler = regelMeldungen.kassenPerson;
      return;
    }
    // Unveränderte Zelle: nur schließen, nicht speichern.
    if (
      JSON.stringify(buchungVonEintrag(geaendert)) === JSON.stringify(buchungVonEintrag(eintrag))
    ) {
      zelle = null;
      return;
    }
    // Dieselben Regeln wie der Stift-Editor: ungültige Eingaben lassen die
    // Zelle offen, damit sich der Wert korrigieren lässt (Escape setzt zurück).
    const verstoß = validiereBuchung(entwurfVonEintrag(geaendert))[0];
    if (verstoß) {
      formFehler = verstoß.meldung;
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

  /**
   * Pfeil hoch/runter ändert die Anzahl um 1 (Minimum 1). Liefert den neuen
   * Wert und fängt die Taste ab, bei jeder anderen Taste null.
   */
  const anzahlPfeil = (event: KeyboardEvent, aktuell: string): string | null => {
    if (event.key !== 'ArrowUp' && event.key !== 'ArrowDown') return null;
    if (event.ctrlKey || event.metaKey || event.altKey) return null;
    event.preventDefault();
    const schritt = event.key === 'ArrowUp' ? 1 : -1;
    return String(Math.max(1, toZahl(aktuell) + schritt));
  };

  const zelleKeydown = (event: KeyboardEvent) => {
    if (zelle?.feld === 'anzahl') {
      const neu = anzahlPfeil(event, zelle.wert);
      if (neu !== null) {
        zelle.wert = neu;
        return;
      }
    }
    if (event.key === 'Enter' && !zelleSenden) {
      event.preventDefault();
      void zelleSpeichern();
    } else if (event.key === 'Escape') {
      zelle = null;
    }
  };

  const vorschauBetrag = (entwurf: Entwurf): string => {
    if (entwurf.art === 'einnahme') {
      const betrag = rundeBetrag(toZahl(entwurf.anzahl), toZahl(entwurf.einzelpreis));
      return betrag > 0 ? formatCurrency(betrag) : '';
    }
    return toZahl(entwurf.betrag) > 0 ? formatCurrency(toZahl(entwurf.betrag)) : '';
  };

  async function entwurfSpeichern(entwurf: Entwurf, id?: string) {
    const modus: Modus = id ? (id.startsWith('g:') ? 'gutschein' : 'buchung') : neuerModus;
    if (modus === 'gutschein' && !id && !entwurf.person.trim()) {
      formFehler = 'Bitte den Käufer angeben.';
      return;
    }
    const verstoß = validiereBuchung(entwurf, modus)[0];
    if (verstoß) {
      formFehler = verstoß.meldung;
      return;
    }

    // Sammelverknüpfung einer Kassenbewegung: vor jedem Schreiben die Summe prüfen.
    const vorher = alleEintraege.find((eintrag) => eintrag.id === id);
    const sammelGeaendert =
      !!vorher &&
      istKassenBuchung(entwurf.art) &&
      !entwurf.verknuepfungLoesen &&
      [...entwurf.sammelIds].sort().join() !== gegenbuchungIds(vorher).sort().join();
    if (sammelGeaendert && entwurf.sammelIds.length > 0) {
      const summe = alleEintraege
        .filter((eintrag) => entwurf.sammelIds.includes(eintrag.id))
        .reduce((wert, eintrag) => wert + eintrag.betrag, 0);
      if (rundeBetrag(1, summe) !== rundeBetrag(1, toZahl(entwurf.betrag))) {
        formFehler = regelMeldungen.sammelSumme;
        return;
      }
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
      if (!error && sammelGeaendert && id) {
        error = await onSammelVerknuepfung(id, [...entwurf.sammelIds]);
      }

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

  /** Vorschlagslisten: Bezeichnungen, Kategorien und Kunden aus dem Modul. */
  const einnahmeVorschlaege = $derived(einnahmeBezeichnungen(eintraege, produkte ?? []));
  const ausgabeVorschlaege = $derived(ausgabeBezeichnungen(eintraege));
  const kategorien = $derived(kategorieVorschlaege(eintraege));
  const kunden = $derived(kundenVorschlaege(eintraege));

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
          vorschlaege={kunden}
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
          vorschlaege={kunden}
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
    {#each kassenPersonen() as person (person)}
      <option value={person}>{person}</option>
    {/each}
  </select>
{/snippet}

{#snippet verknuepfungAuswahl(entwurf: Entwurf, modus: Modus = 'buchung', id?: string)}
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
          ? rundeBetrag(toZahl(entwurf.anzahl), toZahl(entwurf.einzelpreis))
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
  {@const kasse = alleEintraege.find((eintrag) => eintrag.id === id)}
  {#if kasse && istKassenBuchung(entwurf.art) && entwurf.art === kasse.art && !entwurf.verknuepfungLoesen && !kasse.gegenbuchungId?.startsWith('g:')}
    <details class="verknuepfung-details" open={entwurf.sammelIds.length > 0}>
      <summary>
        {entwurf.art === 'barentnahme' ? 'Einnahmen' : 'Ausgaben'} zuordnen (mehrere möglich)
      </summary>
      <SammelAuswahl
        {kasse}
        betrag={toZahl(entwurf.betrag)}
        eintraege={alleEintraege}
        bind:auswahl={entwurf.sammelIds}
      />
    </details>
  {/if}
{/snippet}

{#snippet feldGruppe(entwurf: Entwurf, modus: Modus, id?: string)}
  <div
    class="feld feld-gruppe"
    class:ohne-inhalt={modus === 'gutschein' || entwurf.art === 'einnahme'}
  >
    {#if modus === 'gutschein'}{:else if entwurf.art === 'ausgabe'}
      <VorschlagsEingabe
        bind:wert={entwurf.kategorie}
        vorschlaege={kategorien}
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
  <div
    class="feld feld-alpakas"
    class:ohne-inhalt={modus !== 'buchung' || entwurf.art !== 'ausgabe'}
  >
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
            onkeydown={(event) => {
              const neu = anzahlPfeil(event, entwurf.anzahl);
              if (neu !== null) entwurf.anzahl = neu;
              else onZeileKeydown(event, entwurf, id);
            }}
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
    {#if modus === 'buchung' && entwurf.art === 'einnahme'}
      <label class="checkbox klein">
        <input type="checkbox" bind:checked={entwurf.bezahlt} />
        <span>bezahlt</span>
      </label>
    {/if}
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
      {@render verknuepfungAuswahl(entwurf, modus, id)}
    </td>
  </tr>
{/snippet}

{#snippet sheetInhalt(entwurf: Entwurf, gutschein: boolean)}
  {@const ein = istEinnahme(entwurf.art)}
  {@const mitMenge = entwurf.art === 'einnahme' && !gutschein}
  {@const vorschau = gutschein
    ? toZahl(entwurf.betrag) > 0
      ? formatCurrency(toZahl(entwurf.betrag))
      : ''
    : vorschauBetrag(entwurf)}
  <div class="sheet-kopf">
    <div class="art-wahl" role="group" aria-label="Richtung">
      <button
        type="button"
        class="art-knopf ein"
        class:aktiv={ein}
        aria-pressed={ein}
        aria-label="Einnahme"
        title="Einnahme (Taste +)"
        onclick={() => richtungWaehlen('einnahme')}
      >
        +
      </button>
      <button
        type="button"
        class="art-knopf aus"
        class:aktiv={!ein}
        aria-pressed={!ein}
        aria-label="Ausgabe"
        title="Ausgabe (Taste −)"
        onclick={() => richtungWaehlen('ausgabe')}
      >
        −
      </button>
    </div>
    <button type="button" class="icon-button" aria-label="Schließen" onclick={abbrechen}>
      <X />
    </button>
  </div>

  <div class="sheet-betrag" class:ein class:aus={!ein}>
    <span aria-hidden="true">{ein ? '+' : '−'}</span>
    {#if mitMenge}
      <input
        type="text"
        inputmode="decimal"
        bind:value={entwurf.einzelpreis}
        placeholder="0,00"
        aria-label="Einzelpreis in Euro"
      />
    {:else}
      <input
        type="text"
        inputmode="decimal"
        bind:value={entwurf.betrag}
        placeholder="0,00"
        aria-label="Betrag in Euro"
        disabled={istKassenBuchung(entwurf.art) &&
          !!entwurf.gegenbuchungId &&
          !entwurf.verknuepfungLoesen}
      />
    {/if}
    <span aria-hidden="true">€</span>
  </div>

  {#if mitMenge}
    <div class="sheet-menge">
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
          onkeydown={(event) => {
            const neu = anzahlPfeil(event, entwurf.anzahl);
            if (neu !== null) entwurf.anzahl = neu;
          }}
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
      <span class="betrag-vorschau">{vorschau ? `= ${vorschau}` : ''}</span>
    </div>
  {/if}

  <div class="sheet-chips" role="group" aria-label="Art der Buchung">
    {#each ein ? EINNAHME_CHIPS : AUSGABE_CHIPS as chip (chip.art)}
      <button
        type="button"
        class="sheet-chip"
        class:aktiv={chipAktiv(chip.art)}
        aria-pressed={chipAktiv(chip.art)}
        onclick={() => artChip(chip.art)}
      >
        {chip.label}
      </button>
    {/each}
  </div>

  {#if gutschein}
    <VorschlagsEingabe
      bind:wert={entwurf.person}
      vorschlaege={kunden}
      placeholder="Verkauft an"
      ariaLabel="Verkauft an"
    />
  {:else}
    <VorschlagsEingabe
      bind:this={erfassungsBezeichnung}
      bind:wert={() => entwurf.bezeichnung, (wert) => bezeichnungWaehlen(entwurf, wert)}
      vorschlaege={ein ? einnahmeVorschlaege : ausgabeVorschlaege}
      placeholder="Wofür? (z. B. Führung)"
      ariaLabel="Bezeichnung"
    />
  {/if}

  <div class="sheet-zeile">
    <input type="date" bind:value={entwurf.datum} aria-label="Datum" />
    {#if entwurf.art === 'einnahme' && !gutschein}
      <VorschlagsEingabe
        klein
        bind:wert={entwurf.person}
        vorschlaege={kunden}
        placeholder="Käufer (optional)"
        ariaLabel="Käufer"
      />
    {:else if entwurf.art === 'ausgabe'}
      <div>
        <VorschlagsEingabe
          bind:wert={
            () => entwurf.kategorie,
            (wert) => {
              // Wer selbst tippt, will keine Antwort mehr, auch nicht nach dem Leeren.
              kategorieAnfragen.dispose();
              kategorieSetzen(entwurf, wert);
            }
          }
          vorschlaege={kategorien}
          placeholder="Kategorie"
          ariaLabel="Kategorie"
        />
        {#if entwurf.kategorieIstVorschlag}
          <span class="kategorie-vorschlag" role="status">Vorschlag</span>
        {/if}
      </div>
    {:else if istKassenBuchung(entwurf.art)}
      {@render personAuswahl(entwurf)}
    {/if}
  </div>

  {#if entwurf.art === 'ausgabe'}
    <div class="sheet-feld">
      <AlpakaAuswahl
        bind:wert={entwurf.alpakaIds}
        alpakas={alpakas ?? []}
        placeholder="Alpaka (optional)"
        ariaLabel="Alpakas, Mehrfachauswahl für Ereignisse"
      />
    </div>
  {/if}
  {#if entwurf.art === 'ausgabe' || istKassenBuchung(entwurf.art)}
    <input
      type="text"
      bind:value={entwurf.notiz}
      placeholder="Notiz (optional)"
      aria-label="Notiz"
    />
  {/if}
  {#if entwurf.art === 'einnahme' && !gutschein}
    <label class="checkbox klein">
      <input type="checkbox" bind:checked={entwurf.bezahlt} />
      <span>bezahlt</span>
    </label>
  {/if}

  {@render verknuepfungAuswahl(entwurf, gutschein ? 'gutschein' : 'buchung')}

  {#if formFehler}
    <p class="sheet-fehler" role="alert">{formFehler}</p>
  {/if}
  {#if produktFrage}
    <div class="sheet-frage">
      <span class="frage-text">„{produktFrage.name}“ als Produkt anlegen?</span>
      <button type="button" class="chip-knopf" onclick={produktAnlegen}>Anlegen</button>
      <button type="button" class="chip-knopf" onclick={() => (produktFrage = null)}>Nein</button>
    </div>
  {/if}
  {#if sheetZuletzt && !gutschein}
    <p class="sheet-zuletzt" role="status">{sheetZuletzt}</p>
  {/if}

  <div class="sheet-aktionen">
    <button
      type="button"
      class="sheet-speichern"
      class:aus={!ein}
      disabled={senden}
      onclick={() => (gutschein ? entwurfSpeichern(neuerEntwurf) : erfassungSpeichern())}
    >
      {#if gutschein}Gutschein speichern{:else}{vorschau
          ? `${ein ? '+' : '−'}${vorschau} `
          : ''}buchen{/if}
    </button>
    <button
      type="button"
      class="sheet-leeren"
      onclick={() => (gutschein ? abbrechen() : erfassungLeeren())}
    >
      {gutschein ? 'Abbrechen' : 'Leeren'}
    </button>
  </div>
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
                      {#each kassenPersonen() as person (person)}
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
                  {@render zellenVorschlag(eintrag, 'person', true, kunden, 'Käufer', kaufLesbar)}
                {:else}
                  {#snippet kategorieLesbar()}{eintrag.kategorie ?? 'Kategorie …'}{/snippet}
                  {@render zellenVorschlag(
                    eintrag,
                    'kategorie',
                    true,
                    kategorien,
                    'Kategorie',
                    kategorieLesbar,
                  )}
                {/if}
              </td>
              <td
                class="buchung-zelle"
                class:hat-details={!!eintrag.notiz || !!eintrag.gegenbuchungId}
              >
                {#if zeile.gegenbuchung && istKassenBuchung(eintrag.art)}<span class="paar-hinweis">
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
                  {#if gegenbuchungIds(eintrag).length > 1}
                    <button
                      class="verknuepfungs-link"
                      type="button"
                      onclick={() => startBearbeiten(eintrag)}
                    >
                      {gegenbuchungIds(eintrag).length}
                      {eintrag.art === 'barentnahme' ? 'Einnahmen' : 'Ausgaben'} verknüpft
                    </button>
                  {:else if partner}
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
                  disabled={eintrag.gegenbuchungId?.startsWith('g:') ||
                    istSammelVerknuepft(eintrag, alleEintraege)}
                  title={eintrag.gegenbuchungId?.startsWith('g:') ||
                  istSammelVerknuepft(eintrag, alleEintraege)
                    ? 'Zum Löschen zuerst die Verknüpfung lösen'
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
          <td colspan="7">Keine Buchungen in {jahr}. Tippe auf „+ Buchung“.</td>
        </tr>
      {/each}

      {#if produktFrage && !sheetOffen}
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

      {#if formFehler && bearbeiteId === null && !sheetOffen}
        <tr class="fehler-zeile">
          <td colspan="7">{formFehler}</td>
        </tr>
      {/if}
    </tbody>
  </table>
</div>

<section class="summe" aria-label="Summen {jahr}">
  <span class="summe-label">Saldo {jahr}</span>
  <strong class="summe-saldo">{formatCurrency(saldo)}</strong>
  <span class="summe-teile">
    <span class="ein" title="Einnahmen + Bareinlagen">+{formatCurrency(einnahmen)} Eingänge</span>
    ·
    <span class="aus" title="Ausgaben + Barentnahmen">−{formatCurrency(ausgaben)} Ausgänge</span>
  </span>
</section>

{#if !sheetOffen}
  <button type="button" class="neu-knopf" onclick={sheetOeffnen}>
    <Plus /> Buchung
  </button>
{:else}
  <div class="sheet-schleier" onclick={abbrechen} role="presentation"></div>
  <div
    class="sheet"
    role="dialog"
    aria-modal="true"
    aria-label="Neue Buchung"
    tabindex="-1"
    onkeydown={sheetKeydown}
    onfocusin={feldSichtbar}
  >
    {@render sheetInhalt(gutscheinModus ? neuerEntwurf : erfassung, gutscheinModus)}
  </div>
{/if}

<style>
  .sortier-hinweis {
    margin: 0 0 0.75rem;
    font-size: 0.85rem;
    color: rgb(var(--tinte) / 0.7);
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
    color: rgb(var(--tinte) / 0.7);
  }
  .buchungen tr.jahresfremd {
    background: rgb(var(--tinte) / 0.04);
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

  /* iPad hochkant: Platz für beide 44-px-Knöpfe der Aktionsspalte. */
  @media (min-width: 721px) and (max-width: 1100px) {
    .buchungen th:nth-child(4) {
      width: 16%;
    }
    .buchungen th:nth-child(7) {
      width: 12%;
    }
  }

  .person-auswahl {
    width: 100%;
    min-width: 0;
    padding: 0.35rem 0.45rem;
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.4rem;
    font: inherit;
    font-size: 0.95rem;
    color: var(--taubenblau);
    background: var(--weiss);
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
    background: rgb(var(--tinte) / 0.06);
  }

  .zahl .zellen-knopf {
    text-align: right;
  }

  .betrag-zelle .zellen-knopf {
    padding-right: 0;
  }

  .neben {
    font-size: 0.85rem;
    color: rgb(var(--tinte) / 0.6);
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
    background: var(--weiss);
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

  /* Art-Umschalter links vom Datum: + = Einnahme, − = Ausgabe. */
  .art-wahl {
    display: inline-flex;
    width: 3.6rem;
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.4rem;
    background: var(--weiss);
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
    color: rgb(var(--tinte) / 0.4);
    cursor: pointer;
  }

  .art-knopf:hover {
    background: rgb(var(--tinte) / 0.06);
  }

  .art-knopf.ein.aktiv {
    background: var(--weidegruen);
    color: #fff;
  }

  .art-knopf.aus.aktiv {
    background: var(--backstein);
    color: #fff;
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

  .aktionen-th {
    width: 5rem;
  }

  .icon-button :global(svg) {
    width: 1.1rem;
    height: 1.1rem;
  }

  .loesch-bestaetigen {
    color: var(--fehler);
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
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: flex-end;
  }

  .feld-aktionen .checkbox {
    margin: 0 auto 0 0;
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
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.4rem;
    background: var(--weiss);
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
    background: rgb(var(--tinte) / 0.08);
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
  @media (max-width: 1000px) {
    /* Leere Spaltenplatzhalter erschienen gestapelt als leere Balken. */
    .editor-felder > .ohne-inhalt {
      display: none;
    }
  }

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

    /* Große Treffer für den Daumen: − und + der Anzahl. */
    .stepper-knopf {
      width: 2.5rem;
      min-height: 2.5rem;
      font-size: 1.25rem;
    }

    .betrag-vorschau {
      text-align: left;
    }
  }

  /* Saldo-Karte: Summen ohne Trennlinien. */
  .summe {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 0.15rem;
    margin: 1.25rem 0 5.5rem;
    padding: 1.25rem 1rem;
    border-radius: 1.2rem;
    background: rgb(var(--tinte) / 0.05);
    color: var(--taubenblau);
  }

  .summe-label {
    font-size: 0.9rem;
    opacity: 0.75;
  }

  .summe-saldo {
    font-size: 2.2rem;
    line-height: 1.2;
    font-variant-numeric: tabular-nums;
  }

  .summe-teile {
    font-size: 0.9rem;
    text-align: center;
  }

  .neu-knopf {
    position: fixed;
    right: 1rem;
    bottom: calc(1rem + env(safe-area-inset-bottom));
    z-index: 20;
    display: inline-flex;
    align-items: center;
    gap: 0.4rem;
    min-height: 2.75rem;
    padding: 0.5rem 1.1rem;
    border: 0;
    border-radius: 999px;
    background: var(--taubenblau);
    color: var(--auf-akzent);
    font: inherit;
    font-weight: 700;
    box-shadow: 0 4px 14px rgb(var(--tinte) / 0.3);
    cursor: pointer;
  }

  .neu-knopf :global(svg) {
    width: 1.1rem;
    height: 1.1rem;
  }

  /* Erfassungs-Sheet: am unteren Rand, auf breiten Viewports zentriert. */
  .sheet-schleier {
    position: fixed;
    inset: 0;
    z-index: 40;
    background: rgb(0 0 0 / 0.4);
  }

  .sheet {
    position: fixed;
    left: 50%;
    bottom: 0;
    z-index: 41;
    transform: translateX(-50%);
    display: flex;
    flex-direction: column;
    gap: 0.6rem;
    width: min(100%, 34rem);
    max-height: 92dvh;
    overflow-x: hidden;
    overflow-y: auto;
    box-sizing: border-box;
    padding: 1rem 1rem calc(1rem + env(safe-area-inset-bottom));
    border-radius: 1.3rem 1.3rem 0 0;
    background: var(--schurwolle);
    color: var(--taubenblau);
    box-shadow: 0 -6px 24px rgb(0 0 0 / 0.25);
  }

  /* Alle Felder gleich hoch und breit, auch die der Kind-Komponenten
     (Vorschlagsfelder, Alpaka-Auswahl); die Kinder setzen ihre Größen selbst,
     daher !important. */
  .sheet :global(input:not([type='checkbox'])),
  .sheet :global(select),
  .sheet-feld :global(button) {
    display: block;
    width: 100%;
    min-width: 0;
    max-width: 100%;
    height: 2.9rem !important;
    margin: 0 !important;
    box-sizing: border-box;
    padding: 0 0.75rem !important;
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.6rem !important;
    font-family: inherit;
    background: var(--weiss);
    color: var(--taubenblau);
    text-align: left;
    -webkit-appearance: none;
    appearance: none;
  }

  .sheet :global(select) {
    padding-right: 2rem !important;
    background-image:
      linear-gradient(45deg, transparent 50%, currentColor 50%),
      linear-gradient(135deg, currentColor 50%, transparent 50%) !important;
    background-position:
      calc(100% - 1.15rem) 1.25rem,
      calc(100% - 0.8rem) 1.25rem !important;
    background-size: 0.35rem 0.35rem !important;
    background-repeat: no-repeat !important;
  }

  /* iOS setzt den Text nativer Datumsfelder oben: hier horizontal und
     vertikal zentriert. */
  .sheet :global(input[type='date']) {
    display: flex;
    align-items: center;
    justify-content: center;
    min-height: 2.9rem;
    text-align: center;
  }

  .sheet :global(input[type='date']::-webkit-date-and-time-value) {
    min-height: 1.5em;
    margin: 0;
    text-align: center;
  }

  .sheet :global(input[type='date']::-webkit-datetime-edit) {
    padding: 0;
  }

  .sheet :global(input:focus),
  .sheet :global(select:focus),
  .sheet-feld :global(button:focus) {
    outline: 2px solid var(--taubenblau);
    outline-offset: 1px;
  }

  .sheet > :global(*) {
    min-width: 0;
    max-width: 100%;
  }

  .sheet-kopf {
    display: flex;
    align-items: center;
    justify-content: space-between;
  }

  .sheet .art-wahl {
    width: 5.6rem;
  }

  .sheet .art-knopf {
    width: 2.8rem;
    padding: 0.45rem 0;
    font-size: 1.2rem;
  }

  .sheet-betrag {
    display: flex;
    align-items: baseline;
    justify-content: center;
    gap: 0.3rem;
    font-size: 2.4rem;
    font-weight: 700;
  }

  /* Der Betrag bleibt groß: überstimmt die globale 16-px-Regel für Touch-Geräte. */
  .sheet .sheet-betrag input:not([type='checkbox']) {
    width: 9rem;
    height: auto !important;
    padding: 0 !important;
    border: none;
    background: none;
    font-size: 2.4rem !important;
    font-weight: 700;
    text-align: center;
    color: inherit;
  }

  .sheet .sheet-betrag input:focus {
    outline: none;
    border-bottom: 2px solid currentColor;
  }

  .sheet-menge {
    display: flex;
    align-items: center;
    justify-content: center;
    gap: 0.75rem;
  }

  .sheet .stepper-knopf {
    width: 2.75rem;
    min-height: 2.5rem;
    font-size: 1.25rem;
  }

  .sheet .stepper :global(.eingabe-stueck) {
    width: 2.75rem !important;
    height: 2.5rem !important;
    padding: 0 !important;
    border: none;
    border-radius: 0 !important;
    text-align: center;
  }

  .sheet .betrag-vorschau {
    margin: 0;
  }

  .sheet-chips {
    display: flex;
    gap: 0.4rem;
    padding-bottom: 0.2rem;
    overflow-x: auto;
  }

  .sheet-chip {
    flex: none;
    padding: 0.45rem 0.9rem;
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 999px;
    background: var(--weiss);
    color: var(--taubenblau);
    font: inherit;
    cursor: pointer;
  }

  .sheet-chip.aktiv {
    border-color: transparent;
    background: var(--taubenblau);
    color: var(--auf-akzent);
  }

  .sheet-zeile {
    display: grid;
    grid-template-columns: 10.5rem minmax(0, 1fr);
    gap: 0.5rem;
    align-items: start;
  }

  .kategorie-vorschlag {
    display: block;
    margin-top: 0.2rem;
    font-size: 0.75rem;
    font-weight: 600;
    color: var(--taubenblau);
  }

  .sheet-fehler {
    margin: 0;
    color: var(--fehler);
  }

  .sheet-frage {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 0.5rem;
    padding: 0.5rem 0.75rem;
    border-radius: 0.6rem;
    background: rgba(141, 165, 211, 0.16);
    font-size: 0.9rem;
  }

  .sheet-frage .frage-text {
    margin: 0;
    flex-basis: 100%;
  }

  .sheet-zuletzt {
    margin: 0;
    font-size: 0.9rem;
    color: var(--weidegruen);
  }

  .sheet-aktionen {
    display: flex;
    gap: 0.5rem;
  }

  .sheet-speichern {
    flex: 1;
    min-height: 2.9rem;
    border: none;
    border-radius: 0.7rem;
    background: var(--weidegruen);
    color: #fff;
    font: inherit;
    font-weight: 700;
    cursor: pointer;
  }

  .sheet-speichern.aus {
    background: var(--backstein);
  }

  .sheet-speichern:disabled {
    opacity: 0.6;
    cursor: default;
  }

  .sheet-leeren {
    padding: 0 1rem;
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.7rem;
    background: none;
    color: inherit;
    font: inherit;
    cursor: pointer;
  }
</style>
