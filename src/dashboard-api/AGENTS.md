# Dashboard API

- Endpoints are `AuthorizationLevel.Function` because SWA injects the key; `website-api` is the reverse, so keep each side as it is.
- Put each endpoint in one vertical slice under `features/<area>/` (`[Function]` class, `Command`/`Query`/`Result` records, store interface, `Handler`), with shared table entities in `shared/entities`.
- Every function writes answers through `WriteAsJsonAsync` with the camelCase `JsonSerialization.Options` (set as `WorkerOptions.Serializer` in Program.cs); problem-details names are pinned lowercase, and the assistant's SQLite columns come from AssistantTables, not from this policy.
- POST/PUT functions read the body through `JsonBodyReader.ReadAsync<T>` in `shared/`, and a request DTO shared by Add and Update lives once in the slice's `*Validierung.cs` with a `ToCommand()`.
- Partition keys: `alpakas` → `AlpakaPartition`, `gutscheine` → `GutscheinePartition`, `abrechnung` → `AbrechnungPartition`, `produkte` → `ProduktePartition`, `pushabos` → `PushPartition`.
- A Gutschein's RowKey is its Gutscheinnummer in `{year}{NN}` form; the server assigns it from the Kaufdatum year when left empty and rejects collisions with 'Die angegebene Gutscheinnummer existiert bereits.'
- Ereignisse sind Abrechnungs-Ausgaben mit Tierbezug: `AlpakaIds` (';'-getrennt) in der Abrechnung-Entity, Betrag 0 nur mit Tierbezug (see `docs/adr/0003-ereignisse-sind-abrechnungs-ausgaben.md`); die `events`-Tabelle und `/api/events` sind entfallen.
- `POST /api/abrechnung/kategorie-vorschlag` asks Microsoft-Decision-1.1 (`Decision*` settings), sends only Bezeichnungen and Kategorien, and answers null instead of failing.
- `GET /api/abrechnung` merges two sources; `g:` voucher data stays read-only, only its Barentnahme link is editable; `KassenVerknuepfungen.LeseAsync` filters the Gutschein anchors from money rows (ADR 0005). `?jahr=alle` skips the year filter.
- Wortlaut der Validierungsregeln des Dashboards steht nur in `features/abrechnung/buchungsregeln.json`, das das Dashboard ebenfalls importiert; kein Text doppelt schreiben.
- Die zwei Kassen-Personen stehen nur in der Tabelle `personen` (`IPersonenStore`, einmal per `PUT /api/personen` eingerichtet), nie im Code; Kassenbewegungen verlangen einen dieser Namen, Altbestand ohne Person gehört beim Lesen der ersten Person, ohne Schreibzugriff im Leseweg.
- Verknüpfte Einnahme/Barentnahme und Ausgabe/Bareinlage nur über `KassenVerknuepfungen` (Anlegen, Ändern, Löschen, Gutschein-Anker) atomisch mit ETags schreiben; fehlendes `KassenVerknuepfung` erhält die Verbindung, Lösen behält beide Buchungen (ADR 0005).
- Produkte have no delete endpoint: set `SortimentAus` instead, and reject duplicate names case-insensitively.
- The assistant talks to Azure OpenAI through `Microsoft.Agents.AI` and the `OpenAI` SDK; keep this stack to itself instead of unifying it with `website-api`'s `Azure.AI.OpenAI`.
- `features/assistant/` is read-only by construction and keeps conversation state in the browser as a serialised `AgentSession`, not in a table.
- The assistant must keep `ReasoningEffort.None` (`gpt-6-luna` rejects function tools with any other effort) and `MaxOutputTokens` 2000 (a reasoning model draws its reasoning from that budget).
- The assistant's privacy rule lives once in `features/assistant/AssistantTables.cs`: `GetMessages` is absent, `gutscheine` drops `VerkauftAn` and `abrechnung` drops `Person` and `PrivatPerson`; new columns need a privacy check because the disclosure covers only the classification of contact messages (spam, topic, urgency).
- The dashboard only stores subscriptions (`pushabos`) and queues test pushes (`test-push`); sending and the `Vapid*` private key stay in `jobs`, and a subscription accepts only the big vendors' push hosts, because the jobs app calls the endpoint itself.
