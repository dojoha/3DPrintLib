# Phase 1.1: Benutzer und Authentifizierung

## Verhalten
- Rollen `Admin` und `User`. Der erste Admin entsteht beim Start aus `ADMIN_EMAIL` und `ADMIN_PASSWORD`,
  solange es keinen aktiven Admin gibt. Ein vorhandener Admin wird nie überschrieben.
- Die Registrierung ist standardmäßig aus (`REGISTRATION_ENABLED`). Der Admin legt Benutzer an,
  sperrt, löscht, vergibt Admin-Rechte und setzt Passwörter.
- Sich selbst kann ein Admin weder sperren, löschen noch herabstufen.
- Passwörter: 10 bis 128 Zeichen, ohne Zeichenklassen-Zwang, gehasht durch ASP.NET Core Identity.

## Sitzungen
| Token | Lebensdauer | Ablage |
|---|---|---|
| Access-Token (JWT) | 15 Minuten | nur im Arbeitsspeicher des Browsers |
| Refresh-Token | 14 Tage | Cookie (HttpOnly, SameSite=Strict, `Secure` bei HTTPS); in der Datenbank nur als Hash |

- Jede Nutzung ersetzt das Refresh-Token. Taucht ein ersetztes Token nach mehr als 10 Sekunden erneut auf,
  endet die gesamte Anmeldung.
- Sperren, Löschen, Rollen- und Passwortänderungen wirken sofort, weil jedes Access-Token gegen das Konto
  geprüft wird.

## Schutz gegen Ausprobieren
- Fünf Fehlversuche sperren ein Konto für 5 Minuten.
- Anmeldung, Registrierung und Passwort-Endpunkte: 20 Anfragen je Minute und IP-Adresse.
- Anmeldung und "Passwort vergessen" verraten nicht, ob eine Adresse existiert. Die Registrierung tut es,
  wenn sie eingeschaltet ist.

## E-Mail
Ohne `SMTP_HOST` steht die Nachricht samt Reset-Link im Protokoll. Wer die Protokolle lesen kann, kann damit
Konten übernehmen; für den Betrieb mit mehreren Benutzern SMTP einrichten. `PUBLIC_URL` muss stimmen.

## Reverse-Proxy
Hinter einem Proxy `TRUSTED_PROXIES` setzen. Sonst fehlt dem Cookie das `Secure`-Attribut und alle Benutzer
teilen sich eine IP-Adresse für die Begrenzung.

## API
| Methode und Pfad | Zugriff |
|---|---|
| `GET /api/auth/config`, `POST /api/auth/{register,login,refresh,logout,forgot-password,reset-password}` | offen |
| `POST /api/auth/change-password` | angemeldet |
| `GET/POST /api/users`, `PUT/DELETE /api/users/{id}`, `PUT /api/users/{id}/password` | Admin |

Alle anderen Endpunkte verlangen standardmäßig eine Anmeldung. Fehler kommen als ProblemDetails (RFC 9457).

## Neue Migration anlegen
```bash
dotnet tool restore
dotnet ef migrations add <Name> -p src/PrintLib.Infrastructure -s src/PrintLib.Infrastructure -o Persistence/Migrations
```

## Noch offen
Die Freigabe von Modell-Verzeichnissen je Benutzer ([ADR 0003](adr/0003-datei-speicherkonzept.md)) folgt mit dem
Verzeichnis-Import.
