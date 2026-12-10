# Abrechnung merges three sources into one list

> **Superseded by [ADR 0003](0003-ereignisse-sind-abrechnungs-ausgaben.md):** Ereignisse sind eigene Abrechnungs-Ausgaben mit Tierbezug; der Merge reduziert sich auf zwei Quellen. Der folgende Stand beschreibt die frühere Lösung.

`GET /api/abrechnung?jahr=` (handler in `src/dashboard-api/features/abrechnung/GetAbrechnung.cs`) merges three sources into one Ein/Ausgaben list: own book entries from the `abrechnung` table, sold vouchers (Gutscheine) as Einnahmen at their Kaufdatum, and alpaka events with `Cost` as Ausgaben, deduplicated by `SharedEventId`.

## Considered options

- **Only own book entries**: rejected, because the Abrechnung should show the year's complete Ein/Ausgaben without copying vouchers and events into it.
- **Copying vouchers and events into the `abrechnung` table**: rejected, because the copies would drift from their sources.

## Consequences

- Only rows from the `abrechnung` table accept POST/PUT/DELETE; derived rows are read-only and carry ids prefixed `g:` (Gutschein) or `e:` (event) so they cannot be mistaken for editable entries.
- `GET /api/abrechnung/jahre` lists the years that have data in any source and drives the Abrechnung page's year selector.
- The assistant's `abrechnung` table reads through the same handler, without the buyer column, like `gutscheine` without `VerkauftAn`.
