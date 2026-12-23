# Phase 1.2: Bibliothek

## Verhalten

- Upload von STL, 3MF, G-Code und OpenSCAD (`.scad`), einzeln oder als ganzer Ordner. Ablage direkt im Modell-Verzeichnis (`LIBRARY_PATH`, in Docker `LIBRARY_HOST_PATH`) im gewählten Ordner. Alle Benutzer teilen dieses Verzeichnis; wessen Dateien in der Bibliothek erscheinen, entscheidet nur die Benutzerverwaltung.
- **Drag-and-Drop:** Dateien und Ordner lassen sich auf jeder Seite auf das Browserfenster ziehen. Sie werden in das **Stammverzeichnis** der Bibliothek hochgeladen; bei Ordnern bleibt die Unterordner-Struktur erhalten (`Figuren/Klein` landet in `Figuren/Klein`). Es werden nur STL, 3MF, G-Code und OpenSCAD übernommen, die Zahl der übersprungenen Dateien wird gemeldet. Ein anderes Ziel wählst du über den Dialog „Hochladen“.
- Der Fortschritt steht unter dem Menü („x von y“, in Prozent) und läuft im Hintergrund weiter, auch beim Seitenwechsel. Duplikate und Fehler erscheinen unter „Details“; Duplikate lassen sich dort trotzdem speichern.
- **Archive (zip, rar, 7z)** lassen sich wie Dateien hochladen, im Dialog oder per Drag-and-Drop. Das Archiv wird so schnell wie möglich zum Server übertragen und dort im Hintergrund entpackt; der Fortschritt steht unter dem Menü, und du kannst weiterarbeiten. Jedes Archiv bekommt einen **eigenen Ordner** mit dem Namen des Archivs (`Figuren.zip` → `Figuren/`, bei einem zweiten Archiv gleichen Namens `Figuren (2)/`). Enthält ein Archiv einen einzigen Ordner mit allem, wird dieser nicht doppelt angelegt.
  - Enthält das Archiv **nur STL, 3MF, G-Code und OpenSCAD**, landen sie mit ihrer Ordnerstruktur in diesem Ordner der Bibliothek. Jede Datei durchläuft die normale Prüfung (Format, Duplikat, Vorschaubild); Duplikate werden übersprungen und gemeldet.
  - Enthält es **auch andere Dateien**, entsteht stattdessen ein **Projekt** mit dem Namen des Archivs, das alle Dateien samt Ordnerstruktur erhält (siehe [07-projekte.md](07-projekte.md)). Die Modelle darin erscheinen in der Bibliothek als Modelle des Projekts.
  - Betriebssystem-Reste (`__MACOSX`, `.DS_Store`, `Thumbs.db`) werden ignoriert. Passwortgeschützte, mehrteilige und beschädigte Archive werden mit einer Meldung abgelehnt. Pfade, die aus dem Zielordner herausführen (`../`), werden nicht entpackt.
  - Grenzen: Archivgröße `MAX_ARCHIVE_MB` (Standard 2048), je Datei `MAX_UPLOAD_MB`, höchstens 20 000 Dateien und 20 GB entpackt. Läuft die Anwendung während des Entpackens neu an, geht das Archiv verloren und muss erneut hochgeladen werden.
- Vorhandene Dateien werden **nie überschrieben**; gleiche Namen erhalten einen Zusatz wie `teil (2).stl`.
- Hat eine Datei denselben Inhalt (SHA-256) wie eine vorhandene, wird sie nur auf Wunsch gespeichert.
- Beschädigte Dateien werden abgelehnt und nicht gespeichert.
- "Eintrag entfernen" lässt die Datei liegen. "Eintrag und Datei löschen" löscht sie im Modell-Verzeichnis, auch wenn ein anderer Benutzer einen Eintrag darauf hat (dessen Eintrag zeigt dann „Fehlt“). Verschieben und Umbenennen geschehen ebenfalls im Verzeichnis selbst.
- Wird ein Benutzer gelöscht, verschwinden seine Einträge und Thumbnails. **Seine Dateien bleiben auf der Platte.**

## Markierungen, Druckverlauf und Fotos

Auf der Seite eines Modells (Reiter **Modell**) stehen drei Markierungen, die sofort gespeichert werden:

- **Stand:** Idee, Getestet, Bewährt oder Verworfen.
- **Favorit.**
- **Merkliste:** Modelle, die du noch drucken willst.

Der Reiter **Verlauf und Fotos** zeigt:

- den **Druckverlauf**: Drucke, die du mit „Vermerken“ einträgst (hat geklappt oder Fehldruck, Datum, Notiz). Sie buchen kein Filament. Ein Eintrag lässt sich löschen. Gezählt werden nur gelungene Drucke; Fehldrucke stehen daneben.
- die **Fotos vom Druck**: bis zu 12 je Modell. Bilder werden im Browser auf höchstens 1280 Pixel verkleinert und als JPEG in der **Datenbank** gespeichert, sind also in der automatischen Sicherung enthalten (siehe [09-installation.md](09-installation.md)). Ein Klick öffnet das Foto groß.

In der Liste zeigt jede Kachel Favorit, Merkliste, Stand, Zahl der Drucke und Fotos. Die Filter **Stand**, **Favoriten**, **Merkliste** und **Noch nie gedruckt** grenzen die Liste ein und lassen sich mit Suche, Kategorie und Tags kombinieren.

Der Verlauf gehört zum Eintrag des Modells. Wird der Eintrag entfernt, verschwinden Fotos und Markierungen mit.

## Angaben aus G-Code

Beim Einlesen werden nur Anfang und Ende der Datei gelesen (dort schreiben OrcaSlicer, Bambu Studio, PrusaSlicer und Cura ihre Werte hin), große Dateien bleiben also schnell. Übernommen werden, soweit vorhanden: Slicer, **Druckzeit**, **Filamentverbrauch** (Summe aller Filamente), Schichtzahl, Höhe sowie die Druckeinstellungen (Schichthöhe, Füllung, Stützen, Düse, Wandlinien, **Material**, Drucker). Was die Datei nicht angibt, bleibt leer. Die Druckzeit eines geslicten 3MF wird ebenfalls übernommen.

Auf der Seite eines Modells zeigt „Passende Dateien im Ordner“ andere Dateien mit gleichem Namen, etwa `halter.stl` zu `halter.gcode`. Dadurch findet man zu einem Modell seine fertigen G-Codes und umgekehrt.

## Suche und Filter

Die Suche findet Treffer in Name, Beschreibung, Notizen, Tags und im **Ordnerpfad**. Zusätzlich lässt sich filtern nach **Material** (Teiltreffer, etwa „PETG“), **maximaler Druckzeit** in Stunden und nach dem **Druckbett**: Sind X, Y und Z (mm) angegeben, bleiben nur Modelle mit bekannten Maßen, die darauf passen (auch um 90° gedreht). Dateien ohne Maße oder ohne Druckzeit fallen bei dem jeweiligen Filter heraus. Suche, Kategorie, Tag und Dateityp stehen immer sichtbar; alle anderen Filter (Status, Stand, Material, Druckzeit, Druckbett, Favoriten, Merkliste, Noch nie gedruckt, Unterordner einbeziehen) liegen im ausklappbaren Bereich „Weitere Filter“, der die Zahl der aktiven Filter zeigt und bei aktivem Filter offen bleibt. Alle Filter lassen sich kombinieren; der Stand der Filter steht in der Adresse und ist so als Lesezeichen speicherbar.

## Quelle und Lizenz

Im Reiter **Bearbeiten** lassen sich je Modell **Urheber**, **Quelle** (Adresse, nur `http://` oder `https://`) und **Lizenz** (etwa „CC BY 4.0“) eintragen. Sie stehen auf der Modellseite und in der Suche (Urheber, Lizenz). Daran erkennst du später, was du weitergeben darfst.

## Versionen

Mehrere Dateien desselben Teils („Halter v1“, „Halter v2“) lassen sich zu einer **Gruppe** zusammenfassen: In der Liste mindestens zwei Dateien auswählen und „Als Versionen gruppieren“ wählen. Gehören einige schon zu einer Gruppe, werden die Gruppen vereint. Auf der Modellseite stehen alle Versionen untereinander; dort gibt es auch eine eigene **Bezeichnung** je Version („v2“, „mit Rand“) und „Aus Gruppe lösen“. Bleibt nur eine Datei übrig, löst sich die Gruppe auf. Die Dateien selbst bleiben unverändert im Verzeichnis. In der Liste zeigt die Kachel die Bezeichnung der Version.

## Tag-Vorschläge

Beim Bearbeiten eines Modells und beim Zuweisen für mehrere Dateien schlägt die Bibliothek Tags vor, die sie aus **Ordner- und Dateinamen** gewinnt („Figuren/Drachen/DrachenKopf_v2.stl“ → Figuren, Drachen, Kopf). Zahlen, Dateiendungen und Füllwörter („final“, „copy“) werden übergangen; Tags, die du schon hast, kommen zuerst und behalten ihre Schreibweise. Ein Klick übernimmt den Vorschlag ins Tag-Feld; gespeichert wird erst mit „Speichern“ bzw. „Zuweisen“.

## Teilen per Link

Auf der Modellseite (Reiter **Modell**, ganz unten) erzeugt „Link erstellen“ eine Adresse, mit der **jeder ohne Konto** das Modell ansehen und herunterladen kann: Name, Beschreibung, Maße, Material, Urheber, Lizenz, Quelle, Tags und die Datei selbst. **Notizen, Druckverlauf, Fotos und der Pfad bleiben privat.**

- Der Link ist **nur lesend** und wird **einmalig angezeigt**; die Datenbank enthält nur einen Hash des Geheimnisses. Ein verlorener Link lässt sich nicht wiederherstellen, nur durch einen neuen ersetzen.
- Gültigkeit: 1, 7, 30 oder 365 Tage oder unbegrenzt (Standard 30 Tage). Höchstens 10 gültige Links je Modell. „Widerrufen“ sperrt einen Link sofort; abgelaufene, widerrufene und falsche Links sehen für Fremde gleich aus.
- Wird das Modell gelöscht oder fehlt die Datei auf der Platte, funktioniert der Link nicht mehr.
- Der Link nennt deine Adresse. Soll er von außen erreichbar sein, muss die Anwendung von außen erreichbar sein (siehe [09-installation.md](09-installation.md)); dann gehört sie hinter HTTPS.

## Verzeichnisbaum

- Links der Baum, rechts die Dateien. Die Breite lässt sich mit dem Trenner ziehen (Pfeiltasten, Doppelklick = 20 %) und wird im Browser gemerkt.
- „Alle Dateien“ zeigt alles. Ein Ordner zeigt standardmäßig auch alles darunter („Unterordner einbeziehen“ ist vorgewählt); wird der Haken in den weiteren Filtern entfernt, erscheinen nur die eigenen Dateien des Ordners. Suche und Filter wirken auf diese Auswahl.
- Der Baum enthält nur Ordner, in denen Dateien liegen. Auf schmalen Bildschirmen steht er über den Dateien.
- Die Dateiliste lädt beim Scrollen jeweils 50 weitere Modelle nach.

## Eingelesene Daten

| Format                            | Daten                                                                                                                                                     |
| --------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------- |
| STL (binär, ASCII)                | Dreiecke, Abmessungen (Einheit mm angenommen), Größe                                                                                                      |
| G-Code (.gcode)                   | Größe und die **Kommentare des Slicers** (siehe unten); keine Vorschau (stilisiertes Druckersymbol). In Projekten bleibt G-Code eine normale Projektdatei |
| 3MF                               | Dreiecke, Abmessungen aller Objekte auf den Platten, Modell-Metadaten, Vorschaubild                                                                       |
| 3MF aus Bambu Studio / OrcaSlicer | zusätzlich Schichthöhe, Infill, Stützen, Düse, Wandlinien, Material, Drucker, Druckzeit und Gewicht (falls gesliced)                                      |

Eingelesene Druckeinstellungen füllen die Felder vor und lassen sich ändern.

## Vorschau

- Thumbnails stammen aus dem 3MF oder werden im Browser gerendert (beim Upload, sonst beim ersten Öffnen).
- Die 3D-Ansicht lädt Dateien über `PREVIEW_WARN_MB` erst nach Bestätigung.

## Suche

Jedes Wort muss in Name, Beschreibung, Notizen oder Tags vorkommen (Teilwörter, ohne Groß-/Kleinschreibung).
Dafür wird `LIKE` verwendet, kein Volltextindex: ausreichend für einige tausend Dateien.

## Weitere Formate ergänzen

`IModelFileParser` implementieren, in `LibraryRegistration` registrieren, das Format in `ModelFormat` und im
Frontend (Dateiauswahl, 3D-Lader) ergänzen.

## Grenzen

- Abmessungen gedrehter 3MF-Teile werden aus deren Hüllquadern berechnet und können etwas zu groß sein.
- Leere Ordner werden nicht angezeigt.
- Der Filter nach Filament folgt mit der Druckhistorie.

## In OrcaSlicer öffnen

Auf der Modellseite (Reiter **Modell**, neben „Herunterladen“) startet „In OrcaSlicer öffnen“ den Slicer auf deinem Rechner und lädt STL- und 3MF-Dateien hinein (G-Code nicht). Der Knopf ruft `orcaslicer://open?file=…` auf; dazu muss OrcaSlicer als Programm für diese Adressen registriert sein (Orca erledigt das bei der Installation). Der Slicer kann sich nicht anmelden, deshalb enthält die Adresse eine zufällige Kennung, die **15 Minuten** gilt und nur diese eine Datei freigibt. Der Rechner mit Orca muss die PrintLib unter der Adresse erreichen, mit der du sie im Browser geöffnet hast.

## Bildbetrachter

Fotos eines Modells (Reiter _Verlauf und Fotos_) und Bilddateien in Projekten öffnen mit einem Klick in einem Overlay. Dort gibt es Vergrößern und Verkleinern (Tasten `+` und `-`), **Einpassen** (`0`), **Originalgröße** (`1`) und **Herunterladen**. Die Bibliothek selbst enthält nur Modelle (STL, 3MF, G-Code, OpenSCAD); Bilder gibt es dort als Fotos am Modell.

## OpenSCAD-Dateien

Dateien mit der Endung `.scad` (Quelltext von OpenSCAD) lassen sich wie andere Dateien hochladen, importieren, speichern und herunterladen. Sie müssen Text sein; eine leere oder binäre Datei wird abgelehnt. Die PrintLib rendert sie nicht: Es gibt kein 3D-Vorschaubild, keine Maße und kein „In OrcaSlicer öffnen“. In der Bibliothek erscheinen sie mit einem stilisierten OpenSCAD-Symbol (goldener Würfel mit Bohrung) und im Filter „Typ“ als OpenSCAD. Eine `.scad`-Datei neben einem gleichnamigen STL zeigt die Seite des Modells unter „Passende Dateien im Ordner“.
