# Dashboard

Das Dashboard ist eine clientseitige Single-Page-App auf Basis von Svelte 5 und Vite.

## Entwicklung

Im Verzeichnis `src/dashboard`: `pnpm install`, `pnpm dev`, `pnpm check`, `pnpm test`, `pnpm build` und `pnpm preview`.

## Routing und Deployment

`src/App.svelte` enthält das History-API-Routing. Bestehende Pfade bleiben erhalten; die Alpaka-ID wird weiterhin als Query-Parameter auf `/alpakas/detail?id=` übergeben. Azure Static Web Apps liefert für geschützte Dashboard-Pfade die `index.html` aus. Separate Build-Einstiegspunkte `403.html` und `404.html` bedienen die vorhandenen Response-Overrides.

Das Dashboard rendert vollständig im Browser. API-Aufrufe bleiben same-origin unter `/api`; Authentifizierung erfolgt weiterhin über Azure Static Web Apps. Der Service Worker cached die App-Shell für die installierte Homescreen-App.
