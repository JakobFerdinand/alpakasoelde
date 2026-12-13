# Verknüpfte Kassenbewegungen

Einer bezahlten Einnahme kann eine Barentnahme, einer Ausgabe eine Bareinlage zugeordnet werden. Beide Buchungen haben denselben Betrag und eine feste Privatperson (Marlene Diermair oder Jakob Wegenschimmel). Der Käufer einer Einnahme bleibt im getrennten Feld `Person`. Die Rückzahlungsrechnung zählt unverändert die Kassenbewegungen, nicht zusätzlich die Verknüpfung.

Neue und bestehende Einnahmen/Ausgaben können eine neue Kassenbewegung erzeugen oder eine freie vorhandene mit gleichem Betrag und derselben Person verwenden, auch aus anderen Jahren. Es erfolgt keine automatische Zuordnung aufgrund gleicher Beträge. `GegenbuchungId` wird auf beiden Buchungen gespeichert, `PrivatPerson` auf der Einnahme/Ausgabe. Das Speichern beider Seiten erfolgt in einer Azure-Table-Transaktion mit ETag-Prüfung; parallele Zuordnungen oder Teilschreibvorgänge sind damit ausgeschlossen.

`KassenVerknuepfung` ist eine optionale Ergänzung des bestehenden POST/PUT-Vertrags. Ohne dieses Objekt bleibt eine bestehende Zuordnung erhalten. Mit `person` und optional `buchungId` wird eine Verbindung angelegt oder geändert; ohne Id entsteht eine neue Gegenbuchung. `loesen: true` entfernt ausschließlich die Verbindung und lässt beide Geldbuchungen bestehen. Eine andere Gegenbuchung kann danach zugeordnet werden.

Betrag und Privatperson werden über die Einnahme/Ausgabe gemeinsam angepasst. Direkte Änderungen dieser Felder an der verknüpften Kassenbewegung werden abgelehnt. Bezeichnungen, Notizen und Buchungsdaten bleiben unabhängig; neue Gegenbuchungen erhalten zunächst das Datum der Einnahme/Ausgabe. Unbezahlte Einnahmen und Beträge von 0 können nicht verknüpft werden.

Verknüpfte Buchungen können nur mit dem ausdrücklich benannten gemeinsamen Löschvorgang (`DELETE …?mitGegenbuchung=true`) entfernt werden. Ohne dieses Kennzeichen lehnt der Server das Löschen ab. Nach Lösen der Verbindung ist ein einzelnes Löschen wieder möglich. Das Dashboard lädt nach Änderungen an einem Paar die vollständige Liste neu; fehlgeschlagenes Nachladen zeigt einen Fehler statt unvollständiger Salden.

Der Assistent erhält weiterhin nur seine explizite Projektion ohne Personenfelder. `PrivatPerson` und die Zuordnung werden nicht in seine Werkzeuge oder SQL-Tabellen aufgenommen.
