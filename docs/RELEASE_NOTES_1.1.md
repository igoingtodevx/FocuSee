# FocuSee 1.1 update

## Implemented

- Frei skalierbares Overlay mit sichtbarem Resize-Griff im Edit-Modus.
- Breite, Höhe und Position werden lokal gespeichert und beim nächsten Start wiederhergestellt.
- `Start Focus` startet den Timer und aktiviert den Click-Through-Fokus in einem Schritt.
- Pause/Resume über einen globalen Shortcut; auswählbar zwischen `Ctrl+Shift+P`, `Ctrl+Shift+R` und `F3`.
- Drei ruhige Visual Presets: `Ruhig`, `Klar`, `Lesbar`.
- Smart Placement an den vier Ecken des Arbeitsbereichs.
- Die letzten fünf lokalen Aufgaben werden als Recent Tasks angeboten.
- Zeit-Presets `25 min`, `50 min` und `90 min` sowie eigene Dauer.
- Ruhiger Endzustand: Die Focus-Ansicht bleibt sichtbar und zeigt `Erledigt` statt automatisch zurückzuspringen.
- Optionaler End-Sound über das Optionsmenü.
- Sichtbare Produktidentität auf `FocuSee` aktualisiert; der Dateiname `AdhdFocusOverlay.exe` bleibt aus Kompatibilitätsgründen erhalten.
- Focus Mode setzt zusätzlich `WS_EX_NOACTIVATE`, damit der Overlay-HUD keinen Fokus stiehlt.

## Bewusst nicht automatisiert

- Code-Signing ist nicht enthalten, weil dafür ein Windows-Zertifikat/Signatur-Setup benötigt wird.
- Visuelle Windows-Run-QA kann auf dem Linux-Buildhost nicht ausgeführt werden. Der Windows-Build und der Single-File-Publish wurden erfolgreich verifiziert; die finale Interaktion sollte einmal auf Windows geprüft werden.

## Build output

- `publish-focusee/AdhdFocusOverlay.exe`
- SHA-256 wird nach jedem Publish separat im Release-Log ausgegeben.
