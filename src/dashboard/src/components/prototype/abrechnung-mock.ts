/**
 * PROTOTYPE (wegwerfbar): Mock-Daten für die Abrechnungs-Prototypen.
 *
 * Die Frage: "Wie soll eine einfache Einnahmen/Ausgaben-Abrechnung pro Jahr
 * im Dashboard aussehen?" Die Zahlen stammen grob aus der bisherigen
 * Numbers-Abrechnung (Blatt 1); Datumsangaben und die Jahre 2024/2026 sind
 * ergänzt, damit die Jahresauswahl etwas zu zeigen hat. Es gibt dafür noch
 * keine API und keine Persistenz - rein im Speicher.
 */

export type Verkauf = {
  datum: string;
  produkt: string;
  kaeufer: string;
  anzahl: number;
  einzelpreis: number;
  zahlart: 'Bar' | 'Online';
  bezahlt: boolean;
};

export type Ausgabe = {
  datum: string;
  kategorie: string;
  beschreibung: string;
  betrag: number;
};

let verkaufId = 0;
const v = (
  datum: string,
  produkt: string,
  kaeufer: string,
  anzahl: number,
  einzelpreis: number,
  zahlart: Verkauf['zahlart'] = 'Bar',
  bezahlt = true,
): Verkauf => ({ datum, produkt, kaeufer, anzahl, einzelpreis, zahlart, bezahlt });

let ausgabeId = 0;
const a = (datum: string, kategorie: string, beschreibung: string, betrag: number): Ausgabe => ({
  datum,
  kategorie,
  beschreibung,
  betrag,
});

const verkaeufe: Verkauf[] = [
  // 2025 (großteils aus der Numbers-Abrechnung)
  v('2025-03-08', 'Decke beige', 'Anna', 1, 190, 'Bar'),
  v('2025-03-08', 'Alpaka-Anhänger', 'Anna', 2, 5),
  v('2025-04-05', 'Schuheinlagen', 'Vanessa', 3, 15),
  v('2025-04-05', 'Schuheinlagen', 'Claudia', 3, 15),
  v('2025-04-05', 'Schuheinlagen', 'Conny', 2, 15, 'Online'),
  v('2025-04-12', 'Zauberwolle', 'Hannah', 1, 15),
  v('2025-04-12', 'Schuheinlagen', 'Uschi', 3, 15),
  v('2025-05-03', 'Hausschuhe', 'Petra', 1, 35),
  v('2025-05-03', 'Schuheinlagen', 'Manuela', 2, 15, 'Online'),
  v('2025-05-10', 'Poster mit Bezug', 'Dani', 2, 50),
  v('2025-05-10', 'Schuheinlagen', 'Dani', 1, 15),
  v('2025-05-10', 'Hausschuhe', 'Dani', 2, 35),
  v('2025-05-10', 'Decke', 'Dani', 1, 190, 'Online'),
  v('2025-06-07', 'Alpakawanderung', 'Claudia', 1, 70),
  v('2025-06-07', 'Alpakawanderung', 'Simone', 1, 100),
  v('2025-06-14', 'Alpakawanderung', 'Lisa', 1, 70),
  v('2025-06-14', 'Alpakawanderung', 'Christian', 1, 70, 'Online'),
  v('2025-06-14', 'Schuheinlagen', 'Christian', 2, 15),
  v('2025-06-21', 'Alpaka-Anhänger', 'Lisa', 2, 2.5),
  v('2025-06-28', 'Alpakawanderung', 'Christian', 1, 70),
  v('2025-07-05', 'Hausschuhe', 'Sandra', 1, 35),
  v('2025-07-05', 'Schuheinlagen', 'Sandra', 2, 15),
  v('2025-07-05', 'Sitzunterlage', 'Sandra', 1, 20),
  v('2025-07-12', 'Schuheinlagen', 'Dominik', 1, 15, 'Online', false),
  v('2025-07-19', 'Schuheinlagen', 'Manfred', 3, 15),
  v('2025-08-02', 'Schuheinlagen', 'Simone', 1, 15),
  v('2025-08-02', 'Schuheinlagen', 'Uschi', 2, 15, 'Online'),
  v('2025-08-16', 'Hausschuhe', 'Dani', 2, 35),
  v('2025-09-06', 'Schuheinlagen', 'Nathalie', 1, 15),
  v('2025-09-13', 'Alpakawanderung', 'Detlef', 1, 70, 'Online'),
  v('2025-09-20', 'Hausschuhe', 'Manfred', 1, 35),
  v('2025-10-04', 'Socken', 'Wolfgang Liedertafel', 2, 30),
  v('2025-10-04', 'Wanderung', 'Doreen', 1, 92, 'Online', false),
  v('2025-10-18', 'Schuheinlagen', 'Barbara', 1, 15),
  v('2025-10-18', 'Wolle', 'Barbara', 1, 15, 'Bar', false),
  v('2025-11-01', 'Schuheinlagen', 'Jasmin', 1, 15),
  v('2025-11-15', 'Wandergutschein', 'Barbara Huber', 1, 70, 'Online', false),
  v('2025-11-29', 'Stepdecke', 'Bartosch', 2, 250, 'Online', false),
  v('2025-12-06', 'Stepdecke', 'Dani', 1, 200, 'Online'),
  // 2024 (erfundene Beispiele)
  v('2024-05-11', 'Alpakawanderung', 'Familie Gruber', 1, 70),
  v('2024-06-08', 'Schuheinlagen', 'Renate', 2, 15),
  v('2024-09-14', 'Alpakawanderung', 'Schulklasse Stainach', 1, 100, 'Online'),
  v('2024-11-30', 'Wolle', 'Helga', 3, 15),
  v('2024-12-07', 'Stepdecke', 'Kerstin', 1, 200, 'Online'),
  // 2026 (laufendes Jahr, Stand Dezember)
  v('2026-03-21', 'Schuheinlagen', 'Martina', 2, 15),
  v('2026-04-11', 'Alpakawanderung', 'Familie Steiner', 1, 75, 'Online'),
  v('2026-05-09', 'Hausschuhe', 'Gerlinde', 1, 35),
  v('2026-05-09', 'Wolle', 'Gerlinde', 1, 15),
  v('2026-06-13', 'Alpakawanderung', 'Thomas', 1, 75),
  v('2026-06-13', 'Schuheinlagen', 'Thomas', 2, 15),
  v('2026-07-04', 'Alpaka-Anhänger', 'Mia', 2, 5),
  v('2026-07-18', 'Wandergutschein', 'Sepp', 1, 75, 'Online', false),
  v('2026-08-15', 'Stepdecke', 'Kerstin', 1, 200, 'Online'),
  v('2026-09-12', 'Alpakawanderung', 'Betriebsausflug Mayr', 1, 100, 'Online'),
  v('2026-10-03', 'Schuheinlagen', 'Ingrid', 3, 15),
  v('2026-11-21', 'Socken', 'Liedertafel Enns', 4, 30, 'Bar', false),
  v('2026-12-05', 'Wandergutschein', 'Christine', 1, 75, 'Online'),
];

const ausgaben: Ausgabe[] = [
  // 2025
  a('2025-02-14', 'Heu & Futter', 'Heufutter', 120),
  a('2025-03-15', 'Einkauf Produkte', 'Einkauf Produkte (Frühjahrsmarkt)', 290),
  a('2025-04-19', 'Einkauf Produkte', 'Einkauf Produkte', 499),
  a('2025-05-24', 'Gerät & Werkzeug', 'Scheren', 250),
  a('2025-06-10', 'Heu & Futter', 'Heu', 70),
  a('2025-07-22', 'Tierarzt', 'Tierarzt (entwurmen)', 16),
  a('2025-08-30', 'Heu & Futter', 'Heu', 150),
  a('2025-10-11', 'Einkauf Produkte', 'Einkauf Produkte (Herbst)', 276),
  // 2024
  a('2024-04-13', 'Gerät & Werkzeug', 'Scheren', 240),
  a('2024-05-18', 'Einkauf Produkte', 'Einkauf Produkte', 180),
  a('2024-07-06', 'Heu & Futter', 'Heu', 90),
  a('2024-08-17', 'Tierarzt', 'Tierarzt (Kontrolluntersuchung)', 45),
  a('2024-11-09', 'Einkauf Produkte', 'Einkauf Produkte (Weihnachtsmarkt)', 310),
  // 2026
  a('2026-03-14', 'Einkauf Produkte', 'Einkauf Produkte (Frühjahr)', 330),
  a('2026-04-25', 'Gerät & Werkzeug', 'Scheren (Schleifservice)', 60),
  a('2026-05-16', 'Heu & Futter', 'Heufutter', 140),
  a('2026-06-27', 'Tierarzt', 'Tierarzt (entwurmen)', 18),
  a('2026-08-08', 'Heu & Futter', 'Heu', 160),
  a('2026-09-19', 'Einkauf Produkte', 'Einkauf Produkte (Herbst)', 240),
  a('2026-10-24', 'Tierarzt', 'Tierarzt (Hufpflege)', 55),
  a('2026-11-14', 'Heu & Futter', 'Heu (Wintervorrat)', 210),
];

export const abrechnungsJahre = [2024, 2025, 2026];

export const verkaeufeFuer = (jahr: number): Verkauf[] =>
  verkaeufe.filter((verkauf) => verkauf.datum.startsWith(String(jahr)));

export const ausgabenFuer = (jahr: number): Ausgabe[] =>
  ausgaben.filter((ausgabe) => ausgabe.datum.startsWith(String(jahr)));

export const einnahmenSumme = (verkaeufe: Verkauf[]): number =>
  verkaeufe.reduce((summe, verkauf) => summe + verkauf.anzahl * verkauf.einzelpreis, 0);

export const ausgabenSumme = (ausgaben: Ausgabe[]): number =>
  ausgaben.reduce((summe, ausgabe) => summe + ausgabe.betrag, 0);

export type Summierung = { schluessel: string; betrag: number };

export const nachProdukt = (verkaeufe: Verkauf[]): Summierung[] => {
  const map = new Map<string, number>();
  for (const verkauf of verkaeufe) {
    const wert = verkauf.anzahl * verkauf.einzelpreis;
    map.set(verkauf.produkt, (map.get(verkauf.produkt) ?? 0) + wert);
  }
  return [...map.entries()]
    .map(([schluessel, betrag]) => ({ schluessel, betrag }))
    .sort((x, y) => y.betrag - x.betrag);
};

export const nachKategorie = (ausgaben: Ausgabe[]): Summierung[] => {
  const map = new Map<string, number>();
  for (const ausgabe of ausgaben) {
    map.set(ausgabe.kategorie, (map.get(ausgabe.kategorie) ?? 0) + ausgabe.betrag);
  }
  return [...map.entries()]
    .map(([schluessel, betrag]) => ({ schluessel, betrag }))
    .sort((x, y) => y.betrag - x.betrag);
};

export const monatsSummen = (jahr: number) => {
  const monate = Array.from({ length: 12 }, () => ({ einnahmen: 0, ausgaben: 0 }));
  for (const verkauf of verkaeufeFuer(jahr)) {
    const monat = Number(verkauf.datum.slice(5, 7)) - 1;
    monate[monat].einnahmen += verkauf.anzahl * verkauf.einzelpreis;
  }
  for (const ausgabe of ausgabenFuer(jahr)) {
    const monat = Number(ausgabe.datum.slice(5, 7)) - 1;
    monate[monat].ausgaben += ausgabe.betrag;
  }
  return monate;
};
