# FocuSee 1.2

- Ein Textplan startet im Timer direkt. Der Reiter Plan erlaubt Kontrolle, Korrekturen und optionale Pausen.
- Windows kann den Text aus einem kopierten Screenshot auslesen. Vor dem Start bleibt das Ergebnis bearbeitbar.
- Die Fokusansicht ist eine einzelne, größenangepasste Zeile mit Restzeit, Fortschrittsring, Titel und der aktuellen Position im Plan.
- F2 kehrt zur aktiven Aufgabenliste zurück. Laufende Aufgaben und Pausen lassen sich anhalten oder überspringen.
- Störende Übergänge durch falsche Zeitmessung bei verzögerter Anzeige werden durch Übernahme der verstrichenen Zeit in die nächste Phase vermieden.
- Die bisherigen Tastenkürzel und lokalen Einstellungen bleiben nutzbar. Die Anwendung verhindert den Wechsel in einen nicht mehr bedienbaren Fokusmodus, falls beide globalen Umschalter nicht registriert werden können.

## Prüfumfang

60 automatisierte Prüfungen für Planimport, Zeitgrenzen, ungültige Zeilen, Pausen, Wechsel, Anhalten, Überspringen, Neustart und unterschiedlich große Zeitschritte. Release-Build und Veröffentlichung als eigenständige Windows-x64-Datei mit dem SDK 8.0.428.

Interaktive Prüfung unter Wine 10 mit virtueller Anzeige und Ersatzschriftarten. Geprüft wurden unter anderem der Text aus dem Beispiel, das Verkleinern der sichtbaren Zeile, die Tastenkürzel und Klickdurchleitung über einem Editor. Die Originaldarstellung mit Segoe UI kann leicht abweichen. Ein Lauf auf einem nativen Windows-Desktop einschließlich erfolgreicher Windows-OCR steht noch aus. Die EXE ist nicht digital signiert.
