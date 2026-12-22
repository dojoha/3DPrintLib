# Phase 1.4: Filamente

## Aufbau

- **Sorte** = Material + Farbe, je Benutzer einmalig. Dazu Warnschwelle und Notizen.
- **Spule** = eine Rolle: Hersteller, Typ, Durchmesser, Druck- und Betttemperatur, Gewicht (nur Filament),
  Restgewicht, Preis, Kaufdatum, Lagerort, Kommentar, Foto.

## Verhalten

- Beim Anlegen lassen sich mehrere gleiche Spulen auf einmal erfassen.
- Der Preis wird in einer Einheit eingegeben (je Spule, g, 100 g, 1000 g) und in alle umgerechnet. Währung: Euro.
- Gewarnt wird, wenn die Summe aller Spulen einer Sorte unter die Schwelle fällt. Vorgabe je Benutzer 200 g,
  je Sorte überschreibbar.
- Jede Änderung des Restgewichts steht mit Zeit und Grund im Verlauf der Spule.
- Wird eine Spule auf 0 g gesetzt, fragt die Anwendung, ob sie gelöscht werden soll.
- Fotos verkleinert der Browser auf höchstens 1280 Pixel. Sie liegen in der Datenbank und sind damit in deren
  Sicherung enthalten.

## Noch offen

Der automatische Abzug durch Drucke und der Filter nach Filament in der Bibliothek kommen mit der Druckhistorie.

## Oberfläche

- Links ein Baum nach Material, rechts je Sorte eine Karte: Foto oder gezeichnete Spule, Material / Typ, Farbe, Rest.
- Ein Klick auf eine Sorte (Baum oder Karte) zeigt rechts ihre Details und Spulen.
- Die Karte nimmt das erste vorhandene Spulenfoto und nennt alle Typen der Spulen.

## QR-Etiketten

Unter „QR-Etiketten drucken“ (Filamente) erscheint für jede Spule ein Etikett mit QR-Code, Material, Farbe, Hersteller und Gewicht. Spulen lassen sich an- und abwählen; „Drucken“ öffnet den Druckdialog des Browsers (Etiketten 6,5 × 2,8 cm, auf einem normalen Blatt zum Ausschneiden). Scannt man den Code mit dem Handy, öffnet sich die Spule in der Bibliothek (`/filamente?sorte=…&spule=…`), hervorgehoben und ins Bild gerollt. Dafür muss das Handy die Anwendung erreichen und angemeldet sein; der Code enthält nur die Adresse der Anwendung, wie du sie beim Erstellen benutzt hast, keine Zugangsdaten. Wechselt die Adresse der Anwendung, müssen die Etiketten neu gedruckt werden.

## Austausch mit OrcaSlicer

Die Filamente lassen sich als Voreinstellungen (Presets) für OrcaSlicer exportieren und von dort importieren. Eine laufende Synchronisation gibt es nicht; der Austausch ist Handarbeit in beide Richtungen.

**PrintLib → OrcaSlicer**

1. In der Filamentverwaltung **Für OrcaSlicer exportieren** wählen: in der Werkzeugleiste für alle Filamente (ZIP, vorher entpacken), am ausgewählten Filament für dieses eine (`.json`).
2. In OrcaSlicer _Datei → Importieren → Konfigurationen importieren_ und die `.json`-Dateien auswählen.

Übernommen werden Material, Farbe, Hersteller, Durchmesser, Düsen- und Betttemperatur sowie der Preis pro Kilogramm; sie stammen von der ältesten Spule des Filaments. Fehlt eine Spule, gelten Standardwerte (220 °C / 60 °C). Die Dichte richtet sich nach dem Material. Alle übrigen Werte (Lüfter, Rückzug, Pressure Advance …) übernimmt OrcaSlicer als Standard und müssen dort bei Bedarf angepasst werden.

**OrcaSlicer → PrintLib**

1. In OrcaSlicer _Datei → Exportieren → Preset-Bundle exportieren_ (nur Filament), oder die Filament-Voreinstellung als `.json` speichern.
2. In der PrintLib **Aus OrcaSlicer importieren** und eine oder mehrere `.json`-Dateien oder die ZIP-Datei des Preset-Bundles wählen (es werden alle Filament-Presets darin gelesen, andere Einträge ignoriert).

Pro Preset entsteht ein Filament: Material aus `filament_type`, Name aus dem Namen des Presets, Farbe aus `default_filament_colour` (leer = Grau, bitte nachtragen). Gibt es Material und Name schon, wird übersprungen. Spulen, Preis und Temperaturen werden nicht angelegt, denn die PrintLib hängt sie an die einzelnen Spulen.
