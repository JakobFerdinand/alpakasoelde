# Kassenbewegungen mit Person

## Entscheidung

Bareinlagen und Barentnahmen bleiben eigene Buchungsarten. Sie gehören nicht zu den betrieblichen Einnahmen und Ausgaben im Jahresabschluss. Im Monatsraster stehen alle vier Arten getrennt; die Kassenänderung berücksichtigt sie gemeinsam. Der Kassenbuchsaldo enthält weiterhin alle Bewegungen.

Kassenbewegungen verwenden das vorhandene Feld `Person`. Neue und geänderte Buchungen müssen serverseitig einer der beiden Personen „Marlene Diermair“ oder „Jakob Wegenschimmel“ zugeordnet sein. Das Dashboard bietet dafür eine feste Auswahl und eine eigene, nach Person gruppierte Ansicht für das gewählte Jahr.

## Altbestand

Alle bisherigen Kassenbewegungen stammen von Marlene Diermair. Eine fehlende oder leere Person wird deshalb in der API-Projektion und der Dashboard-Normalisierung als Marlene interpretiert. Ein vorhandener Name bleibt erhalten. Beim nächsten Speichern wird die Zuordnung mitgespeichert.

Die Lesewege ändern keine gespeicherten Datensätze. Damit bleibt auch der Assistent, der denselben Abrechnungs-Leseweg verwendet, frei von Schreibzugriffen; eine Datenmigration beim Abruf ist nicht nötig.
