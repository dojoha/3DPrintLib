# Phase 1.3: Verzeichnis-Import

Vorhandene Sammlungen werden **an ihrem Platz referenziert**. Es wird nichts kopiert, verschoben oder verändert.

## Einrichten
1. In `.env` bei `IMPORT_HOST_PATH` das Verzeichnis auf dem Docker-Host angeben, dann `docker compose up -d`.
   Es muss für UID 1654 lesbar sein.
2. Als Admin unter **Benutzer** bei jedem Konto (auch dem eigenen) das Modell-Verzeichnis ankreuzen.
3. Unter **Import** im Ordnerbaum den Ordner anklicken, der importiert werden soll (samt Unterordnern; die Unterordner werden beim Aufklappen geladen), **Vorschau** prüfen, dann **Importieren**. Ohne Auswahl wird das ganze Modell-Verzeichnis durchsucht.

Mehrere Modell-Verzeichnisse: je ein Volume in `docker-compose.yml` ergänzen und in `IMPORT_ROOTS` eintragen, z. B.
`default=/import/default;nas=/import/nas`. Die Verzeichnisse dürfen sich nicht überlappen. Der Name vor dem `=` (hier `default`) ist frei wählbar; er wird in der Oberfläche angezeigt und bei jeder importierten Datei gespeichert.

## Verhalten
- Die Vorschau ist derselbe Lauf ohne Speichern.
- Bekannte Pfade werden übersprungen. Gleicher Inhalt unter anderem Pfad ist ein Duplikat: nicht importiert
  (Standard) oder importiert mit dem Tag `Duplikat`.
- Dateien, die im Dateisystem gelöscht wurden, werden beim nächsten Import (auch beim Rescan) aus der Bibliothek entfernt, nur für den importierten Ordner. Gefragt wird das Dateisystem selbst: Was nur ein Filter dieses Laufs überspringt, bleibt. Findet der Lauf im Ordner gar keine Datei, wird nichts entfernt (Schutz vor einem nicht verbundenen NAS) und ein Hinweis angezeigt. Die Vorschau zeigt, was entfernt würde. Notizen, Tags und Kategorien der Einträge gehen dabei verloren.
- Ein Fehler bei einer Datei bricht den Lauf nicht ab; der Grund steht in der Liste und im Log.
- Je Benutzer läuft höchstens ein Import; alle Läufe werden nacheinander abgearbeitet.
- Symbolischen Links wird nur auf Wunsch gefolgt, und nur wenn das Ziel im selben Modell-Verzeichnis liegt.
  Referenziert wird dann der Pfad des Ziels.
- Es werden mehrere Dateien gleichzeitig gelesen und analysiert (`IMPORT_PARALLELISM`), gespeichert wird
  nacheinander. Dateien werden nur einmal vom Laufwerk geholt, soweit der Arbeitsspeicher reicht.
- Rescan je Verzeichnis ist zuschaltbar (Standard: aus), Intervall `IMPORT_RESCAN_MINUTES` (Standard 60).
- Thumbnails erzeugt der Browser, sobald die Dateien in der Bibliothek angezeigt werden.

## Annahmen und Grenzen
- Der Fortschritt wird per Polling abgefragt. Läufe liegen nur im Speicher und gehen beim Neustart verloren;
  ein erneuter Import überspringt das bereits Importierte.
- Je Lauf werden höchstens 2000 Dateien einzeln aufgelistet, gezählt werden alle.
- Auch für den Import gilt die Größengrenze `MAX_UPLOAD_MB`.
- Entfernt man nur den Eintrag einer importierten Datei, holt ein späterer Rescan sie wieder.
- Entzieht der Admin die Freigabe, bleiben bereits importierte Einträge samt Download erhalten. Neue Importe,
  Rescans und Verschieben sind dann gesperrt.
- Geänderte oder verschwundene Dateien erkennt erst der Prüfzyklus (nächste Phase).
