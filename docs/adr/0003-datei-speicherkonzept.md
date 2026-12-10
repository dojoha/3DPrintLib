# ADR 0003: Datei-Speicherkonzept

- Status: angenommen
- Datum: 2026-12-07

## Kontext
Dateien liegen im Dateisystem, nicht in der Datenbank. Der Verzeichnis-Import lässt Dateien an ihrem Ort,
also auch außerhalb des Bibliotheksverzeichnisses. Benutzer sehen nur eigene Daten.

## Entscheidung

### Speicherwurzeln
Ein Dateiverweis besteht aus **Wurzelschlüssel + relativem Pfad** (Trenner `/`), nie aus einem absoluten Pfad.

- `library`: das Modell-Verzeichnis (`LIBRARY_PATH`), immer beschreibbar, für alle Benutzer dasselbe. Uploads, Projektdateien (versteckter Ordner `.projects`) und die vorhandene Sammlung liegen dort.
- Weitere, nur lesbare Modell-Verzeichnisse (Import-Wurzeln) aus `IMPORT_ROOTS`, Format `name=/pfad[:rw];name2=/pfad2`. Der Name ist der Wurzelschlüssel
  und bleibt stabil, auch wenn sich der Pfad ändert.

Das präzisiert die Vorgabe "relativer Pfad innerhalb des Bibliotheksverzeichnisses" für importierte Dateien.

### Trennung der Benutzer
- Das Modell-Verzeichnis teilen alle Benutzer. Die Trennung geschieht nur über die Datenbank: Jeder Eintrag gehört einem Benutzer, die Bibliothek zeigt nur eigene. Löschen, Verschieben und Umbenennen wirken direkt auf die Datei und damit auch auf Einträge anderer Benutzer (Änderung vom 2026-12, früher `LIBRARY_PATH/<Benutzer-ID>/`).
- Weitere Modell-Verzeichnisse gibt der Admin je Benutzer frei.
- Wurzeln, Bibliothek und Thumbnail-Cache dürfen sich nicht überlappen; sonst startet die Anwendung nicht.

### Schreibzugriff
Modell-Verzeichnisse sind standardmäßig nur lesbar. `:rw` erlaubt das Verschieben innerhalb der Wurzel.
In Docker muss dann zusätzlich das Volume beschreibbar eingebunden sein.

### Pfadprüfung
Jeder Pfad wird kanonisiert und muss innerhalb seiner Wurzel liegen. Symbolische Links werden standardmäßig
nicht verfolgt. Clients erhalten nur IDs und relative Pfade, nie absolute Serverpfade.

### Integrität und Vorschaubilder
SHA-256 je Datei für Änderungs- und Duplikaterkennung (Duplikate je Benutzer).
Thumbnails liegen als PNG in einem eigenen Verzeichnis (`THUMBNAIL_PATH`).

## Folgen
Erhalten zwei Benutzer dasselbe Modell-Verzeichnis, führt jeder eigene Verweise. Verschiebt einer eine Datei
in einer `:rw`-Wurzel, ist der Verweis des anderen "Nicht gefunden", bis er neu verknüpft wird.
