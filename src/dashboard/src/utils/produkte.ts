/**
 * Produkt type definitions and normalization utilities.
 *
 * Produkte sind die Stammdaten hinter den Kassenbuch-Vorschlägen und der
 * Sortiment-Übersicht auf der Abrechnungsseite: Name, Preis und der Tag,
 * ab dem sie aus dem Sortiment sind (null = im Sortiment).
 */

export interface Produkt {
  id: string;
  name: string;
  preis: number;
  sortimentAus: string | null;
}

export interface ProduktRaw {
  id?: string;
  Id?: string;
  name?: string;
  Name?: string;
  preis?: number;
  Preis?: number;
  sortimentAus?: string | null;
  SortimentAus?: string | null;
}

/**
 * Normalizes a produkt to handle both camelCase and PascalCase field names.
 */
export const normalizeProdukt = (produkt: ProduktRaw | null | undefined): Produkt => ({
  id: produkt?.id ?? produkt?.Id ?? '',
  name: produkt?.name ?? produkt?.Name ?? '',
  preis: produkt?.preis ?? produkt?.Preis ?? 0,
  sortimentAus: produkt?.sortimentAus ?? produkt?.SortimentAus ?? null,
});

/**
 * Normalizes an array of produkte.
 */
export const normalizeProdukte = (produkte: ProduktRaw[] | null | undefined): Produkt[] => {
  if (!Array.isArray(produkte)) return [];
  return produkte.map(normalizeProdukt);
};

export interface ProduktBuchung {
  name: string;
  preis: number;
  sortimentAus?: string | null;
}

/** Produkte im Sortiment zuerst (alphabetisch), danach die aus dem Sortiment. */
export const sortProdukte = (produkte: Produkt[]): Produkt[] =>
  produkte.toSorted(
    (x, y) =>
      Number(x.sortimentAus !== null) - Number(y.sortimentAus !== null) ||
      x.name.localeCompare(y.name, 'de'),
  );
