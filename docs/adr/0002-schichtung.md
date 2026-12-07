# ADR 0002: Schichtung

- Status: angenommen
- Datum: 2026-12-07

## Entscheidung
Vier Projekte, Abhängigkeiten zeigen nach innen:

```
PrintLib.Api ──► PrintLib.Application ──► PrintLib.Domain
     │                    ▲
     └──► PrintLib.Infrastructure
```

- **Domain:** Entities, Value Objects, fachliche Regeln. Keine Paketabhängigkeiten.
- **Application:** Use Cases und Services, Schnittstellen für Persistenz, Dateisystem und Parser
  (z. B. `IModelFileParser`), Validierung.
- **Infrastructure:** EF Core, Identity, Dateisystem, Parser, E-Mail, Hintergrunddienste (Hosting).
- **Api:** Controller, DTOs, Authentifizierung, ProblemDetails, Composition Root. Keine Geschäftslogik.

## Folgen
- Ein späterer MCP-Server nutzt `Application` und `Infrastructure` und dupliziert keine Logik.
  Services lesen den aktuellen Benutzer deshalb über eine Schnittstelle, nicht aus dem `HttpContext`.
- Neue Dateiformate sind zusätzliche `IModelFileParser`-Implementierungen in der DI-Registrierung.
- "In Slicer öffnen" wird später ein eigener Dienst mit Schnittstelle in `Application`.
