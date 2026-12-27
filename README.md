# FocuSee

FocuSee ist ein minimalistischer Windows-Fokus-Timer für Menschen, die eine Aufgabe und die verbleibende Zeit im Blick behalten wollen, ohne dass ein Produktivitäts-Dashboard den Arbeitsplatz übernimmt.

Die App bleibt lokal, läuft als native WPF-Anwendung und wechselt mit einem Shortcut zwischen einem interaktiven Bearbeitungsmodus und einem ruhigen, klick-durchlässigen Fokusmodus.

## Funktionen

- **Start Focus:** Aufgabe, Timerstart und Fokusmodus in einer Aktion.
- **Frei skalierbares Overlay:** Im Bearbeitungsmodus unten rechts am Fenster ziehen. Breite, Höhe und Position werden lokal gespeichert.
- **Echtes Win32 Click-Through:** Im Fokusmodus gehen Mausklicks an das darunterliegende Programm durch (`WS_EX_TRANSPARENT`, `WS_EX_LAYERED`, `WS_EX_NOACTIVATE`).
- **Always on top:** Die Zeit bleibt sichtbar, ohne den aktiven Arbeitsplatz zu blockieren.
- **Globales Umschalten:** `F2` oder `Ctrl+Shift+Space` wechseln zwischen Fokus- und Bearbeitungsmodus.
- **Pause / Resume:** Der globale Pausen-Shortcut ist im Menü auf `Ctrl+Shift+P`, `Ctrl+Shift+R` oder `F3` einstellbar.
- **Ruhiger Endzustand:** Nach Ablauf bleibt die Aufgabe sichtbar, der Status wird zu `Erledigt` und der Fokusmodus bleibt erhalten. Der Sound ist separat abschaltbar.
- **Drei Visual Presets:** `Ruhig`, `Klar` und `Lesbar` verändern nur Kontrast, Transparenz und Lesbarkeit, nicht die Bedienlogik.
- **Smart Placement:** Positionierung an den vier Arbeitsbereich-Ecken plus automatische Begrenzung innerhalb des sichtbaren Arbeitsbereichs.
- **Recent Tasks:** Die letzten fünf lokalen Aufgaben lassen sich aus dem Optionsmenü wieder auswählen.
- **Flexible Zeit:** Presets `25 min`, `50 min`, `90 min`, eigene Dauer sowie `−20` / `+20` und Mausrad.
- **Single-File Binary:** Keine Installation und keine externen NuGet-Pakete notwendig. Einstellungen liegen weiterhin kompatibel unter `%APPDATA%\AdhdFocusOverlay\settings.json`.

## Steuerung

| Aktion | Tastenkürzel / Interaktion |
| :--- | :--- |
| Fokusmodus / Bearbeiten umschalten | `Ctrl + Shift + Space` oder `F2` global |
| Timer starten und Fokus aktivieren | `Start Focus`, `Enter` im Aufgabenfeld |
| Pause / Resume | konfigurierbarer globaler Shortcut, Standard `Ctrl + Shift + P` |
| Fenster verschieben | Linksklick und Ziehen im Bearbeitungsmodus |
| Fenstergröße ändern | Griff unten rechts im Bearbeitungsmodus |
| Aufgabe wiederverwenden | Optionsmenü → `Letzte Aufgaben` |
| Visual Preset / Position | Optionsmenü → `Darstellung` / `Position` |
| Zeit anpassen | `−20`, `+20`, Zeitmenü oder Mausrad über der Anzeige |
| Zurücksetzen | `Reset` |
| Beenden | `×` im Bearbeitungsmodus |

## Schnellstart und Build

### Voraussetzungen

- Windows 10 oder Windows 11 (64-Bit)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### Entwicklungsmodus

```bash
dotnet run --project AdhdFocusOverlay/AdhdFocusOverlay.csproj
```

### Eigenständige Single-File-EXE

Unter Windows:

```bash
dotnet publish AdhdFocusOverlay/AdhdFocusOverlay.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o ./publish
```

Oder `build.bat` ausführen. Die fertige Datei `AdhdFocusOverlay.exe` liegt danach unter `./publish/`. Der Dateiname bleibt aus Kompatibilitätsgründen erhalten; die sichtbare Assembly-Identität lautet `FocuSee`, Version `1.1.0.0`.

Für einen Build auf Linux muss zusätzlich `-p:EnableWindowsTargeting=true` gesetzt werden. Die WPF-Anwendung selbst ist für Windows bestimmt.

## Technischer Kern

- C# / .NET 8
- WPF und XAML
- native `user32.dll`-Interop für globale Hotkeys und Window Styles
- `DispatcherTimer` plus `Stopwatch` für pausierbare, driftarme Sessions
- lokale JSON-Einstellungen mit rückwärtskompatiblen Defaults
- keine externen NuGet-Pakete

## Case Study und Portfolio

Die ausführliche Architektur-Dokumentation liegt unter [`docs/PORTFOLIO_CASE_STUDY.md`](./docs/PORTFOLIO_CASE_STUDY.md). Das Portfolio-Objekt befindet sich unter [`docs/portfolio_entry.ts`](./docs/portfolio_entry.ts).
