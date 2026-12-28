# FocuSee

[Windows x64 herunterladen](https://github.com/igoingtodevx/FocuSee/releases/latest) · [Portfolio](https://sejerlaenner.tech/tools/fococ) · [Neues in 1.4.0](docs/RELEASE_NOTES_1.4.0.md)

FocuSee ist ein portabler Fokus-Timer für Windows 10 ab Version 1809 und Windows 11 (x64). In der schwebenden Zeile bleiben Aufgabe und Restzeit sichtbar. Mausklicks erreichen das Programm darunter.

## Schnellstart

1. ZIP entpacken und eine laufende ältere FocuSee-Version beenden. Die Programme verwenden dieselben Einstellungen und Tastenkürzel.
2. FocuSee-1.4.0.exe öffnen. Diese Version hat keine digitale Signatur.
3. Im Tab **Timer** eine Aufgabe schreiben und Enter drücken. Für einen ganzen Plan den Text inklusive Zeiten mit **Strg+V** einfügen. FocuSee öffnet den erkannten Plan zur Vorschau. Einfügen startet keinen Timer.
4. Zeiten prüfen und bei Bedarf Pausen wählen. Den Ablauf mit **Plan starten** oder **Strg+Enter** starten. Danach wechseln Aufgaben und Pausen automatisch.

Ein kopierter Screenshot lässt sich ebenfalls mit Strg+V einfügen. FocuSee versucht die Texterkennung lokal über Windows. Das Ergebnis erscheint immer zuerst zur Kontrolle im Plan. Bei fehlender Windows-Texterkennung oder einem ungeeigneten Bild den Text einfügen. Bild-URLs werden nicht heruntergeladen.

## Optionale KI-Planung

Manuelle Pläne, der Timer und die Windows-Texterkennung funktionieren ohne API-Key.

1. Im Reiter **Plan** ein Ziel eingeben, etwa „Ein kurzes Video über Stadtgärten vorbereiten“. Die Pause zwischen den Aufgaben einstellen.
2. **Mit KI strukturieren** wählen. Beim ersten Mal den Dienst auswählen, die Modell-ID prüfen und bei Bedarf einen eigenen API-Key speichern. Das geht auch unter **… → KI einrichten**.
3. Energie und Zeitbudget wählen. Ein leeres Budget lässt das Modell schätzen. Ein festes Budget enthält die Pausen. Bei 60 Minuten und vier Schritten mit jeweils fünf Minuten zwischen den Schritten bleiben 45 Minuten Arbeitszeit.
4. **Vorschlag erstellen** sendet die Anfrage. Den Entwurf bearbeiten, verwerfen oder **In Plan übernehmen** wählen. Auch jetzt läuft noch kein neuer Timer.
5. Mit **Plan starten** oder **Strg+Enter** beginnen.

![KI-Planung mit 60 Minuten Zeitbudget und bearbeitbarem Beispielvorschlag](docs/images/planning.webp)

### Anbieter auswählen

| Bereich | Auswahl |
| --- | --- |
| Cloud | Claude (Standard), OpenAI, OpenRouter, NVIDIA NIM, Google Gemini, DeepSeek, Grok (xAI), Mistral AI, Groq, Cerebras, Cohere, Fireworks AI, Hugging Face, Kimi (Moonshot), Together AI und Z.ai |
| Lokal | Ollama (11434), LM Studio (1234), llama.cpp (8080) und vLLM (8000) |
| Eigene API | Mehrere eigene Profile mit Name, Endpunkt, API-Format, Modell-ID und optionalem Key |

**Lokal** – Starte deinen Modellserver, wähle den passenden Dienst und klicke auf **Modelle laden**. Diese Abfrage liest die Modellliste über GET /v1/models vom lokalen Server. Du kannst die ID auch direkt eingeben. FocuSee installiert keine Modelle. Ob ein lokaler Server selbst externe Dienste aufruft, hängt von seiner Konfiguration ab.

**Eigene API** – Wähle **Neues Profil**, vergib einen Namen und gib die URL des Dienstes ein. Für einen anderen lokalen Port funktioniert zum Beispiel http://127.0.0.1:9000/v1. Bei einer Basis-URL bis /v1 ergänzt die App den jeweiligen Pfad. Für andere Pfade gib den vollständigen Endpunkt an. URLs dürfen keine eingebetteten Zugangsdaten, Query-Parameter oder Fragmente enthalten. Nur auf dem eigenen PC ist auch HTTP möglich. Verwende ausschließlich vertrauenswürdige Ziele.

| Format | Pfad ab /v1 | Authentifizierung mit Key |
| --- | --- | --- |
| Chat Completions mit max_tokens | /chat/completions | Bearer |
| Chat Completions mit max_completion_tokens | /chat/completions | Bearer |
| OpenAI Responses | /responses | Bearer |
| Anthropic Messages | /messages | x-api-key |
| Azure OpenAI v1 | /chat/completions | api-key |

Für Azure verwende die Ressourcen-URL bis /openai/v1 und den Deploymentnamen als Modell-ID. Endpunkt und Format eines gespeicherten Profils sind fest. Bei einem Wechsel legst du ein neues Profil an. Ein Dienst mit anderem Datenformat oder anderer Authentifizierung benötigt ein passendes Gateway.

Die [Voreinstellungen und Endpunkte](AdhdFocusOverlay/Core/Services.cs) sind im Quellcode einsehbar. Die Verfügbarkeit der vorgeschlagenen Modelle hängt vom Dienst und deinem Konto ab.

Die Modell-ID lässt sich pro Anbieter ändern. Das gewählte Textmodell muss die jeweilige API unterstützen und JSON ausgeben können. Eine Anfrage verarbeitet bis zu 12.000 Zeichen und liefert höchstens 32 Schritte. Das optionale Gesamtbudget beträgt 1 bis 1.440 Minuten. Ein unpassender oder unvollständiger Vorschlag wird abgewiesen. Eigene Zeiten im Entwurf kannst du anschließend frei ändern.

### Wenn sich der Plan ändert

- **… → Aufgabe aufteilen** funktioniert im Einzeltimer und bei der aktuellen Aufgabe eines Plans. Zwischen den Teilschritten fügt FocuSee keine zusätzlichen Pausen ein. Die folgenden Aufgaben und ihre Übergänge bleiben lokal erhalten.
- **… → Rest neu planen** berücksichtigt die offenen Aufgaben. Während einer geplanten Pause beginnt der neue Entwurf mit der nächsten Aufgabe. Die laufende Pause entfällt beim Ersetzen.
- Während der Bearbeitung ruht die aktive Aufgabenliste. Abbrechen stellt den vorherigen Laufzustand wieder her. Übernehmen ersetzt die Liste durch einen Entwurf. Ein laufender Einzeltimer bleibt bis zur Bestätigung des Planstarts aktiv.

### Daten und Kosten

Die App speichert Keys getrennt in der Windows-Anmeldeinformationsverwaltung unter FocuSee/API. Unter **… → KI einrichten** kannst du den jeweiligen Key ersetzen oder löschen. Die lokalen Einstellungen enthalten den gewählten Dienst, die Modell-IDs und bei eigenen Profilen auch Namen, URLs und API-Formate. Keys gehören ausschließlich ins Key-Feld.

Erst **Vorschlag erstellen** sendet den sichtbaren Eingabetext, die Planungsvorgaben und das gewählte Modell an den gewählten Dienst. Bei Screenshots wird ausschließlich der erkannte Text verwendet. Die API kann Kosten verursachen. Anbieterwechsel erfolgen manuell. Es gibt keine automatischen Wiederholungen. Ein Abbruch kann eine bereits eingegangene Anfrage beim Anbieter nicht zurücknehmen.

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

Die erzeugte Datei heißt aus Kompatibilitätsgründen AdhdFocusOverlay.exe und kann für die Auslieferung in FocuSee-1.4.0.exe umbenannt werden. Die Skripte run.bat, build.bat und Start_Overlay.bat verwenden den bisherigen Namen.

Die Tests laufen auch unter Linux. Die Zeitmessung nutzt den monotonen Zeitgeber von .NET. Der Dispatcher aktualisiert die Anzeige alle 200 ms. Bei Verzögerungen rechnet der Ablauf bereits vergangene Zeit auf die folgenden Phasen an, auch wenn mehrere Phasen abgelaufen sind. Manuelles Anhalten setzt die Zeitmessung aus.

Die Windows-CI prüft zusätzlich die eigenständige EXE per UI Automation. Die Provider-Tests verwenden lokale HTTP-Testantworten und benötigen keine Keys. Historische Entwürfe der Portfoliotexte stehen unter docs/archive.
