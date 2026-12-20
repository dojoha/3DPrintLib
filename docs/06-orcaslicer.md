# Phase 2.1: OrcaSlicer und Bambu Lab A1

## Ablauf
1. Auf der Seite eines 3MF-Projekts „In OrcaSlicer öffnen“. Die Lib legt einen Druckjob an, schlägt je
   Filament eine Spule vor (gleiches Material, ähnlichste Farbe, angebrochene zuerst) und startet Orca.
2. In Orca slicen und den G-Code ausgeben. Das Nachbearbeitungs-Skript meldet den geplanten Verbrauch.
   Der Bestand bleibt unverändert; erneutes Slicen ersetzt den Plan.
3. Drucken. Die Lib beobachtet den Drucker und bucht bei FINISH ab, bei Abbruch anteilig.

Zugeordnet wird über den Code am Anfang des Dateinamens (`PL-1A2B3C4D_Name.3mf`). Der Name muss deshalb
beim Slicen und Senden erhalten bleiben.

## Helfer auf dem PC einrichten
Bauen (auf dem Rechner mit .NET-SDK):

```powershell
dotnet publish tools/PrintLib.Orca -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o C:\Tools\PrintLib
```

In der Lib unter **Einstellungen → OrcaSlicer-Anbindung** ein Token erzeugen und als
`C:\Tools\PrintLib\printlib-orca.json` speichern:

```json
{
  "url": "http://dein-server:8080",
  "token": "…",
  "orcaPath": "C:\\Program Files\\OrcaSlicer\\orca-slicer.exe"
}
```

| Datei | Umgebungsvariable | Bedeutung |
| --- | --- | --- |
| `url` | `PRINTLIB_URL` | Adresse der Lib |
| `token` | `PRINTLIB_TOKEN` | Token aus den Einstellungen |
| `orcaPath` | `PRINTLIB_ORCA_PATH` | Programm von OrcaSlicer |
| `namePattern` | `PRINTLIB_NAME_PATTERN` | optional: regulärer Ausdruck, der aus dem Dateinamen den Jobnamen holt |
| – | `PRINTLIB_LOG` | Logdatei, sonst `%LOCALAPPDATA%\PrintLib\printlib-orca.log` |

### Nachbearbeitungs-Skript in Orca eintragen
Prozess-Einstellungen → Reiter **Sonstiges** → **Nachbearbeitungs-Skripte** (Modus „Experte“):

```
"C:\Tools\PrintLib\printlib-orca.exe" post
```

Orca hängt den G-Code-Pfad selbst an. Die Einstellung gehört zum Prozessprofil; speichere das Profil, und
beachte, dass ein 3MF aus fremder Quelle sein eigenes Profil mitbringen kann. Das Skript endet immer mit
Code 0 und schreibt Fehler nur ins Log.

Meldet Orca beim direkten Senden an den Drucker nichts, exportiere die geslicte Datei und melde sie von Hand:

```powershell
C:\Tools\PrintLib\printlib-orca.exe post "C:\…\PL-1A2B3C4D_Name.gcode.3mf"
```

### Öffnen
- **In OrcaSlicer öffnen** nutzt `orcaslicer://open?file=…`. Dazu muss Orca die Web-Links übernehmen.
- **über den PrintLib-Helfer** lädt die Datei selbst und startet das Programm aus `orcaPath`. Einmalig
  `printlib-orca.exe register` ausführen. Der Helfer öffnet nur Adressen der konfigurierten Lib.

Der Download-Link gilt 15 Minuten; die Seite „Drucke“ liefert jederzeit einen neuen.

## Drucker (Statusdienst)
Der Dienst ist Teil der Lib, es läuft kein weiterer Prozess. Am A1 den LAN-Modus aktivieren und in der `.env`:

```
BAMBU_HOST=192.168.1.50
BAMBU_SERIAL=0300…
BAMBU_ACCESS_CODE=…
# Proportional (Standard) oder Ask
PRINT_ABORT_BOOKING=Proportional
```

Optional pinnt `BAMBU_CERT_SHA256` das Zertifikat des Druckers. Ohne diesen Wert wird jedes Zertifikat
akzeptiert, weil der Drucker keines einer öffentlichen Stelle hat.

### Live-Status
Auf der Seite „Drucke“ steht, solange der Drucker verbunden ist, oben der Bereich **Drucker**. Er zeigt Zustand,
Auftrag, Fortschritt, Restzeit, Schicht, Temperaturen von Düse und Bett (Ist/Soll), Geschwindigkeit und WLAN-Signal.
Der Status wird alle 4 Sekunden aktualisiert. Läuft ein Druck, steht sein Fortschritt auch im Overlay unten rechts.

### Filamentwechsler (AMS) und Bestand
Unter dem Status listet die Lib die Slots des AMS mit Material, Farbe und Füllstand. Zu jedem Slot schlägt sie
eine Spule aus dem Bestand vor (gleiches Material, ähnlichste Farbe, angebrochene zuerst); die Zuordnung lässt
sich ändern und gilt im jeweiligen Browser. „Bestand angleichen“ setzt die Restmenge der Spule auf den Füllstand
des Druckers (Prozent mal Gewicht der vollen Spule) und legt dazu eine Korrekturbuchung an. Der Füllstand ist nur
bei Spulen mit Etikett bekannt und eine Schätzung; ohne Etikett zeigt der Drucker „unbekannt“.

### Laufzeit und Fehlercode
Bei Jobs, die der Drucker laufen sah, steht auf der Karte die tatsächliche Laufzeit (zusammen mit der geplanten).
Bricht ein Druck ab, steht dort der Fehlercode des Druckers, geschrieben wie in der Dokumentation von Bambu Lab
(zum Beispiel `0500_400C`). Die Lib übersetzt ihn nicht in Klartext.

### Benachrichtigungen
Endet, scheitert oder pausiert ein Druck, gibt es zwei Wege:
- **Im Browser:** Auf der Seite „Drucke“ „Browser-Benachrichtigungen einschalten“ wählen. Die Meldung erscheint,
  solange die Lib in einem Tab geöffnet ist. Ein Druck, der schon vor dem Öffnen der Seite endete, meldet nichts.
- **Auf das Handy oder an einen Dienst:** `PRINT_NOTIFY_URL` in der `.env` setzen. Die Lib schickt den Text per
  POST an diese Adresse, zum Beispiel an ein Thema bei ntfy (`https://ntfy.sh/dein-geheimes-thema`, besser am
  eigenen ntfy-Server). `PRINT_NOTIFY_LANGUAGE` wählt `de` oder `en`. Das funktioniert auch bei geschlossenem
  Browser. Leer lassen schaltet es aus. Die Meldung enthält den Namen des Projekts; wer das Thema kennt, liest sie mit.

Abgebucht wird nur ein Druck, den die Lib laufen gesehen hat. War sie die ganze Zeit aus, buche auf der
Seite „Drucke“ von Hand.

## Betrieb auf Debian
Die Container starten mit `restart: unless-stopped` nach einem Neustart von selbst, sofern Docker aktiv ist
(`sudo systemctl enable docker`). Wer lieber eine eigene systemd-Unit möchte, legt
`/etc/systemd/system/printlib.service` an (Pfad anpassen):

```ini
[Unit]
Description=3DPrintLib
Requires=docker.service
After=docker.service network-online.target
Wants=network-online.target

[Service]
Type=oneshot
RemainAfterExit=yes
WorkingDirectory=/home/deinname/3DPrintLib
ExecStart=/usr/bin/docker compose up -d
ExecStop=/usr/bin/docker compose stop

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload && sudo systemctl enable --now printlib
docker compose logs -f app | grep -i printer
```

## Test ohne echten Druck
1. 3MF-Projekt „In OrcaSlicer öffnen“ und auf der Seite „Drucke“ den Dateinamen aus dem Download-Link nehmen.
2. `tests/samples/beispiel.gcode` unter diesem Namen kopieren, z. B. `PL-1A2B3C4D_Test.gcode`.
3. `printlib-orca post PL-1A2B3C4D_Test.gcode` (mit `--dry-run` wird nur angezeigt, was gesendet würde).
4. Der Job steht auf „Geslict“. „Jetzt abbuchen“ ersetzt das Druckende; „Buchung zurücknehmen“ macht es
   rückgängig.
