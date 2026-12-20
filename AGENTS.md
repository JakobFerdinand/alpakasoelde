# AGENTS.md

Alpakasölde: a public Astro site and an internal Astro+Svelte dashboard, each with its own .NET 10 isolated Azure Functions API in an Azure Static Web App, plus the queue-triggered `src/message-worker`, all data in Azure Table/Blob Storage.

## Commands

- Astro projects (`src/website`, `src/dashboard`) use `pnpm` only; ignore the stale `package-lock.json` in both.
- Run `pnpm dev`, `pnpm run check` and `pnpm run build` per Astro project; `build` is plain `astro build`, so errors surface only from `pnpm run check`.
- In `src/dashboard`, run `pnpm run check:svelte` after touching `.svelte`, because CI does not.
- Start a Functions host with `cd src/<api> && dotnet run`; `dotnet build` plus `func start` does not work for isolated-worker projects.
- `dotnet build alpakasoelde.slnx` builds the solution; target one test project with `dotnet test --project <csproj>`, because the pinned Microsoft.Testing.Platform runner rejects a bare path.
- `pnpm test` runs Vitest in both Astro projects; `pnpm run test:e2e` runs Playwright in `src/website`.
- Exercise API endpoints by hand through each project's `requests.http`, and extend it when adding an endpoint.
- Validate the Bicep with `az bicep build --file infrastructure/main.bicep` (likewise `main-subscription.bicep`); see `README.md` for the `what-if` preview.

## Conventions

- Format only what you touched with `pnpm exec prettier --write <paths>`; never `pnpm run format`, because the tree is not fully formatted and CI does not check it.
- C# indentation is mixed, so match the file you are editing.
- Never renormalize API namespaces on one side alone: entities use `<api>_api.shared.entities`, slices use `<Api>Api.Features.X`.
- Both `local.settings.json` files are committed with empty placeholder values; never paste real connection strings or keys into them.
- Commits and PR titles follow `<type>(<scope>): <subject>` with a lowercase imperative subject, no trailing period and an area scope; the PR title becomes the squash-merge message.

## Traps

- Register every handler and store interface in the project's `Program.cs`, otherwise the function fails to resolve only at runtime.
- A new setting needs its name in `shared/EnvironmentVariables.cs`, a Key Vault secret (`_` written as `-`) and an entry in the key arrays of `infrastructure/scripts/sync-swappsettings.sh`, which replaces the whole settings list and silently drops anything missing.
- Alpaka images are served as SAS URLs signed with `AZURE_STORAGE_ACCOUNT_NAME`/`AZURE_STORAGE_ACCOUNT_KEY`, so a storage-key rotation must be followed by `sync-swappsettings.sh`.
- `seed-keyvault.sh` overwrites vault secrets with the SWAs' current settings, so run it only for the initial seed.
- Always query `pageviews` with a `PartitionKey ge 'Pv|…' and le 'Pv|…'` range, because the table also holds a `Cleanup`/`last` marker row.
- Declare a new table in `infrastructure/main.bicepparam` as well as in its store: stores call `CreateIfNotExistsAsync`, so a missing entry works at runtime but keeps the table out of the infrastructure.
- `main.bicep` adopts every existing resource in `RG-Alpakasoelde` in place, with secrets in Key Vault `kv-alpakasoelde`; `infra-deploy.yml` refuses a what-if with Delete or Replace, so reshape such a change.
- Never push to a Dependabot branch under the repo token: `github.actor` becomes you and the deploy workflows' `dependabot[bot]` guard is bypassed; let Dependabot rebase or merge.

## Project rules

- `src/website/AGENTS.md`: Astro-only, JSON-LD, contact form, analytics.
- `src/dashboard/AGENTS.md`: icons, API access, casing, table CSS, suggestion fields.
- `src/website-api/AGENTS.md`, `src/dashboard-api/AGENTS.md` and `src/message-worker/AGENTS.md`: slices, partition keys, Abrechnung, assistant, queues, push.

## Further docs

- `GLOSSARY.md`, `docs/adr/` and `docs/agents/` hold the domain terms, decisions and agent docs.

## Maintaining these files

- When a change invalidates a line here or teaches a costly lesson, update the responsible file in the same change set.
- Keep this file under 60 lines and 650 words, and each nested file under 20 lines; when adding a line, remove one.
- Put a rule that applies to one project into that project's `AGENTS.md`, and a decision with a rationale into `docs/adr/`.
- Keep out anything a tool enforces or an agent can discover by reading the file a bullet points to; one sentence per bullet, current state only, no history.
