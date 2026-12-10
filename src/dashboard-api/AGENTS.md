# Dashboard API

- Endpoints are `AuthorizationLevel.Function` because SWA injects the key; `website-api` is the reverse, so keep each side as it is.
- Put each endpoint in one vertical slice under `features/<area>/` (`[Function]` class, `Command`/`Query`/`Result` records, store interface, `Handler`), with shared table entities in `shared/entities`.
- POST/PUT functions read the body through `JsonBodyReader.ReadAsync<T>` in `shared/`, and a request DTO shared by Add and Update lives once in the slice's `*Validierung.cs` with a `ToCommand()`.
- Partition keys: `alpakas` → `AlpakaPartition`, `gutscheine` → `GutscheinePartition`, `events` → the AlpakaId, `abrechnung` → `AbrechnungPartition`, `produkte` → `ProduktePartition`.
- A Gutschein's RowKey is its Gutscheinnummer in `{year}{NN}` form; the server assigns it from the Kaufdatum year when left empty and rejects collisions with 'Die angegebene Gutscheinnummer existiert bereits.'
- An event covering several alpakas is N rows sharing a `SharedEventId`; write them together and group by it when reading.
- `GET /api/abrechnung` merges three sources; derived rows carry `g:`/`e:` ids and are read-only (see `docs/adr/0002-abrechnung-merges-three-sources.md`).
- Produkte have no delete endpoint: set `SortimentAus` instead, and reject duplicate names case-insensitively.
- The assistant talks to Azure OpenAI through `Microsoft.Agents.AI` and the `OpenAI` SDK; keep this stack to itself instead of unifying it with `website-api`'s `Azure.AI.OpenAI`.
- `features/assistant/` is read-only by construction and keeps conversation state in the browser as a serialised `AgentSession`, not in a table.
- The assistant must keep `ReasoningEffort.None` (`gpt-6-luna` rejects function tools with any other effort) and `MaxOutputTokens` 2000 (a reasoning model draws its reasoning from that budget).
- The assistant's privacy rule lives once in `features/assistant/AssistantTables.cs`: `GetMessages` is absent from the tool surface, `gutscheine` drops `VerkauftAn` and `abrechnung` drops `Person`, because the Datenschutzerklärung's Azure OpenAI disclosure covers spam classification only; a new table or column there needs a privacy check first.
