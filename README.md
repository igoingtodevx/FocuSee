# FocuSee 1.2.1

FocuSee ist ein portabler Fokus-Timer für Windows 10 ab Version 1809 und Windows 11 (x64). In der schwebenden Zeile bleiben Aufgabe und Restzeit sichtbar. Mausklicks erreichen das Programm darunter.

## Schnellstart

1. ZIP entpacken und eine laufende ältere FocuSee-Version beenden. Die Programme verwenden dieselben Einstellungen und Tastenkürzel.
2. FocuSee-1.2.1.exe öffnen. Diese Version hat keine digitale Signatur.
3. Im Tab **Timer** eine Aufgabe schreiben und Enter drücken. Für einen ganzen Plan den Text inklusive Zeiten mit **Strg+V** einfügen. FocuSee öffnet den erkannten Plan zur Vorschau. Einfügen startet keinen Timer.
4. Zeiten prüfen und bei Bedarf Pausen wählen. Den Ablauf mit **Plan starten** oder **Strg+Enter** starten. Danach wechseln Aufgaben und Pausen automatisch.

Ein kopierter Screenshot lässt sich ebenfalls mit Strg+V einfügen. FocuSee versucht die Texterkennung lokal über Windows. Das Ergebnis erscheint immer zuerst zur Kontrolle im Plan. Bei fehlender Windows-Texterkennung oder einem ungeeigneten Bild den Text einfügen. Bild-URLs werden nicht heruntergeladen.

## Zeitangaben und Pausen

Eine Zeile pro Aufgabe genügt. Die Nummerierung ist optional.

```text
PLAN:

1.) YouTube Skripte researchen -> 20 Minuten
2.) Nischenforen scrapen lassen -> 10 Minuten
3.) Selbst Reddit durch suchen-> 20-30 Minuten
4.) ???
```

- Der Plan erkennt unter anderem „Mails 10 min“, „Entwurf → 25“, „Telefonat (15m)“ und „Lesen 1 h“. Eine Aufgabe dauert 1 bis 720 Minuten.
- Für Spannen gilt die Mitte, auf ganze Minuten aufgerundet. Im Beispiel ergeben sich 20, 10 und 25 Minuten. Im Tab Plan kann man die Spanne vor dem Start durch die gewünschte Zahl ersetzen.
- Leere Zeilen und die Überschrift PLAN werden ignoriert. Reine Platzhalter wie „???“ entfallen mit Hinweis. Andere unklare Zeilen erfordern eine Korrektur im Plan.
- Standardmäßig sind Pausen aus. Die zuletzt eingestellte Dauer wird beim nächsten Einfügen vorgeschlagen. Zwei Pausen von 5 Minuten verlängern den Beispielplan von 55 auf 65 Minuten.
- Eine eigene Zeile „Pause → 3 min“ zwischen zwei Aufgaben ersetzt die Standardpause an dieser Stelle. „Pause → 0 min“ lässt sie einmalig aus. Nach der letzten Aufgabe gibt es keine Pause.
- Im Fokus zeigt der Ring den verbleibenden Anteil des laufenden Timers. Die Pause trägt einen goldenen Ring und nennt die nächste Aufgabe. Nach dem letzten Timer steht dort „Fertig“.

## Steuerung

| Aktion | Bedienung |
| --- | --- |
| Einzeltimer starten | Enter im Aufgabenfeld |
| Plan einfügen und prüfen | Strg+V im Tab Timer oder Plan |
| Plan starten | Schaltfläche Plan starten oder Strg+Enter |
| Plan oder Bedienung wieder einblenden | F2 oder Strg+Umschalt+Leertaste |
| Anhalten und fortsetzen | Strg+Umschalt+P, im Menü auch Strg+Umschalt+R oder F3 |
| Früher fertig oder Pause kürzen | F2 und Überspringen oder Pause beenden |
| Zum Plantext zurück | Plan ändern beendet nach Bestätigung den laufenden Plan |
| Einzelzeit ändern | Auf die Uhr klicken, ±20 oder Mausrad, mit Strg in Fünferschritten |
| Position und Größe | Im Editor oben ziehen und unten rechts skalieren |
| Darstellung, Ton, letzte Einzelaufgaben | Menü mit den drei Punkten |
| Beenden | × im Editor |

Die Darstellung „Ruhig“ ist 30, „Klar“ 36 und „Lesbar“ 42 geräteunabhängige Pixel hoch. Ein langer Titel wird in der Zeile gekürzt. Im aufgeklappten Plan zeigt der Mauszeiger den ganzen Titel als Tooltip. Falls beide globalen Umschalter belegt sind, bleibt die Bedienung zugänglich.

## Daten

Unter `%APPDATA%\AdhdFocusOverlay\settings.json` speichert FocuSee die Einzelaufgabe, die letzten fünf verwendeten Einzelaufgaben, die Zeit, Pausendauer, Fenstermaße, Position und Optionen. Die Planliste und das Bild werden nicht in die Einstellungen geschrieben. Beim Beenden gehen der aktuelle Plan und sein Fortschritt verloren. Das Programm liest die Zwischenablage nur beim Einfügen.

## Entwicklung

Das Projekt verwendet C#, WPF, .NET 8, Win32 und die Windows-SDK-Projektion für lokale Texterkennung. Für den Build benötigt man das .NET 8 SDK. Die eigenständige EXE bringt die .NET-Laufzeit mit.

```sh
dotnet run --project Tests -c Release
dotnet publish AdhdFocusOverlay -c Release -r win-x64 --self-contained true -p:EnableWindowsTargeting=true -p:DebugType=None -p:DebugSymbols=false -o publish
```

Die erzeugte Datei heißt aus Kompatibilitätsgründen AdhdFocusOverlay.exe und kann für die Auslieferung in FocuSee-1.2.1.exe umbenannt werden. Die Skripte run.bat, build.bat und Start_Overlay.bat verwenden den bisherigen Namen.

Die Tests laufen auch unter Linux. Die Zeitmessung nutzt den monotonen Zeitgeber von .NET. Der Dispatcher aktualisiert die Anzeige alle 200 ms. Bei Verzögerungen rechnet der Ablauf bereits vergangene Zeit auf die folgenden Phasen an, auch wenn mehrere Phasen abgelaufen sind. Manuelles Anhalten setzt die Zeitmessung aus.

Der Vorgänger ist FocuSee 1.1 aus dem lokalen Quellarchiv. Historische Portfolio-Texte und Screenshots im ursprünglichen Projekt beschreiben ältere Fassungen.
