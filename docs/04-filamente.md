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
