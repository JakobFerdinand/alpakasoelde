/**
 * Produkt type definitions.
 *
 * Produkte sind die Stammdaten hinter den Kassenbuch-Vorschlägen und der
 * Sortiment-Übersicht auf der Abrechnungsseite: Name, Preis und der Tag,
 * ab dem sie aus dem Sortiment sind (null = im Sortiment). GET /api/produkte
 * antwortet jedes Feld in camelCase, dieses Interface ist die Payload-Form.
 */

export interface Produkt {
  id: string;
  name: string;
  preis: number;
  sortimentAus: string | null;
}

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
