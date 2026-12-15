# Beschreibung und Ausflugstipps der Alpaka-Wanderungen sind Markdown

Beschreibung und Ausflugstipps der Seite `alpaka-wanderungen` sind keine strukturierten Felder mehr, sondern je ein Markdown-Text (`beschreibung`, `ausflugstipps`), der im Seiteneditor mit einem WYSIWYG-Editor (Tiptap 3 mit dem offiziellen `@tiptap/markdown`) geschrieben wird und auf der Website über `marked` gerendert wird. Überschriften (`heading`, `tipHeading`), die Wanderungsdetails-Liste und der Buchungsbutton (`button`) bleiben eigene Felder. `produkte` und `wollverarbeitung` behalten ihre `paragraphs` und das Absatz-Textfeld; sie setzen keine der Markdown-Felder.

Bisher trug die Wanderungsseite `paragraphs` (eine Zeile pro Absatz) und strukturierte `tips` mit getrennten Feldern für Text vor und nach dem Link; Links mussten so einzeln über drei Felder geführt werden, und fette Teile oder Listen waren gar nicht möglich.

## Considered options

- **Auch die Ausflugstipps als strukturierte Link-Felder behalten** und nur die Beschreibung zum WYSIWYG machen: verworfen, weil die drei Felder pro Tipp die häufigste Änderung schwerfällig machen und ein Tipptext mit mehreren Links unmöglich war.
- **HTML statt Markdown speichern**: verworfen, weil Veranstaltungen schon Markdown als `Body` speichern (ein Format), und Markdown in Git diff- und lesbar bleibt.
- **Selbst gebauter `contenteditable`-Editor**: verworfen, weil Markdown-Roundtrip, Auswahl und Touch-Verhalten bei ProseMirror ausgereift sind; die Dashboard-Abhängigkeiten bleiben auf `@tiptap/core`, `@tiptap/starter-kit`, `@tiptap/markdown`, `@tiptap/pm` beschränkt.

## Consequences

- Die Markdown-Validierung steht in `Unterseite.Schreiben` neben der des Veranstaltungstexts: kein HTML (`<`), keine Bilder (`![`), keine Referenzlinks und nur `https://`-Links, denn die Website rendert den Text ungefiltert über `marked` (`set:html`).
- Alte Entwürfe und Verlauf-Einträge mit `paragraphs`/`tips` bleiben über die C#-Felder deserialisierbar; der Seiteneditor wandelt sie beim Öffnen der Wanderungsseite in die Markdown-Felder (`markdownUebernehmen` in `src/utils/seiten.ts`) und markiert sie als geändert. Die veröffentlichte JSON-Datei wurde im gleichen Zuge migriert.
- Markdown-Links öffnen auf der Website in einem neuen Tab (`target="_blank" rel="noopener noreferrer"`, markierte Renderer-Anpassung).
- Die Inhaltsvorschau des Seiteneditors rendert die Markdown-Felder ebenfalls über `marked`.
