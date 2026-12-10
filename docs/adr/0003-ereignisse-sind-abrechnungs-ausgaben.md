# Ereignisse sind Abrechnungs-Ausgaben mit Tierbezug

Ein Ereignis ist kein eigener Datentyp neben den Ausgaben, sondern eine Ausgabe mit Alpaka-Bezug: eine Zeile in der `abrechnung`-Tabelle, deren `AlpakaIds` (`'id1;id2'`) leer oder gefüllt ist. Zwei unabhängige Attribute — Betrag und Tierbezug — ergeben die vier Fälle: Betrag > 0 ohne Alpaka ist eine einfache Ausgabe („Heu kaufen"), Betrag > 0 mit Alpaka ist ein Ereignis mit Kosten („Tierarzt"), Betrag 0 mit Alpaka ist ein reines Ereignis ohne Kosten („Nägel schneiden"), Betrag 0 ohne Alpaka wird abgelehnt. Die `events`-Tabelle und die `/api/events`-Endpoints sind entfallen; Daten liegen als Archiv in Storage.

Supersedes [ADR 0002](0002-abrechnung-merges-three-sources.md): `GET /api/abrechnung` mischt nur noch zwei Quellen — eigene Buchungen (mit Ereignissen darunter) und verkaufte Gutscheine. `?jahr=alle` liefert alle Jahre in einem Rutsch (Hof-Übersicht).

## Considered options

- **`events`-Tabelle als Obermenge** (alle Ausgaben dort, `abrechnung` nur Einnahmen): verworfen, weil `EventEntity` kein `Anzahl`/`Bezahlt`/`Person` trägt und „Ausgaben in Tabelle X, Einnahmen in Tabelle Y" eine unschöne Achse ist.
- **Nur die UX vereinheitlichen** (ein Formular, das je nach Alpaka-Auswahl in zwei Tabellen schreibt): verworfen, weil zwei Stores und die read-only-Zeilen das eigentliche Problem blieben.

## Consequences

- Ausgaben mit Betrag 0 sind nur mit Alpaka-Bezug erlaubt; die Kategorie ist bei ihnen und bei Einnahmen `NULL`, bei Ausgaben mit Betrag > 0 Pflicht.
- Die Alpaka-Detail-Seite projiziert ihre Ereignisse aus der `abrechnung`-Tabelle (`AlpakaIds` enthält die Id); der Assistent liest die `ereignisse`-Tabelle gleichfalls daraus.
- Der Kassenbuch-Editor hat je Ausgabe ein optionales Mehrfach-Alpaka-Feld und eine Notiz; Zeilen mit Alpaka-Bezug sind normale editierbare Buchungen.
- Migration über `infrastructure/scripts/migrate-events-to-abrechnung.sh` (idempotent, RowKey = SharedEventId), vor dem Deployment der neuen API.
