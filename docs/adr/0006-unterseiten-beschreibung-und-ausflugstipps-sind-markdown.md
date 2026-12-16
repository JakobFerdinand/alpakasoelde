# Beschreibung und Ausflugstipps der Alpaka-Wanderungen sind Markdown

Beschreibung und Ausflugstipps der Seite `alpaka-wanderungen` sind keine strukturierten Felder mehr, sondern je ein Markdown-Text (`beschreibung`, `ausflugstipps`), der im Seiteneditor mit einem WYSIWYG-Editor (Tiptap 3 mit dem offiziellen `@tiptap/markdown`) geschrieben wird und auf der Website über `marked` gerendert wird. In der Beschreibung stehen auch die Wanderungsdetails als Liste (`- **Preis:** …`); der ganze Block ist ein einziger Editor, in dem sich neue Absätze frei einfügen lassen. Überschriften (`heading`, `tipHeading`) und der Buchungsbutton (`button`) bleiben eigene Felder. `produkte` und `wollverarbeitung` behalten ihre `paragraphs` und das Absatz-Textfeld; sie setzen keine der Markdown-Felder.

Bisher trug die Wanderungsseite `paragraphs` (eine Zeile pro Absatz), strukturierte `tips` mit getrennten Feldern für Text vor und nach dem Link und eine strukturierte `details`-Liste mit Label- und Textfeldern; Links mussten so einzeln über drei Felder geführt werden, und fette Teile, Listen oder neue Absätze waren zwischen den Feldern gar nicht möglich.

## Considered options

- **Auch die Ausflugstipps als strukturierte Link-Felder behalten** und nur die Beschreibung zum WYSIWYG machen: verworfen, weil die drei Felder pro Tipp die häufigste Änderung schwerfällig machen und ein Tipptext mit mehreren Links unmöglich war.
- **HTML statt Markdown speichern**: verworfen, weil Veranstaltungen schon Markdown als `Body` speichern (ein Format), und Markdown in Git diff- und lesbar bleibt.
- **Selbst gebauter `contenteditable`-Editor**: verworfen, weil Markdown-Roundtrip, Auswahl und Touch-Verhalten bei ProseMirror ausgereift sind; die Dashboard-Abhängigkeiten bleiben auf `@tiptap/core`, `@tiptap/starter-kit`, `@tiptap/markdown`, `@tiptap/pm` beschränkt.

## Consequences

- `WebMarkdown.Pruefe` verbietet HTML (Tag-Anfänge wie `<b`, `</`, `<!` oder `<?`), Bilder und Referenzlinks. Ein einzelnes `<` im Text (`< 5 kg`) ist erlaubt. Veranstaltungstexte erlauben keine Links, Unterseiten nur `https://`-Links. Das gilt auch für automatische GFM-Links: `http://…` und `www.…` ohne HTTPS sind unzulässig. Website und Vorschau rendern mit `marked` nur HTTPS-Ziele als Links und geben HTML als Text aus. Die Wanderungsdetails sind Teil des Beschreibungs-Markdowns; das C#-Feld `Details` bleibt nur für alte Entwürfe deserialisierbar.
- Alte Entwürfe und Verlauf-Einträge mit `paragraphs`, `details`/`tips` bleiben über die C#-Felder deserialisierbar; der Seiteneditor wandelt sie beim Öffnen der Wanderungsseite in die Markdown-Felder (`markdownUebernehmen` in `src/utils/seiten.ts`) und markiert sie als geändert. Die veröffentlichte JSON-Datei wurde im gleichen Zuge migriert.
- Markdown-Links öffnen auf der Website in einem neuen Tab (`target="_blank" rel="noopener noreferrer"`, markierte Renderer-Anpassung).
- Die Inhaltsvorschau des Seiteneditors rendert die Markdown-Felder ebenfalls über `marked`.
