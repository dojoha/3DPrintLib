# 3DPrintLib

> **Deine Bibliothek für 3D-Druck:** Dateien, Projekte und Filamentbestand an einem Ort, selbst gehostet.
> **Your library for 3D printing:** files, projects and filament stock in one place, self-hosted.

[🇩🇪 Deutsch](#-deutsch) · [🇬🇧 English](#-english)

---

## 🇩🇪 Deutsch

**3D-Druck Bibliothek** ist eine selbst gehostete Web-Anwendung zur Verwaltung von 3D-Druck-Dateien und Filamenten. Du behältst deine Daten auf deinem eigenen Server, und der Drucker-Workflow mit OrcaSlicer ist direkt eingebunden.

### Warum 3DPrintLib?

Wer regelmäßig druckt, verliert schnell den Überblick: Welches Modell liegt als 3MF-Datei wo auf der Festplatte? Wie viel Gramm sind von welchem Filament noch auf der Spule? Und wie viel hat der letzte Druck tatsächlich verbraucht? 3DPrintLib bündelt das an einer Stelle.

### Funktionen

- **Benutzer und Anmeldung:** Mehrere Benutzer mit eigener Anmeldung.
- **Bibliothek:** 3D-Druck-Dateien und Projekte mit Vorschau in der 3D-Ansicht, Ordnerstruktur, Papierkorb und ZIP-Export.
- **Verzeichnis-Import:** Dateien aus einem freigegebenen Verzeichnis übernehmen, auch über wiederkehrende Rescans.
- **Filamente:** Spulen mit Material, Farbe und Restmenge verwalten.
- **OrcaSlicer und Bambu Lab A1:** Projekte aus der Bibliothek in OrcaSlicer öffnen. Der Verbrauch wird nach dem Druck vom Spulenbestand abgezogen.

### Stand

Umgesetzt sind Benutzer und Anmeldung, die Bibliothek, der Verzeichnis-Import und die Filamente. **Prüfzyklus und Druckhistorie folgen.**

### Betrieb mit Docker

Voraussetzung: Docker mit Compose-Plugin.

```bash
cp .env.example .env
nano .env                        # DB_PASSWORD, DB_ROOT_PASSWORD, JWT_SIGNING_KEY, ADMIN_EMAIL, ADMIN_PASSWORD
docker compose up -d --build
docker compose ps                # beide Dienste sollen "healthy" sein
curl http://localhost:8080/health/ready
```

Danach ist die Oberfläche unter `http://<IP-des-Hosts>:8080` erreichbar. Protokolle: `docker compose logs -f app`.

> ⚠️ Die Anwendung spricht nur HTTP. Außerhalb eines vertrauenswürdigen Netzes gehört ein Reverse-Proxy mit TLS davor.

**Aktualisieren:**

```bash
git pull
docker compose up -d --build
```

### Installation aus einem Release

Für Anwender ohne Quelltext. Voraussetzung: Docker mit Compose-Plugin, `openssl`, `unzip`.

1. Auf der Seite [Releases](https://github.com/dojoha/3DPrintLib/releases) das Archiv `printlib-<version>.zip` laden (nicht *Source code*).
2. Entpacken und einrichten:

```bash
unzip printlib-<version>.zip && cd printlib
./install.sh
```

Das Skript fragt nach der Admin-E-Mail und der Adresse, erzeugt `.env` mit zufälligen Passwörtern und startet das fertige Image von ghcr.io. Ausführliche Anleitung mit Sicherung, Update und Fehlersuche: [docs/09-installation.md](docs/09-installation.md).

Ein Release erzeugt man mit `git tag v1.0.0 && git push github v1.0.0` (Workflow `release.yml`). Schritt für Schritt: [docs/10-release.md](docs/10-release.md).

### Konfiguration

Werte in `.env` (Docker):

| Variable | Standard | Bedeutung |
|---|---|---|
| `DB_PASSWORD` | – (Pflicht) | Passwort des Datenbankbenutzers |
| `DB_ROOT_PASSWORD` | – (Pflicht) | Root-Passwort der MariaDB |
| `APP_PORT` | `8080` | Port auf dem Docker-Host |
| `MIGRATE_ON_STARTUP` | `true` | Migrationen beim Start anwenden |
| `LIBRARY_HOST_PATH` | Docker-Volume | Modell-Verzeichnis auf dem Host: Uploads, Projekte und die Sammlung, gemeinsam für alle Benutzer |
| `IMPORT_RESCAN_MINUTES` | `60` | Intervall für zugeschaltete Rescans |
| `IMPORT_PARALLELISM` | automatisch | Beim Import gleichzeitig gelesene Dateien (Kerne × 4, 8–32) |
| `THUMBNAIL_PARALLELISM` | automatisch | Gleichzeitig erzeugte Vorschaubilder (Kerne + 2) |
| `THUMBNAIL_MAX_MB` | `256` | Größere Dateien bekommen kein Vorschaubild |
| `WORKER_MEMORY_PERCENT` | `70` | Anteil des Arbeitsspeichers für die Hintergrunddienste |
| `IMPORT_ROOTS` | leer | Weitere, nur lesbare Modell-Verzeichnisse mit Freigabe je Benutzer, siehe ADR 0003 |
| `JWT_SIGNING_KEY` | – (Pflicht) | Signaturschlüssel, mindestens 32 Zeichen |
| `ADMIN_EMAIL`, `ADMIN_PASSWORD` | leer | Erster Admin |
| `REGISTRATION_ENABLED` | `false` | Offene Registrierung |
| `PUBLIC_URL` | `http://localhost:8080` | Basis für Links in E-Mails |
| `TRUSTED_PROXIES` | leer | Adressen eines Reverse-Proxys |
| `MAX_UPLOAD_MB` | `500` | Größte Datei beim Hochladen |
| `MAX_ARCHIVE_MB` | `2048` | Größtes Archiv (zip, rar, 7z) beim Hochladen |
| `BACKUP_HOST_PATH`, `BACKUP_INTERVAL_HOURS`, `BACKUP_KEEP_DAYS` | leer / `24` / `14` | Automatische Datenbanksicherung: Ordner, Abstand in Stunden, Aufbewahrung in Tagen |
| `PREVIEW_WARN_MB` | `50` | Ab dieser Größe fragt die 3D-Ansicht vor dem Laden |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM` | leer / `587` | E-Mail-Versand |

Die Datenbankpasswörter gelten ab der ersten Initialisierung des Volumes. Eine spätere Änderung in `.env` ändert die Passwörter in der Datenbank nicht.

Ohne Docker liest die Anwendung `ConnectionStrings__Default`, `Database__MigrateOnStartup`, `LIBRARY_PATH`, `THUMBNAIL_PATH`, `IMPORT_ROOTS`, `KEYS_PATH` und die obigen Variablen aus der Umgebung.

### OrcaSlicer und Bambu Lab A1

Projekte lassen sich aus der Bibliothek in OrcaSlicer öffnen. Der Verbrauch wird nach dem Druck vom Spulenbestand abgezogen. Dafür trägst du in Orca unter *Nachbearbeitungs-Skripte* den Helfer ein:

```
"C:\Tools\PrintLib\printlib-orca.exe" post
```

Den Statusdienst für den Drucker enthält die Bibliothek selbst. Dafür setzt du `BAMBU_HOST`, `BAMBU_SERIAL` und `BAMBU_ACCESS_CODE` in der `.env`. Einrichtung, Betrieb auf Debian mit systemd und ein Testlauf ohne Druck stehen in `docs/06-orcaslicer.md`.

### Weitere Dokumentation

- `docs/07-projekte.md`: Projekte (mehrere Dateien zu einem Modell, Ordnerstruktur, Papierkorb, ZIP)
- `docs/08-sprachen.md`: Sprachen (Deutsch und Englisch, Texte in JSON, Fehlercodes vom Server)
- `docs/09-installation.md`: Installation aus einem Release, Einstellungen, Update, Sicherung, Fehlersuche

### Entwicklung

Voraussetzungen: .NET 10 SDK (Visual Studio 2026), Node.js ab 24, für Integrationstests Docker.

```bash
dotnet run --project src/PrintLib.Api     # http://localhost:5080, Swagger UI unter /swagger
cd web && npm install && npm run dev      # Frontend mit Proxy auf das Backend
```

### Tests

```bash
dotnet test --project tests/PrintLib.UnitTests
dotnet test --solution PrintLib.slnx      # inkl. Integrationstests (Docker nötig)
cd web && npm test
```

Auf einem Linux-Host ohne .NET SDK laufen alle Backend-Tests in einem Container:

```bash
docker run --rm -v "$PWD":/source:ro \
  -v /var/run/docker.sock:/var/run/docker.sock \
  --add-host host.docker.internal:host-gateway \
  -e TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal \
  mcr.microsoft.com/dotnet/sdk:10.0 \
  sh -c "cp -r /source /tmp/src && cd /tmp/src && dotnet test --solution PrintLib.slnx"
```

### Architektur

| Ordner | Inhalt |
|---|---|
| `src/PrintLib.Domain` | Entities, Value Objects |
| `src/PrintLib.Application` | Use Cases, Schnittstellen |
| `src/PrintLib.Infrastructure` | EF Core, Dateisystem, Parser |
| `src/PrintLib.Api` | Controller, DTOs, Start der Anwendung |
| `web/` | React-Frontend (Vite) |
| `tests/` | Unit- und Integrationstests |

Entscheidungen zu Stack, Schichtung und Datei-Speicherkonzept sind als ADRs dokumentiert.

### Lizenz

MIT-Lizenz, siehe [LICENSE](LICENSE).

---

## 🇬🇧 English

**3D-Druck Bibliothek** (3DPrintLib) is a self-hosted web application for managing 3D printing files and filaments. Your data stays on your own server, and the workflow with OrcaSlicer is built in.

### Why 3DPrintLib?

If you print regularly, it's easy to lose track: Which model sits as a 3MF file where on your disk? How many grams of which filament are left on each spool? And how much did the last print actually use? 3DPrintLib brings all of that together in one place.

### Features

- **Users and login:** Multiple users, each with their own sign-in.
- **Library:** 3D printing files and projects with a preview in the 3D view, folder structure, trash and ZIP export.
- **Directory import:** Take over files from a shared directory, including recurring rescans.
- **Filaments:** Manage spools with material, colour and remaining amount.
- **OrcaSlicer and Bambu Lab A1:** Open projects from the library in OrcaSlicer. Usage is deducted from the spool stock after printing.

### Status

Implemented: users and login, the library, directory import and filaments. **Print review cycle and print history are still to come.**

### Running with Docker

Requirement: Docker with the Compose plugin.

```bash
cp .env.example .env
nano .env                        # DB_PASSWORD, DB_ROOT_PASSWORD, JWT_SIGNING_KEY, ADMIN_EMAIL, ADMIN_PASSWORD
docker compose up -d --build
docker compose ps                # both services should be "healthy"
curl http://localhost:8080/health/ready
```

The web interface is then available at `http://<host-IP>:8080`. Logs: `docker compose logs -f app`.

> ⚠️ The application speaks plain HTTP only. Outside a trusted network, put a reverse proxy with TLS in front of it.

**Updating:**

```bash
git pull
docker compose up -d --build
```

### Installation from a release

For users without the source code. Requirements: Docker with the Compose plugin, `openssl`, `unzip`.

1. On the [Releases](https://github.com/dojoha/3DPrintLib/releases) page download the archive `printlib-<version>.zip` (not *Source code*).
2. Unpack and set up:

```bash
unzip printlib-<version>.zip && cd printlib
./install.sh
```

The script asks for the admin email address and the address, creates `.env` with random passwords and starts the ready-made image from ghcr.io. Detailed guide with backup, update and troubleshooting (German): [docs/09-installation.md](docs/09-installation.md).

A release is created with `git tag v1.0.0 && git push github v1.0.0` (workflow `release.yml`).

### Configuration

Values in `.env` (Docker):

| Variable | Default | Meaning |
|---|---|---|
| `DB_PASSWORD` | – (required) | Password of the database user |
| `DB_ROOT_PASSWORD` | – (required) | Root password of MariaDB |
| `APP_PORT` | `8080` | Port on the Docker host |
| `MIGRATE_ON_STARTUP` | `true` | Apply migrations on start |
| `LIBRARY_HOST_PATH` | Docker volume | Model folder on the host: uploads, projects and the collection, shared by all users |
| `IMPORT_RESCAN_MINUTES` | `60` | Interval for enabled rescans |
| `IMPORT_PARALLELISM` | automatic | Files read concurrently during import (cores × 4, 8–32) |
| `THUMBNAIL_PARALLELISM` | automatic | Thumbnails generated concurrently (cores + 2) |
| `THUMBNAIL_MAX_MB` | `256` | Larger files get no thumbnail |
| `WORKER_MEMORY_PERCENT` | `70` | Share of memory for background services |
| `IMPORT_ROOTS` | empty | Further read-only model folders, granted per user, see ADR 0003 |
| `JWT_SIGNING_KEY` | – (required) | Signing key, at least 32 characters |
| `ADMIN_EMAIL`, `ADMIN_PASSWORD` | empty | First admin |
| `REGISTRATION_ENABLED` | `false` | Open registration |
| `PUBLIC_URL` | `http://localhost:8080` | Base for links in emails |
| `TRUSTED_PROXIES` | empty | Addresses of a reverse proxy |
| `MAX_UPLOAD_MB` | `500` | Largest file accepted on upload |
| `MAX_ARCHIVE_MB` | `2048` | Largest archive (zip, rar, 7z) accepted on upload |
| `BACKUP_HOST_PATH`, `BACKUP_INTERVAL_HOURS`, `BACKUP_KEEP_DAYS` | empty / `24` / `14` | Automatic database backup: folder, interval in hours, retention in days |
| `PREVIEW_WARN_MB` | `50` | From this size, the 3D view asks before loading |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM` | empty / `587` | Email sending |

Database passwords apply from the first initialisation of the volume. Changing them later in `.env` does not change the passwords in the database.

Without Docker, the application reads `ConnectionStrings__Default`, `Database__MigrateOnStartup`, `LIBRARY_PATH`, `THUMBNAIL_PATH`, `IMPORT_ROOTS`, `KEYS_PATH` and the variables above from the environment.

### OrcaSlicer and Bambu Lab A1

You can open projects from the library in OrcaSlicer. After printing, the usage is deducted from the spool stock. To do this, add the helper under *Post-processing scripts* in Orca:

```
"C:\Tools\PrintLib\printlib-orca.exe" post
```

The library includes the status service for the printer itself. Set `BAMBU_HOST`, `BAMBU_SERIAL` and `BAMBU_ACCESS_CODE` in `.env`. Setup, operation on Debian with systemd, and a test run without printing are described in `docs/06-orcaslicer.md`.

### Further documentation

- `docs/07-projekte.md`: Projects (several files per model, folder structure, trash, ZIP). German.
- `docs/08-sprachen.md`: Languages (German and English, texts in JSON, error codes from the server). German.
- `docs/09-installation.md`: Installation from a release, settings, update, backup, troubleshooting. German.

### Development

Requirements: .NET 10 SDK (Visual Studio 2026), Node.js 24 or later, Docker for integration tests.

```bash
dotnet run --project src/PrintLib.Api     # http://localhost:5080, Swagger UI at /swagger
cd web && npm install && npm run dev      # frontend with a proxy to the backend
```

### Tests

```bash
dotnet test --project tests/PrintLib.UnitTests
dotnet test --solution PrintLib.slnx      # includes integration tests (Docker required)
cd web && npm test
```

On a Linux host without the .NET SDK, all backend tests run in a container:

```bash
docker run --rm -v "$PWD":/source:ro \
  -v /var/run/docker.sock:/var/run/docker.sock \
  --add-host host.docker.internal:host-gateway \
  -e TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal \
  mcr.microsoft.com/dotnet/sdk:10.0 \
  sh -c "cp -r /source /tmp/src && cd /tmp/src && dotnet test --solution PrintLib.slnx"
```

### Architecture

| Folder | Contents |
|---|---|
| `src/PrintLib.Domain` | Entities, value objects |
| `src/PrintLib.Application` | Use cases, interfaces |
| `src/PrintLib.Infrastructure` | EF Core, file system, parsers |
| `src/PrintLib.Api` | Controllers, DTOs, application start |
| `web/` | React frontend (Vite) |
| `tests/` | Unit and integration tests |

Decisions on the stack, layering and file storage concept are documented as ADRs.

### License

MIT License, see [LICENSE](LICENSE).
