# Glossary

- **Veranstaltung** — a dated one-off event on the farm (e.g. Alpaka Yoga), announced on the homepage and written as one markdown file in the website's content folder (see #536). Not a Dashboard event, which is a per-alpaka log entry.
- **Ereignis** — an Abrechnungs-Ausgabe with Tierbezug: an `abrechnung` row whose `AlpakaIds` is filled, with cost (Tierarzt) or with Betrag 0 (Nägel schneiden); see `docs/adr/0003-ereignisse-sind-abrechnungs-ausgaben.md`.
- **Bevorstehend (upcoming)** — a Veranstaltung whose `end` (or, without `end`, the end of its start day in Europe/Vienna) is still in the future. Only upcoming ones appear on the homepage.
- **Vergangen (past)** — an ended Veranstaltung; its page stays online with a notice and `noindex`, and it is left out of the sitemap.
