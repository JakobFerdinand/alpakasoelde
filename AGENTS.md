# AGENTS.md

Alpakasölde on Azure, all data in Table/Blob Storage. Map:

- `src/website`: public Astro site. `src/dashboard`: internal Svelte 5 + Vite SPA, no Astro.
- `src/website-api`, `src/dashboard-api`: .NET 10 isolated Azure Functions, one per frontend, linked as SWA API. `src/jobs`: background jobs. `src/*-tests`: their tests.
- `infrastructure/`: Bicep and scripts. `GLOSSARY.md`, `docs/adr/`, `docs/agents/`: domain terms, decisions, agent docs.
- Per-project rules: the `AGENTS.md` in `src/website`, `src/dashboard`, `src/website-api`, `src/dashboard-api` and `src/jobs`.

## Commands

- Frontends use `pnpm` only; ignore `package-lock.json` in `src/website` and `src/dashboard-api`.
- Website: `astro build` does not type-check, so errors surface only from `pnpm run check`. Dashboard: `pnpm run check` is `svelte-check`.
- Start a Functions host with `cd src/<api> && dotnet run`; `dotnet build` plus `func start` does not work for isolated workers.
- Run one test project with `dotnet test --project <csproj>`; the pinned Microsoft.Testing.Platform rejects a bare path.
- Exercise endpoints through each API's `requests.http` and extend it for new endpoints.
- Validate Bicep with `az bicep build --file infrastructure/main.bicep` (and `main-subscription.bicep`).

## Conventions

- Format only touched files with `pnpm exec prettier --write <paths>`; never `pnpm run format`, the tree is not fully formatted.
- C# indentation is mixed; match the file.
- Never renormalize API namespaces on one side: entities use `<api>_api.shared.entities`, slices use `<Api>Api.Features.X`.
- `local.settings.json` is committed with empty placeholders; never paste real secrets.
- Commits and PR titles: `<type>(<scope>): <subject>`, lowercase imperative, no trailing period; the PR title becomes the squash message.

## Traps

- Register every handler and store interface in the project's `Program.cs`, or it fails only at runtime.
- A new setting needs its name in `shared/EnvironmentVariables.cs`, a Key Vault secret (`_` as `-`) and an entry in the key arrays of `infrastructure/scripts/sync-swappsettings.sh`, which only adds and overwrites; delete a retired setting in Azure by hand.
- Alpaka image SAS URLs are signed with `AZURE_STORAGE_ACCOUNT_NAME`/`_KEY`; after a key rotation run `sync-swappsettings.sh`.
- `seed-keyvault.sh` overwrites vault secrets with the SWAs' current settings; run it only for the initial seed.
- Query `pageviews` with a `PartitionKey ge 'Pv|…' and le 'Pv|…'` range; the table also holds a `Cleanup`/`last` marker row.
- Declare a new table in `infrastructure/main.bicepparam` as well as in its store; a missing entry works at runtime but leaves the table out of the infrastructure.
- `main.bicep` adopts existing resources in `RG-Alpakasoelde` in place; `infra-deploy.yml` refuses a what-if with Delete or Replace, so reshape such a change.
- Never push to a Dependabot branch under the repo token: it bypasses the deploy workflows' `dependabot[bot]` guard.

## Maintaining

- Update the responsible file in the same change when a line here goes stale; keep this file under 60 lines and nested ones under 20.
- Project-specific rules go in that project's `AGENTS.md`, decisions with rationale in `docs/adr/`. Leave out what a tool enforces or an agent finds by reading code.
