# Website

- Astro only: never introduce React, Vue or Svelte, keep `<script>` blocks rare, and prefer CSS (`:has`, form-control toggles) for UI state.
- The JSON-LD in `src/components/Head.astro` must keep `is:inline set:html={JSON.stringify(...)}`; anything else escapes the payload into invalid structured data.
- Read the farm's address, contact details, coordinates and services from `src/data/farm.ts`, never hardcode them.
- A route that must stay out of search results goes into the `notIndexable` set in `astro.config.mjs`; a new page needs no manual sitemap entry.
- Every "is a Veranstaltung upcoming" decision goes through `isUpcoming` in `src/data/veranstaltung.ts`; see `GLOSSARY.md` and `docs/adr/0001-veranstaltungen-are-build-time-content-expired-client-side.md`.
- The pageview beacon in `src/layouts/Layout.astro` fires only on `alpakasoelde.at` and `www.alpakasoelde.at`, so analytics cannot be exercised locally or on a PR preview.
- The contact form in `src/components/Contact.astro` posts urlencoded to `/api/send-message` and follows the 303, and it must keep working with JS disabled, so the endpoint may not become a JSON 200.
