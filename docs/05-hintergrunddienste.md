# Phase 1.5: Hintergrunddienste

## Vorschaubilder
- Der Server erzeugt fehlende Vorschaubilder selbst, auch ohne offenen Browser (eigener Software-Renderer,
  keine Grafikkarte nötig). 384 × 384 Pixel, Ansicht wie im Browser.
- Dateien bis `THUMBNAIL_MAX_MB` (256). Vorhandene Bilder, etwa aus 3MF-Dateien, bleiben.
- Nicht darstellbare Dateien werden vermerkt und nicht erneut versucht. Nicht lesbare (z. B. NAS nicht
  erreichbar) kommen in der nächsten Runde wieder dran.

## Ressourcen
- Kerne und Arbeitsspeicher werden beim Start ermittelt (Grenzen des Containers gelten) und im Log genannt.
- Alle Dienste teilen sich ein Speicherbudget (`WORKER_MEMORY_PERCENT`). Wer eine Datei laden will, wartet,
  bis genug frei ist.

## Anzeige
Während im Hintergrund gearbeitet wird, steht unter der Navigation der Fortschritt; die Bibliothek
aktualisiert sich dabei selbst.
