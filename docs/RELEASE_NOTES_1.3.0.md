# FocuSee 1.3.0

- **Mit KI strukturieren** erstellt auf Wunsch einen Entwurf aus einem Ziel oder einer Aufgabenliste. Die App rechnet die gewählten Pausen ins Zeitbudget ein.
- **Aufgabe aufteilen** zerlegt die aktuelle Aufgabe. Spätere Schritte bleiben auf dem PC. **Rest neu planen** berücksichtigt nur offene Aufgaben.
- Claude ist vorausgewählt. OpenAI, OpenRouter und NVIDIA NIM stehen ebenfalls zur Auswahl. Modell und API-Key werden je Anbieter verwaltet.
- Einfügen, Speichern und Übernehmen lösen keine API-Anfrage aus. Erst **Vorschlag erstellen** sendet die angezeigten Daten. Erst **Plan starten** beginnt den neuen Ablauf.
- Die kompakte Fokuszeile bleibt klickdurchlässig. F2 öffnet die Bedienung zum Verschieben und Skalieren.

## Installation

Die laufende Version schließen und FocuSee-1.3.0.exe öffnen. Bei der ZIP zuerst entpacken. Die bestehenden Einstellungen werden übernommen. Windows 10 ab 1809 oder Windows 11, x64. Die EXE ist nicht digital signiert.

## Prüfung

Die automatisierten Tests verwenden simulierte Antworten aller vier Anbieter. Ein Windows-Test öffnet die gebaute EXE, prüft die Planansicht und den Einrichtungsdialog und bricht ohne echte Zugangsdaten ab. Die Beispiele zeigen einen simulierten Vorschlag. Die Verfügbarkeit konkreter Modelle hängt vom API-Konto ab.
