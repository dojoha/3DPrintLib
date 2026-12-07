# ADR 0001: Technologie-Stack

- Status: angenommen
- Datum: 2026-12-07

## Kontext
Die Anwendung wird als Open-Source-Projekt veröffentlicht und selbst gehostet. Der Stack ist weitgehend vorgegeben.

## Entscheidung
| Bereich | Wahl |
|---|---|
| Backend | C#, ASP.NET Core Web API (Controller), .NET 10 LTS |
| ORM | EF Core 10 mit `Microting.EntityFrameworkCore.MySql` |
| Datenbank | MariaDB 12.3 LTS |
| Frontend | React, TypeScript, Vite; Auslieferung als statische Dateien durch das Backend |
| Auth | ASP.NET Core Identity, JWT-Access- und Refresh-Tokens |
| Validierung / Logging | FluentValidation, Serilog (Konsole) |
| Tests | xUnit v3, FluentAssertions 7.x, Testcontainers; Vitest, React Testing Library |

## Abweichungen und Einschränkungen
- **Datenbank-Provider:** Vorgesehen war `Pomelo.EntityFrameworkCore.MySql`. Die neueste Version (9.0.0) verlangt
  EF Core 9.0.x, das nicht mehr unterstützt wird. Der Fork von Microting folgt EF Core 10. Er wird nur in
  `PrintLib.Infrastructure` referenziert. Sobald Pomelo EF Core 10 unterstützt, ist ein Wechsel zu prüfen.
- **FluentAssertions** bleibt auf 7.x (Apache 2.0). Ab 8.0 gilt eine kommerzielle Lizenz.
- **TypeScript 6.0** und **ESLint 9**, weil `typescript-eslint` TypeScript 7 und `eslint-plugin-jsx-a11y`
  ESLint 10 noch nicht unterstützen.

## Folgen
Die Abhängigkeit von einem Fork ist ein Wartungsrisiko. Integrationstests gegen eine echte MariaDB sichern
Provider-Wechsel und -Updates ab.
