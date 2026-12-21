# Mitmachen

1. Für größere Änderungen zuerst ein Issue eröffnen. Architekturentscheidungen als ADR unter `docs/adr/` festhalten.
2. Schichtung nach [ADR 0002](docs/adr/0002-schichtung.md): keine Geschäftslogik in Controllern.
3. Asynchrone I/O, `CancellationToken` weitergeben.
4. Neue Funktionen kommen mit Tests.

## Vor dem Pull Request

```bash
dotnet format PrintLib.slnx
dotnet build PrintLib.slnx
dotnet test --solution PrintLib.slnx   # Integrationstests brauchen Docker

cd web
npm run format
npm run lint
npm test
npm run build
```

Analyzer-Warnungen sind Fehler. Paketversionen stehen zentral in `Directory.Packages.props`.

## Release

`scripts/release.sh patch|minor|major|X.Y.Z` prüft den Arbeitsstand (sauber, Branch `master`, auf dem Stand von `origin`), führt Format-Prüfung, Build und Tests aus, setzt das Tag `vX.Y.Z` und pusht es zum Remote `github` (falls vorhanden, sonst `origin`). Das Tag startet den Workflow „Release“ (Image, ZIP-Paket, Release-Notizen). Mit `--dry-run` wird nur angezeigt, was passieren würde; `--skip-checks` überspringt die Prüfungen.
