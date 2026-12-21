# Druckverbrauch: Filament, Kosten und Zeit

Jeder Druck steht im **Druckverlauf** des Modells (Reiter „Verlauf und Fotos“) und auf der Seite **Verbrauch**. Zu jedem Druck gehören Datum, Ergebnis, Stückzahl, Zuschlag für Ausschuss, die verbrauchten Filamente (Gramm, Spule, Kosten) und die Druckzeit. Der Verbrauch wird von der gewählten Spule abgebucht. Ändern oder Löschen eines Eintrags bucht den alten Betrag auf dieselbe Spule zurück.

## Weg 1: automatisch vom Drucker (Bambu Lab A1, LAN-Modus)

Du brauchst nur die PrintLib und OrcaSlicer, keine weitere Software.

1. Am Drucker den **LAN-Modus** aktivieren und Adresse, Seriennummer und Zugangscode notieren (am Drucker unter _Einstellungen → WLAN_ bzw. _LAN_).
2. In der PrintLib als Administrator unter **Einstellungen → Drucker** eintragen: Adresse, Seriennummer, Zugangscode und optional das Konto, dem die Drucke gehören (leer = der erste Administrator). **Verbindung testen** prüft ohne Speichern die Verbindung zum Drucker (MQTT, mit dem Zustand des Druckers) und den Zugriff auf die Dateien (FTPS). **Speichern** baut die Verbindung sofort neu auf, ein Neustart ist nicht nötig. Der Zugangscode wird verschlüsselt gespeichert und nie wieder angezeigt.

   Alternativ geht weiterhin die `.env` (`BAMBU_HOST`, `BAMBU_SERIAL`, `BAMBU_ACCESS_CODE`, `BAMBU_OWNER_EMAIL`). Sie gilt nur, solange in den Einstellungen nichts gespeichert ist; gespeicherte Werte haben Vorrang.

3. In OrcaSlicer wie gewohnt slicen und **über das Netzwerk an den Drucker senden** (LAN-Modus, Zugangscode).
4. Die PrintLib beobachtet den Drucker (MQTT) und erkennt Start und Ende eines Drucks. Beim Start liest sie die gesendete Datei (`.gcode.3mf`) per FTPS aus dem Speicher des Druckers und zählt den Verbrauch. Am Ende trägt sie den Druck ein:
   - **Fertig:** voller Verbrauch.
   - **Abgebrochen oder fehlgeschlagen:** anteilig nach dem Fortschritt (z. B. 40 %).
   - **Zeit:** gemessen von Start bis Ende; wurde der Start nicht gesehen (PrintLib lief nicht), gilt die Zeit aus der Datei.
5. **Zuordnung zum Modell:** über den Namen. Heißt das Projekt in OrcaSlicer wie das Modell in der Bibliothek (Name oder Dateiname ohne Endung), landet der Druck dort. Sonst steht er auf der Seite **Verbrauch** unter „Drucke ohne Modell“ und lässt sich dort zuordnen.
6. **Spulen:** je Filament der Datei wird die Spule vorgeschlagen, die zu Material und Farbe passt (angebrochene zuerst). Stimmt das nicht, ändere den Eintrag mit „Bearbeiten“; die Buchung wird korrigiert.

Wiederholte Meldungen desselben Drucks erzeugen keinen zweiten Eintrag. Wird die Datei im Drucker nicht gefunden oder nicht gelesen, steht der Druck ohne Verbrauch im Verlauf (mit Hinweis) und lässt sich von Hand ergänzen.

## Weg 2: von Hand

Am Modell unter „Als gedruckt vermerken“: Ergebnis, Datum, Stückzahl, Zuschlag in Prozent und die Filamente. Liegt neben dem Modell eine G-Code-Datei, übernimmt „Verbrauch aus G-Code“ die Werte mit einem Spulenvorschlag. Ohne Spule wird nichts abgebucht.

## Wie der Verbrauch ermittelt wird

- **Primär:** die Summen, die OrcaSlicer am Dateiende schreibt (`; filament used [mm]`, `[g]`, `[cm3]`, `filament cost`), bei mehreren Filamenten kommagetrennt je Filament. Zusätzlich wird die Bambu-Schreibweise im Kopf gelesen.
- **Gegenprobe und Rückfall:** eine eigene Zählung der Extrusionsbefehle (`G0/G1/G2/G3` mit `E`, `M82/M83`, `G92`). Rückzüge werden zuerst zurückgeschoben und zählen nicht als Verbrauch. Der Block „Custom“ (Start-Prime, Vorlauflinie) wird getrennt ausgewiesen und nicht mitgezählt, genau wie beim Slicer. Das Gewicht kommt aus Länge, Durchmesser und Dichte der Datei.
- **Abweichung:** weichen Slicer-Summe und Zählung um mehr als 2 % ab, steht am Filament ein Hinweis „weicht ab“.
- **Gewicht je Eintrag** = Gramm je Stück × Stückzahl × (1 + Zuschlag) + Ausschuss in Gramm. Die Spule wird nie unter 0 g gebucht.
- **Kosten:** aus dem Preis der Spule (je kg); hat sie keinen Preis, aus `filament cost` der Datei.

## Auswertung

Die Seite **Verbrauch** zeigt Gramm und Kosten pro Modell, pro Filament und pro Monat, für einen wählbaren Zeitraum.

## Grenzen

- Gerade der Abruf der Datei vom Drucker (FTPS, Port 990, Benutzer `bblp`) hängt vom Drucker ab. Wo OrcaSlicer die Datei ablegt und wie sie heißt, bestimmt der Drucker; die PrintLib sucht im Hauptverzeichnis sowie in `cache` und `model` nach dem Dateinamen aus dem Druckauftrag. Steht in der Log-Meldung der PrintLib „was not found on the printer“, sag Bescheid; dann braucht der Suchpfad eine Anpassung.
- Geprüft wird die Zertifikatskette des Druckers nicht (er hat ein eigenes Zertifikat). Verwende den LAN-Modus nur im vertrauten Netz.
- Ein Nachbearbeitungs-Skript in OrcaSlicer gibt es nicht: Orca ruft es beim Slicen auf, nicht beim Druckstart. Der Weg über den Drucker braucht es nicht.
