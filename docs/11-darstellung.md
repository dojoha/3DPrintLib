# Darstellung (Themes)

Unter **Einstellungen → Darstellung** lässt sich das Aussehen der Oberfläche wählen und verwalten.

- **Mitgeliefert:** Blueprint (Standard), Tageslicht (hell), Graphit (dunkel, ohne Gitter), Bauplan Beige (hell, Papier und Tinte), Unix-Workstation (CDE) und Hoher Kontrast. Die Unix-Workstation ist ein Stil im Look der Common Desktop Environment der 1990er: sandfarbene Fenster mit Bevel-Rahmen und teal Titelleiste auf blaugrauem Desktop, Menü als Reihe erhabener Schaltflächen, versenkte Eingabefelder, Tabellen nur mit Linien unter den Zeilen.
- **Wechseln:** „Verwenden“ übernimmt das Theme sofort, ohne Neuladen.
- **Eigenes Theme:** „Eigenes Theme anlegen“ startet mit einer Kopie des aktiven Themes. Einstellbar sind Name, Grundhelligkeit (hell/dunkel, für Eingabefelder und Scrollleisten des Browsers), das Zeichengitter und neun Farben (Hintergrund, Flächen und Reiter, Eingabefelder, Text, gedämpfter Text, Linien, Akzent, Links, Markierung). Während der Bearbeitung ist die Vorschau live; „Abbrechen“ stellt das vorherige Aussehen wieder her.
- **Duplizieren, Bearbeiten, Löschen:** Mitgelieferte Themes bleiben unverändert, sie lassen sich nur duplizieren.
- **Export und Import:** „Exportieren“ lädt das Theme als `.theme.json`; dessen Text lässt sich unter „Theme importieren“ einfügen. Unvollständige oder fehlerhafte Texte werden abgelehnt.

Die Themes werden im Browser gespeichert (Local Storage) und gelten pro Browser, nicht pro Konto. Die Oberfläche setzt sie als CSS-Variablen (`--paper`, `--ink`, `--accent` …); die Logik steht in `web/src/theme.ts` und wird vor dem ersten Rendern angewendet, damit nichts aufblitzt.
