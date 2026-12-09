# 3DPrintLib – Installation

Voraussetzung: Linux (oder ein anderer Docker-Host) mit Docker und dem Compose-Plugin, außerdem `openssl`.

```sh
unzip printlib-<version>.zip -d printlib && cd printlib
./install.sh
```

Das Skript fragt nach der Admin-E-Mail und der Adresse, erzeugt `.env` mit zufälligen Passwörtern, lädt das Image und startet die Dienste. Danach ist die Oberfläche unter der angegebenen Adresse (Standard `http://<IP-des-Hosts>:8080`) erreichbar.

Weitere Einstellungen (SMTP, Registrierung, Reverse-Proxy, Bibliothekspfad, Bambu-Drucker …) stehen in `.env`; jede Zeile ist dort erklärt. Nach einer Änderung: `docker compose up -d`.

## Aktualisieren

Neue Version laden und `PRINTLIB_VERSION=<version>` in `.env` setzen (ohne Eintrag gilt `latest`), dann:

```sh
docker compose pull && docker compose up -d --wait
```

Datenbankmigrationen laufen beim Start automatisch.

## Sichern

Die Daten liegen in den Docker-Volumes `db-data`, `library-data`, `thumbnail-data` und `key-data` (oder im Verzeichnis `LIBRARY_HOST_PATH`). Alles zusammen sichern; ohne `key-data` sind bestehende Anmeldungen ungültig.

Dokumentation: <https://github.com/OWNER/REPOSITORY/tree/master/docs>

Ausführliche Anleitung: docs/09-installation.md im Repository.
