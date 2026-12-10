# Neues Release erstellen

Ein Release entsteht, indem du auf GitHub einen Tag `v<version>` pushst. Der Workflow `.github/workflows/release.yml` baut daraus das Docker-Image (amd64 und arm64) für `ghcr.io`, das Installationspaket `printlib-<version>.zip` und das GitHub-Release.

## Einmalig

- Das Repository liegt auf GitHub (`github` als Remote) und der Workflow `release.yml` ist dort auf dem Branch `master` bzw. `main` vorhanden.
- Unter *Settings → Actions → General → Workflow permissions* steht *Read and write permissions*.
- Nach dem **ersten** Release: *Packages → printlib → Package settings → Change visibility → Public*. Sonst können andere das Image nicht laden.

## Bei jedem Release

1. **Stand prüfen.** Alles Gewünschte ist committed, und der CI-Lauf auf GitHub (Reiter *Actions*) ist grün.

   ```sh
   git status
   git pull origin master
   git push github master
   ```

2. **Version wählen.** `vMAJOR.MINOR.PATCH`, zum Beispiel `v1.0.1` (Fehlerkorrektur), `v1.1.0` (neue Funktion), `v2.0.0` (inkompatible Änderung). Ein Zusatz wie `v1.0.0-rc1` ist ein Testrelease.

3. **Tag setzen und pushen.** Erst der Push des Tags startet den Workflow.

   ```sh
   git tag v1.0.1
   git push github v1.0.1
   ```

4. **Workflow abwarten.** Auf GitHub unter *Actions* läuft *Release*. Die Arm-Variante wird emuliert und dauert einige Minuten.

5. **Ergebnis prüfen.**
   - Unter *Releases* gibt es `v1.0.1` mit dem Anhang `printlib-1.0.1.zip`.
   - Unter *Packages* gibt es das Image mit den Tags `1.0.1` und `latest`.

6. **Release-Text anpassen** (optional): *Releases → Edit* und beschreiben, was neu ist.

7. **Installation testen** auf einer frischen Maschine: Zip laden, entpacken, `./install.sh`, anmelden.

## Wenn etwas schiefgeht

- **Der Workflow startet nicht:** Der Tag zeigt auf einen Commit, in dem `release.yml` noch nicht existiert. Tag löschen und neu setzen:

  ```sh
  git tag -d v1.0.1
  git push github :refs/tags/v1.0.1
  git tag v1.0.1
  git push github v1.0.1
  ```

- **Der Workflow ist rot:** Im Lauf auf das fehlgeschlagene Teil klicken und das Protokoll lesen. Danach den Fehler beheben, den Tag wie oben löschen, neu setzen und pushen. Ein halb fertiges Release auf GitHub vorher löschen.
- **Das Image lässt sich nicht laden (`denied`):** Das Paket ist noch nicht auf *Public* gestellt.
- **Testrelease aufräumen:** Release auf GitHub löschen, dann den Tag (siehe oben) und die Paketversion unter *Packages*.
