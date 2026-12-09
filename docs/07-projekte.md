# Projekte

Ein Projekt sammelt mehrere Dateien zu einem komplexen Modell: Dateien beliebigen Typs in einer frei wählbaren Ordnerstruktur.

## Ansicht

Menüpunkt **Projekte**. Links ein Baum wie im Datei-Explorer (Projekte als Wurzeln, darunter ihre Ordner und ein Papierkorb), rechts der Inhalt des gewählten Ordners. Auf der Projektebene gibt es zusätzlich die **Projektdaten**: Name, Beschreibung, Notizen, Kategorie, Tags, Links und Titelbild.

## Funktionen

- Ordner anlegen, umbenennen, verschieben und löschen.
- Dateien jeder Art hochladen, auch ganze Ordner vom PC (die Struktur wird übernommen). Der Upload läuft wie in der Bibliothek im Hintergrund. Gleiche Namen werden nummeriert.
- Dateien umbenennen (Endung bleibt), verschieben, herunterladen.
- ZIP: ganzes Projekt, ein Ordner oder die Auswahl, mit Ordnerstruktur.
- Löschen legt in den Papierkorb (wiederherstellen, einzeln endgültig löschen, leeren). Der Papierkorb wird nicht automatisch geleert. Ein Projekt zu löschen ist endgültig und fragt vorher nach.
- Vorschau in den Karten: Bilder (png, jpg, gif, webp) und die erste Seite von PDFs, bis 30 MB; alles andere zeigt die Endung.
- Titelbild: Vorschaubild eines Modells oder eine Bilddatei (png, jpg, gif, webp) des Projekts.

## Verbindung zur Bibliothek

STL- und 3MF-Dateien eines Projekts erscheinen zusätzlich in der Bibliothek (mit Vorschau, Kategorie und Tags), und zwar in den Ansichten „Alle Dateien“, Kategorie und Tag, nicht in der Verzeichnisansicht. Sie werden nur im Projekt verschoben oder gelöscht; die Detailseite verweist auf das Projekt. Im Papierkorb ist das Modell nicht in der Bibliothek, beim Wiederherstellen kommt es zurück.

## Speicherort

`{Benutzer}/.projects/{Projekt}/{Datei-ID}{Endung}` im Bibliotheksverzeichnis. Namen und Ordner stehen nur in der Datenbank, daher sind Umbenennen und Verschieben reine Datenbankänderungen. Ungültige STL/3MF-Dateien werden als einfache Datei gespeichert (mit Hinweis). Eine Duplikaterkennung gibt es für Projekte nicht.
