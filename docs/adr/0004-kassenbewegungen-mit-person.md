# Kassenbewegungen mit Person

## Entscheidung

Bareinlagen und Barentnahmen bleiben eigene Buchungsarten. Sie gehören nicht zu den betrieblichen Einnahmen und Ausgaben im Jahresabschluss. Im Monatsraster stehen alle vier Arten getrennt; die Kassenänderung berücksichtigt sie gemeinsam. Der Kassenbuchsaldo enthält weiterhin alle Bewegungen.

Kassenbewegungen verwenden das vorhandene Feld `Person`. Neue und geänderte Buchungen müssen serverseitig einer der beiden Personen der Tabelle `personen` zugeordnet sein; die Namen stehen nirgends im Code. Das Dashboard bietet dafür eine feste Auswahl und eine eigene, nach Person gruppierte Ansicht.

## Rückzahlungsrechnung

Der Tab Kassenbewegungen berechnet jahresübergreifend den Bestand nach vollständiger Rückzahlung der noch offenen Einlagen. Die gemeinsame Datenquelle ist `/api/abrechnung?jahr=alle`; Jahresabschluss, Kassenbuch und Monatsraster filtern diese Daten weiterhin auf das gewählte Jahr. Änderungen, Löschungen und neue Gutscheine aktualisieren dieselbe vollständige Liste.

Stichtag ist das Ende des gewählten Jahres, höchstens das heutige Datum in Europe/Vienna. Es zählen alle als bezahlt markierten Buchungen bis einschließlich dieses Tages. Das Modell hat keinen separaten Anfangsbestand und kein Zahlungsdatum; der Bestand beginnt ausdrücklich mit 0 € vor der ersten erfassten Buchung und verwendet das Buchungsdatum sowie den aktuellen Bezahlt-Status. Die Anzeige ist deshalb eine Rechnung aus den erfassten Daten, kein abgeglichener Bankkontostand und keine historische Zahlungshistorie.

Je Person sind offene Einlagen `max(Einlagen − Entnahmen, 0)`. Bereits erfolgte Barentnahmen gelten als Rückzahlungen. Überentnahmen werden separat angezeigt und kürzen keine Einlagen der anderen Person. Vom rechnerischen Bestand wird die Summe der offenen Einlagen abgezogen; ein negatives Ergebnis zeigt den Fehlbetrag. Geldbeträge werden für diese Rechnung in Cent verrechnet. Die Buchungen bleiben unverändert.

## Altbestand

Alle bisherigen Kassenbewegungen stammen von der ersten Person. Eine fehlende oder leere Person wird deshalb in der API-Projektion und der Dashboard-Normalisierung als erste Person interpretiert. Ein vorhandener Name bleibt erhalten. Beim nächsten Speichern wird die Zuordnung mitgespeichert.

Die Lesewege ändern keine gespeicherten Datensätze. Damit bleibt auch der Assistent, der denselben Abrechnungs-Leseweg verwendet, frei von Schreibzugriffen; eine Datenmigration beim Abruf ist nicht nötig.
