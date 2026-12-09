# Sprachen

Die Oberfläche gibt es auf Deutsch und Englisch. Die Sprache wählst du oben in der Navigationsleiste (auch auf der Anmeldeseite). Sie gilt für diesen Browser; ohne Auswahl richtet sie sich nach der Browsersprache, Deutsch ist die Rückfallsprache.

## Wo die Texte stehen

- `web/src/i18n/locales/de.json` und `en.json`: alle Texte, nach Bereichen gegliedert (`library.upload`, `projects.trashTitle`, `errors.fileTooLarge` …). Deutsch ist die Ausgangssprache; die Schlüssel sind daraus typisiert, ein falscher Schlüssel im Code ist ein Build-Fehler.
- Werte stehen als `{{name}}` im Text. Zahlen: `{{count, number}}`. Mehrzahl: `datei_one` und `datei_other` mit `count`.
- Ein Test prüft, dass beide Dateien dieselben Schlüssel und Werte haben.

## Meldungen vom Server

Der Server schickt bei Fehlern einen Code mit Werten (`code`, `args` im Problem-Objekt), zum Beispiel `selectionSize` mit `max`. Das Frontend übersetzt ihn über `errors.<code>`. Der deutsche Text im Feld `detail` bleibt als Rückfall für Codes, die ein Client nicht kennt. Dasselbe gilt für:

- Prüfregeln (`NotEmptyValidator`, `MaximumLengthValidator`, `maxTags` …),
- Fehler beim Lesen von Modellen (`stlInvalid`, `threeMfBroken` …), die in anderen Meldungen als Grund eingebettet sind,
- Meldungen zu Importläufen und Warnungen von Druckjobs. Warnungen stehen als JSON-Liste in der Datenbank; ältere Einträge mit Klartext werden unverändert angezeigt.

Neue Fehler im Code: `new AppException(ErrorKind.…, "code", "Deutscher Text", new { wert })` und den Code in beiden Sprachdateien unter `errors` eintragen.

## E-Mails

Die Mail zum Zurücksetzen des Passworts richtet sich nach der Sprache der Anfrage (`Accept-Language`, das Frontend schickt die gewählte Sprache mit). Andere Sprachen als Deutsch und Englisch fallen auf Deutsch zurück.

## Eine Sprache hinzufügen

1. `web/src/i18n/locales/<kürzel>.json` aus `de.json` kopieren und übersetzen.
2. In `web/src/i18n/index.ts` einbinden (`resources` und `languages`).
3. Für E-Mails den Text in `AuthService` ergänzen und die Sprache in `Program.cs` unter `AddSupportedUICultures` eintragen.

## Nicht übersetzt

- Die Adressen der Seiten (`/projekte`, `/einstellungen` …).
- Texte, die der Benutzer selbst eingibt oder die aus Dateien stammen (Namen, Beschreibungen, Tags, Gründe in der Bestandshistorie).
- Der Tag „Duplikat“, den der Import setzt.
