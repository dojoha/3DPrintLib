# 3DPrintLib

3D-Druck Bibliothek: selbst gehostete Web-Anwendung zur Verwaltung von 3D-Druck-Dateien und Filamenten.

**Stand:** Umgesetzt sind [Benutzer und Anmeldung](docs/01-benutzer-und-auth.md), die [Bibliothek](docs/02-bibliothek.md), der [Verzeichnis-Import](docs/03-verzeichnis-import.md) und die [Filamente](docs/04-filamente.md). Prüfzyklus
und Druckhistorie folgen.

## Installation aus einem Release

Für Anwender ohne Quelltext: Auf der Seite *Releases* das Archiv `printlib-<version>.zip` laden, entpacken und `./install.sh` ausführen. Das Skript richtet `.env` mit zufälligen Passwörtern ein und startet das fertige Image von ghcr.io. Schritt-für-Schritt-Anleitung mit Sicherung, Update und Fehlersuche: [docs/09-installation.md](docs/09-installation.md). Ein Release entsteht mit `git tag v1.0.0 && git push origin v1.0.0` (Workflow `release.yml`).

## Betrieb mit Docker (aus dem Quelltext)

Voraussetzung: Docker mit Compose-Plugin.

```bash
cp .env.example .env
nano .env                        # DB_PASSWORD, DB_ROOT_PASSWORD, JWT_SIGNING_KEY, ADMIN_EMAIL, ADMIN_PASSWORD
docker compose up -d --build
docker compose ps                # beide Dienste sollen "healthy" sein
curl http://localhost:8080/health/ready
```

Danach ist die Oberfläche unter `http://<IP-des-Hosts>:8080` erreichbar. Protokolle: `docker compose logs -f app`.

Die Anwendung spricht nur HTTP. Außerhalb eines vertrauenswürdigen Netzes gehört ein Reverse-Proxy mit TLS davor.

### Aktualisieren

```bash
git pull
docker compose up -d --build
```

## Konfiguration

Werte in `.env` (Docker):

| Variable | Standard | Bedeutung |
|---|---|---|
| `DB_PASSWORD` | – (Pflicht) | Passwort des Datenbankbenutzers |
| `DB_ROOT_PASSWORD` | – (Pflicht) | Root-Passwort der MariaDB |
| `APP_PORT` | `8080` | Port auf dem Docker-Host |
| `MIGRATE_ON_STARTUP` | `true` | Migrationen beim Start anwenden |
| `LIBRARY_HOST_PATH` | Docker-Volume | Bibliotheksverzeichnis auf dem Host |
| `IMPORT_HOST_PATH` | `./import` | Verzeichnis für den Import |
| `IMPORT_MOUNT_MODE` | `ro` | `ro` oder `rw` |
| `IMPORT_RESCAN_MINUTES` | `60` | Intervall für zugeschaltete Rescans |
| `IMPORT_PARALLELISM` | automatisch | Beim Import gleichzeitig gelesene Dateien (Kerne × 4, 8–32) |
| `THUMBNAIL_PARALLELISM` | automatisch | Gleichzeitig erzeugte Vorschaubilder (Kerne + 2) |
| `THUMBNAIL_MAX_MB` | `256` | Größere Dateien bekommen kein Vorschaubild |
| `WORKER_MEMORY_PERCENT` | `70` | Anteil des Arbeitsspeichers für die Hintergrunddienste |
| `IMPORT_ROOTS` | `default=/import/default` | Freigegebene Wurzeln, siehe [ADR 0003](docs/adr/0003-datei-speicherkonzept.md) |
| `JWT_SIGNING_KEY` | – (Pflicht) | Signaturschlüssel, mindestens 32 Zeichen |
| `ADMIN_EMAIL`, `ADMIN_PASSWORD` | leer | Erster Admin |
| `REGISTRATION_ENABLED` | `false` | Offene Registrierung |
| `PUBLIC_URL` | `http://localhost:8080` | Basis für Links in E-Mails |
| `TRUSTED_PROXIES` | leer | Adressen eines Reverse-Proxys |
| `MAX_UPLOAD_MB` | `500` | Größte Datei beim Hochladen |
| `PREVIEW_WARN_MB` | `50` | Ab dieser Größe fragt die 3D-Ansicht vor dem Laden |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM` | leer / `587` | E-Mail-Versand |

Die Datenbankpasswörter gelten ab der ersten Initialisierung des Volumes. Eine spätere Änderung in `.env`
ändert die Passwörter in der Datenbank nicht.

Ohne Docker liest die Anwendung `ConnectionStrings__Default`, `Database__MigrateOnStartup`, `LIBRARY_PATH`,
`THUMBNAIL_PATH`, `IMPORT_ROOTS`, `KEYS_PATH` und die obigen Variablen aus der Umgebung.

## OrcaSlicer und Bambu Lab A1
Projekte lassen sich aus der Lib in OrcaSlicer öffnen; der Verbrauch wird nach dem Druck vom Spulenbestand
abgezogen. Dafür trägst du in Orca unter *Nachbearbeitungs-Skripte* den Helfer ein:

```
"C:\Tools\PrintLib\printlib-orca.exe" post
```

Den Statusdienst für den Drucker enthält die Lib selbst (`BAMBU_HOST`, `BAMBU_SERIAL`, `BAMBU_ACCESS_CODE` in
der `.env`). Einrichtung, Betrieb auf Debian mit systemd und ein Testlauf ohne Druck: [docs/06-orcaslicer.md](docs/06-orcaslicer.md).

Projekte (mehrere Dateien zu einem Modell, Ordnerstruktur, Papierkorb, ZIP): [docs/07-projekte.md](docs/07-projekte.md).

Sprachen (Deutsch und Englisch, Texte in JSON, Fehlercodes vom Server): [docs/08-sprachen.md](docs/08-sprachen.md).

## Entwicklung

Voraussetzungen: .NET 10 SDK (Visual Studio 2026), Node.js ab 24; für Integrationstests Docker.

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

## Architektur

```
src/PrintLib.Domain          Entities, Value Objects
src/PrintLib.Application     Use Cases, Schnittstellen
src/PrintLib.Infrastructure  EF Core, Dateisystem, Parser
src/PrintLib.Api             Controller, DTOs, Start der Anwendung
web/                         React-Frontend (Vite)
tests/                       Unit- und Integrationstests
```

Entscheidungen: [Stack](docs/adr/0001-technologie-stack.md), [Schichtung](docs/adr/0002-schichtung.md),
[Datei-Speicherkonzept](docs/adr/0003-datei-speicherkonzept.md).

## Lizenz

[MIT](LICENSE)
