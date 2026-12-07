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
