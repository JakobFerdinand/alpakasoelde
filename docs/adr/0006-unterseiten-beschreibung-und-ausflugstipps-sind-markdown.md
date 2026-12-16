# Fließtexte der Unterseiten und Veranstaltungen sind Markdown

Einleitung (`description`) und Beschreibung (`beschreibung`) von `alpaka-wanderungen`, `produkte` und `wollverarbeitung` werden mit demselben WYSIWYG-Editor (Tiptap 3 mit `@tiptap/markdown`) geschrieben und auf der Website über `marked` gerendert. Bei den Wanderungen stehen die Details als Liste (`- **Preis:** …`) in der Beschreibung, die Ausflugstipps (`ausflugstipps`) in einem eigenen Editor. Überschriften und Buchungsbutton bleiben eigene Felder.

Die Veranstaltungsbeschreibung (`body`) verwendet denselben Editor ohne Linkfunktion und bleibt der Markdown-Inhalt der Astro-Seite. Kurzbeschreibungen für Metadaten, Bildunterschriften der Galerie und Alternativtexte bleiben Klartext, Programmpunkte und Mitbringlisten bleiben strukturierte Einträge.

Bisher trug die Wanderungsseite `paragraphs` (eine Zeile pro Absatz), strukturierte `tips` mit getrennten Feldern für Text vor und nach dem Link und eine strukturierte `details`-Liste mit Label- und Textfeldern; Links mussten so einzeln über drei Felder geführt werden, und fette Teile, Listen oder neue Absätze waren zwischen den Feldern gar nicht möglich.

## Considered options

- **Auch die Ausflugstipps als strukturierte Link-Felder behalten** und nur die Beschreibung zum WYSIWYG machen: verworfen, weil die drei Felder pro Tipp die häufigste Änderung schwerfällig machen und ein Tipptext mit mehreren Links unmöglich war.
- **HTML statt Markdown speichern**: verworfen, weil Veranstaltungen schon Markdown als `Body` speichern (ein Format), und Markdown in Git diff- und lesbar bleibt.
- **Selbst gebauter `contenteditable`-Editor**: verworfen, weil Markdown-Roundtrip, Auswahl und Touch-Verhalten bei ProseMirror ausgereift sind; die Dashboard-Abhängigkeiten bleiben auf `@tiptap/core`, `@tiptap/starter-kit`, `@tiptap/markdown`, `@tiptap/pm` beschränkt.

## Consequences

- `WebMarkdown.Pruefe` verbietet HTML (Tag-Anfänge wie `<b`, `</`, `<!` oder `<?`), Bilder und Referenzlinks. Ein einzelnes `<` im Text (`< 5 kg`) ist erlaubt. Veranstaltungstexte erlauben keine Links, Unterseiten nur `https://`-Links. Das gilt auch für automatische GFM-Links: `http://…` und `www.…` ohne HTTPS sind unzulässig. Website und Vorschau rendern mit `marked` nur HTTPS-Ziele als Links und geben HTML als Text aus. Die Wanderungsdetails sind Teil des Beschreibungs-Markdowns; das C#-Feld `Details` bleibt nur für alte Entwürfe deserialisierbar.
- Alte Entwürfe und Verlauf-Einträge mit `paragraphs`, `details`/`tips` bleiben über die C#-Felder deserialisierbar; der Seiteneditor wandelt sie beim Öffnen in die Markdown-Felder (`markdownUebernehmen` in `src/utils/seiten.ts`) und markiert sie als geändert. Die drei veröffentlichten JSON-Dateien wurden im gleichen Zuge migriert.
- Markdown-Links öffnen auf der Website in einem neuen Tab (`target="_blank" rel="noopener noreferrer"`, markierte Renderer-Anpassung).
- Die Inhaltsvorschau des Seiteneditors rendert die Markdown-Felder ebenfalls über `marked`.
