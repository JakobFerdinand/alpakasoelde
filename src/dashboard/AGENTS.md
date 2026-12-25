# Dashboard

- Use Svelte 5 and `@lucide/svelte`; the dashboard is a Vite-powered client-side SPA with no Astro or server-side rendering.
- Data comes from same-origin `/api/...` fetches resolved by the SWA's linked API, so a dashboard running on `pnpm dev` alone has no API.
- The `/*` route to `/index.html` in `staticwebapp.config.json` makes path-shaped dynamic routes impossible, so ids travel as query parameters, like `?id=` on `/alpakas/detail`.
- The dashboard-api answers every endpoint in camelCase (its `WorkerOptions.Serializer` in Program.cs), so consumers use the payload shapes in `src/utils` directly and add no dual-casing normalizers.
- Reuse the table utilities under Inline-Editor Tables in `src/styles/global.css` for the Abrechnung tables; the stacked-cards layout is opt-in through the `karten-tabelle` class on the table.
- Suggestion fields in the Abrechnung pages use `src/components/abrechnung/VorschlagsEingabe.svelte` instead of `<datalist>`, because native `<datalist>` popups never appear on the iPad. Suggestion lists must not contain duplicate texts: the list is keyed by text, and duplicate keys abort its rendering.
- `vite.config.ts` puts every `:hover` rule behind `(hover: hover)` (iOS keeps hover after a tap), so touch devices need their own `:active` or selected state.
- Call the API through `apiRequest` in `src/utils/api.ts`: a failed GET with an expired session sends the user to the login again.
- `public/sw.js` caches the shell for the installed homescreen app: after changing shell assets (HTML, CSS, fonts), bump its `VERSION`, or installed apps keep serving the old cache.
- Style every input, select and textarea with the shared `.feld` class (or inside `.form-field`/`.edit-zeile`) from `src/styles/global.css`, so fields look like the Kassenbuch entry sheet; add no per-component field styles.
