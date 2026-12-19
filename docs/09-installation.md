# Installation

Diese Anleitung richtet 3DPrintLib auf einem eigenen Rechner oder Server ein. Die Anwendung läuft in Docker, die Daten bleiben bei dir.

## Voraussetzungen

- Ein Linux-Rechner (Server, NAS mit Docker, Raspberry Pi 4/5 oder eine VM). Unterstützt sind die Architekturen amd64 und arm64.
- Docker mit dem Compose-Plugin (`docker compose version` muss eine Version anzeigen).
- `openssl`, `unzip` und `curl`.
- Etwa 1 GB Arbeitsspeicher und Platz für deine Modelle. Die Datenbank und die Vorschaubilder brauchen zusätzlich wenige Hundert MB.

## 1. Release laden

Öffne die Seite [Releases](https://github.com/dojoha/3DPrintLib/releases) des Projekts und lade beim neuesten Release das Archiv `printlib-<version>.zip` herunter. Kopiere es auf den Zielrechner und entpacke es:

```sh
mkdir -p ~/printlib && cd ~/printlib
unzip printlib-<version>.zip && cd printlib
```

## 2. Einrichten

```sh
./install.sh
```

Das Skript

1. fragt nach der E-Mail-Adresse des ersten Admins und der Adresse, unter der die Anwendung erreichbar sein wird (Standard `http://localhost:8080`),
2. erzeugt die Datei `.env` mit zufälligen Passwörtern (nur für dich lesbar),
3. lädt die Images und startet Anwendung und Datenbank.

Am Ende zeigt es das Startpasswort des Admins an. Es steht auch in `.env` unter `ADMIN_PASSWORD`.

Als Adresse gibst du an, wie deine Anwender die Anwendung öffnen, zum Beispiel `http://192.168.1.20:8080` oder `https://druck.example.org`. Sie steht in Links der E-Mails.

## 3. Erste Anmeldung

1. `http://<IP-des-Rechners>:8080` im Browser öffnen.
2. Mit der Admin-E-Mail und dem Startpasswort anmelden.
3. Unter *Konto* das Passwort ändern. Danach kann `ADMIN_PASSWORD` aus `.env` entfernt werden; es wirkt nur, solange noch kein Admin existiert.
4. Unter *Benutzer* weitere Konten anlegen, oder in `.env` `REGISTRATION_ENABLED=true` setzen, damit sich Anwender selbst registrieren (nur in vertrauenswürdigen Netzen).

Die Sprache stellst du oben in der Navigationsleiste um (Deutsch oder Englisch).

## 4. Zustand prüfen

```sh
docker compose ps                 # beide Dienste "healthy"
docker compose logs -f app        # Protokoll der Anwendung
curl http://localhost:8080/health/ready
```

## Einstellungen anpassen

Alle Einstellungen stehen in `.env`, jede Zeile ist dort erklärt. Nach einer Änderung:

```sh
docker compose up -d
```

Die wichtigsten:

| Einstellung | Zweck |
| --- | --- |
| `APP_PORT` | Port auf dem Rechner (Standard 8080) |
| `PUBLIC_URL` | Adresse für Links in E-Mails |
| `LIBRARY_HOST_PATH` | Das Modell-Verzeichnis auf dem Rechner (statt eines Docker-Volumes) |
| `SMTP_*` | Mailserver für „Passwort vergessen“; ohne SMTP steht der Link im Protokoll |
| `TRUSTED_PROXIES` | Adresse des Reverse-Proxys |
| `MAX_UPLOAD_MB` | Größter Upload pro Datei |
| `MAX_ARCHIVE_MB` | Größtes Archiv (zip, rar, 7z) |
| `BACKUP_HOST_PATH` | Ordner für die automatische Datenbanksicherung (siehe unten) |

### Das Modell-Verzeichnis

Das Modell-Verzeichnis ist **ein** Verzeichnis für alle Benutzer. Hochgeladene Dateien, Projektdateien (im versteckten Ordner `.projects`) und deine vorhandene Sammlung liegen dort. Wer welche Modelle sieht, entscheidet allein die Benutzerverwaltung von 3DPrintLib: Die Bibliothek zeigt jedem nur seine eigenen Einträge.

Löschen, Verschieben und Umbenennen geschehen direkt in diesem Verzeichnis. Löscht ein Benutzer eine Datei, ist sie weg, auch für andere Benutzer, die einen Eintrag darauf haben. Sichere das Verzeichnis daher regelmäßig.

Trage in `.env` den Pfad **auf dem Docker-Rechner** ein, zum Beispiel ein eingebundenes NAS:

```sh
sudo chown -R 1654 /mnt/nas      # die Anwendung läuft als Benutzer 1654 und muss schreiben dürfen
```

```
LIBRARY_HOST_PATH=/mnt/nas
```

Dann `docker compose up -d` ausführen (ein `restart` liest die `.env` nicht neu ein). Eine vorhandene Sammlung übernimmst du unter *Import*: Das Modell-Verzeichnis steht jedem Benutzer dort ohne Freigabe zur Verfügung. Siehe [03-verzeichnis-import.md](03-verzeichnis-import.md).

Wichtig:

- Ohne `LIBRARY_HOST_PATH` nutzt die Anwendung ein Docker-Volume (`library-data`).
- Liegt die Sammlung auf einem NAS, muss es auf dem Docker-Rechner eingebunden sein (NFS oder SMB), und `ls /mnt/nas` muss dort die Dateien zeigen. Läuft Docker in einem LXC-Container unter Proxmox, muss das Verzeichnis auch im LXC sichtbar sein, zum Beispiel über einen Bind-Mount.
- Die Zeilen `IMPORT_HOST_PATH`, `IMPORT_MOUNT_MODE` und `IMPORT_ROOTS` aus älteren Installationen gibt es nicht mehr. Entferne sie aus der `.env`. `IMPORT_ROOTS` ist nur noch für zusätzliche, nur lesbare Verzeichnisse da.
- Ist das Verzeichnis in der Anwendung leer, prüfe, ob der Container die Dateien sieht:

```sh
docker compose exec printlib ls /data/library
```

### HTTPS und Reverse-Proxy

Die Anwendung selbst spricht HTTP. Für Zugriff aus dem Internet oder mit HTTPS setzt du einen Reverse-Proxy davor (Caddy, nginx, Traefik). Dazu in `.env`:

```
PUBLIC_URL=https://druck.example.org
TRUSTED_PROXIES=<IP-Adresse des Proxys>
```

Der Proxy muss `X-Forwarded-For` und `X-Forwarded-Proto` weitergeben und Uploads bis `MAX_ARCHIVE_MB` (Archive) bzw. `MAX_UPLOAD_MB` zulassen. Ein Beispiel mit Caddy:

```
druck.example.org {
    reverse_proxy localhost:8080
}
```

Die Datenbank ist nicht von außen erreichbar. Nur der Port der Anwendung wird veröffentlicht.

### Drucker und OrcaSlicer

Die Anbindung eines Bambu-Lab-Druckers und von OrcaSlicer steht in [06-orcaslicer.md](06-orcaslicer.md).

## Aktualisieren

1. Neue Version laden und entpacken, oder nur `docker-compose.yml` aus dem neuen Archiv übernehmen.
2. In `.env` die Zeile `PRINTLIB_VERSION=<neue Version>` anpassen (ohne Eintrag gilt `latest`).
3. Dann:

```sh
docker compose pull
docker compose up -d --wait
```

Die Datenbank wird beim Start automatisch auf den neuen Stand gebracht. Sichere vorher die Daten (siehe unten).

## Sichern und wiederherstellen

Gesichert werden muss alles zusammen:

- die **Datenbank**,
- die **Modelldateien** (Volume `library-data` oder dein `LIBRARY_HOST_PATH`),
- die **Schlüssel** (Volume `key-data`; ohne sie sind bestehende Anmeldungen ungültig),
- die Datei `.env`.

Die Vorschaubilder (`thumbnail-data`) kannst du weglassen, sie werden neu erzeugt.

### Automatische Sicherung der Datenbank

Der Dienst `backup` (in `docker-compose.yml`) schreibt alle `BACKUP_INTERVAL_HOURS` Stunden (Standard 24) einen komprimierten Auszug der Datenbank nach `printlib-<Datum>-<Uhrzeit>.sql.gz` und löscht Dateien, die älter als `BACKUP_KEEP_DAYS` Tage (Standard 14) sind. Der erste Auszug entsteht beim Start.

In der Datenbank liegen **alle Angaben, die du in 3DPrintLib pflegst**: Tags, Notizen, Kategorien, Druckhistorie, Spulenbestand, Projekte und Benutzer. Die Modelldateien liegen nicht darin.

| Einstellung | Bedeutung |
| --- | --- |
| `BACKUP_HOST_PATH` | Ordner auf dem Rechner, am besten auf einem anderen Datenträger oder dem NAS. Leer: Docker-Volume `backup-data` |
| `BACKUP_INTERVAL_HOURS` | Abstand zwischen zwei Sicherungen |
| `BACKUP_KEEP_DAYS` | So lange werden Sicherungen aufbewahrt |

Prüfen, ob es läuft: `docker compose logs backup` zeigt „Backup written: …“.

Aus einer Sicherung wiederherstellen (die Anwendung vorher anhalten, damit sie nicht schreibt):

```sh
docker compose stop app
zcat /pfad/printlib-20261212-030000.sql.gz | docker compose exec -T db sh -c 'mariadb -uroot -p"$MARIADB_ROOT_PASSWORD" printlib'
docker compose start app
```

Die Sicherung ersetzt den aktuellen Inhalt der Datenbank.

### Von Hand sichern

Datenbank sichern:

```sh
docker compose exec -T db sh -c 'mariadb-dump -uroot -p"$MARIADB_ROOT_PASSWORD" --single-transaction printlib' > printlib.sql
```

Wiederherstellen in eine frische Installation (nach `./install.sh`, mit den alten Dateien und der alten `.env`):

```sh
docker compose exec -T db sh -c 'mariadb -uroot -p"$MARIADB_ROOT_PASSWORD" printlib' < printlib.sql
```

Die Docker-Volumes heißen `<Verzeichnisname>_library-data` und so weiter (`docker volume ls`). Ein Volume sicherst du zum Beispiel so:

```sh
docker run --rm -v printlib_library-data:/data:ro -v "$PWD":/backup alpine tar czf /backup/library.tar.gz -C /data .
```

## Deinstallieren

```sh
docker compose down          # Dienste stoppen, Daten bleiben
docker compose down -v       # Dienste stoppen und alle Docker-Volumes löschen (unwiderruflich)
```

## Fehlersuche

| Problem | Ursache und Abhilfe |
| --- | --- |
| `docker compose pull` meldet „denied“ oder „unauthorized“ | Das Paket auf ghcr.io ist nicht öffentlich. Der Betreiber des Projekts muss es unter *Packages* auf *Public* stellen. |
| `set DB_PASSWORD in .env` | `.env` fehlt oder ist unvollständig. `./install.sh` ausführen oder `.env.example` kopieren und ausfüllen. |
| Die Anwendung startet nicht, im Protokoll steht ein Verbindungsfehler | Die Datenbank braucht beim ersten Start bis zu 30 Sekunden. `docker compose ps` abwarten. |
| Fehler beim Schreiben der Bibliothek | Das Verzeichnis in `LIBRARY_HOST_PATH` gehört nicht dem Benutzer 1654 (`chown -R 1654 …`). |
| Port 8080 ist belegt | In `.env` einen anderen `APP_PORT` setzen. |
| Anmeldung klappt nicht, Passwort vergessen | Auf der Anmeldeseite „Passwort vergessen“. Ohne SMTP steht der Link im Protokoll (`docker compose logs app`). |
| Nach dem Update fehlen Dinge | Prüfen, ob `PRINTLIB_VERSION` zur gewünschten Version passt, und das Protokoll auf Migrationsfehler ansehen. |

Weitere Hilfe: den Ausschnitt aus `docker compose logs app` zusammen mit der Version in einem Issue auf GitHub nennen. Passwörter vorher entfernen.
