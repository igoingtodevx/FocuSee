using AdhdFocusOverlay;

int checks = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    checks++;
}
const string example = """
PLAN:

1.) YouTube Skripte researchen -> 20 Minuten
2.) Nischenforen scrapen lassen -> 10 Minuten
3.) Selbst Reddit durch suchen-> 20-30 Minuten
4.) ???
""";
var plan = PlanParser.Parse(example.ReplaceLineEndings("\r\n"), 5);
Check(plan.CanStart && plan.Tasks.Count == 3 && plan.Notes.Count == 2, "Screenshot mit Platzhalter und Spanne");
Check(plan.Tasks[0] == new FocusTask("YouTube Skripte researchen", 20, 5), "Erste Aufgabe");
Check(plan.Tasks[1] == new FocusTask("Nischenforen scrapen lassen", 10, 5), "Zweite Aufgabe");
Check(plan.Tasks[2] == new FocusTask("Selbst Reddit durch suchen", 25), "Keine Schluss-Pause");
Check(plan.TotalMinutes == 65 && PlanParser.Parse(example, 0).TotalMinutes == 55, "Gesamtdauer");
foreach (string line in new[] {"• Mails → 10 min", "1. Mails - 10 Minuten", "Mails (10m)", "- Mails: 10", "Mails->10",
                            "1) Mails 10MIN.", "Mails 5 – 15 min", "Mails → 5 bis 15 Minuten", "  Mails\t10 minutes"})
{
    var p = PlanParser.Parse(line, 5);
    Check(p.CanStart && p.Tasks.Single() == new FocusTask("Mails", 10), line);
}
foreach (string bad in new[] {"", "PLAN:\n???", "Thema 2026", "Fehlt", "Pause 5min", "Lesen 1m\nPause 4 min", "→ 15 min", "A -> 721 min", "A 0m", "A -5 min", "A 5-2 Minuten", "A 12-13 h", "A 1,5 min", "A 99999999999999999m", "A 5min\nB ohne Zeit", "A 2 min\nPause 1min\nPause 2min\nB 1h"})
    Check(!PlanParser.Parse(bad, 2).CanStart, "Ungültig akzeptiert: " + bad);
var special = PlanParser.Parse("Teil 2: 1h\nPause 3 min\nB 1m\nC 45 min", 5);
Check(special.TotalMinutes == 114 && special.Tasks[0].BreakAfter == 3 && special.Tasks[1].BreakAfter == 5, "Pausen je Übergang");
Check(PlanParser.Parse("A 2m\nPause 0 min\nB 1m\nC 1m", 5).TotalMinutes == 9, "Einzelne Pause weglassen");
Check(PlanParser.Parse("1 . ) Thema - > 5 Minuten", 0).Tasks.Single() == new FocusTask("Thema", 5), "Leerzeichen aus der OCR");
Check(PlanParser.Parse("Thema 1–2 h", 0).Tasks.Single().Minutes == 90, "Spanne in Stunden");
Check(PlanParser.Parse("Thema 10–15 min", 0).Tasks.Single().Minutes == 13, "Halbe Minuten aufrunden");
Check(PlanParser.Parse("Plan:\rSchreiben → 5m\rLesen → 3m", 2).TotalMinutes == 10, "Mac-Zeilenumbrüche");
Check(!PlanParser.Parse("A 1m\nPause 0–10 min\nB 1m", 0).CanStart, "Unzulässige Pausenspanne");
Check(!PlanParser.Parse(new string('8', 30000) + "h", 0).CanStart, "Lange Zahlenfolge");
Check(PlanParser.Parse("Kapitel 7 15 min", 5).Tasks.Single().Title == "Kapitel 7", "Zahl im Aufgabentitel");
Check(PlanParser.Parse("2.) Testen — 10 min\n2.) Testen — 10 min", 0).Tasks.Count == 2, "Wiederholungen behalten");
var clock = new FakeClock();
var run = new FocusSession(plan.Tasks, clock);
run.Start();
clock.Pass(0.2);
Check(!run.Tick() && run.Readout == "20:00", "Aufrunden auf angefangene Sekunden");
clock.Pass(1199.8);
Check(run.Tick() && run.IsBreak && run.Readout == "05:00" && run.DisplayIndex == 1 && run.DisplayTitle == plan.Tasks[1].Title, "Pause mit Ausblick");
clock.Pass(10);
run.Pause();
clock.Pass(1000);
Check(!run.Tick() && run.Readout == "04:50", "Anhalten während der Pause");
run.Start();
clock.Pass(291);
Check(run.Tick() && !run.IsBreak && run.Index == 1 && run.Readout == "09:59", "Überlauf in nächste Aufgabe");
clock.Pass(900);
Check(run.Tick() && run.Index == 2 && run.Readout == "24:59", "Mehrere Phasen übersprungen");
clock.Pass(1499);
Check(run.Tick() && run.Finished && !run.Running && !run.IsBreak && run.Readout == "00:00", "Genau ein Ende");
Check(!run.Tick(), "Kein wiederholtes Ende");
run.Reset();
run.Skip();
Check(run.IsBreak && !run.Running && run.Readout == "05:00", "Pausiert überspringen");
run.Start();
run.Skip();
Check(run.Running && run.Readout == "10:00", "Pause überspringen");
var noBreak = new FocusSession(PlanParser.Parse(example, 0).Tasks, clock);
noBreak.Start();
clock.Pass(1200);
Check(noBreak.Tick() && noBreak.Index == 1 && !noBreak.IsBreak && noBreak.Readout == "10:00", "Direkter Wechsel");
clock.Pass(90000);
Check(noBreak.Tick() && noBreak.Finished && !noBreak.Running, "Sehr später Tick");
var single = new FocusSession([new("Test", 720)], clock);
Check(single.Readout == "12:00:00", "Lange Aufgabe");
single.Start();
clock.Pass(43199.5);
single.Pause();
Check(single.Readout == "00:01" && !single.Running, "Stopp ohne UI-Tick");
single.Start();
clock.Pass(.5);
Check(single.Tick() && single.Finished, "Einzeltimer");
foreach (int step in new[] { 137, 200, 2017, 37919, 188000, 5000000 })
{
    var variable = new FocusSession(plan.Tasks, clock);
    variable.Start();
    int total = plan.TotalMinutes * 60000;
    for (int passed = 0; passed < total; passed += step)
    {
        if (variable.Finished) throw new Exception("Zu früh beendet");
        clock.PassMilliseconds(Math.Min(step, total - passed));
        variable.Tick();
    }
    Check(variable.Finished && variable.Remaining == TimeSpan.Zero, $"Tick-Abstand {step} ms");
}
await PlanningTests.Run(Check);
WindowsCredentials.Run(Check);
Console.WriteLine($"{checks} Prüfungen erfolgreich.");

sealed class FakeClock : TimeProvider
{
    private long _ticks;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => _ticks;
    public void PassMilliseconds(int value) => _ticks += value * TimeSpan.TicksPerMillisecond;
    public void Pass(double seconds) => _ticks += TimeSpan.FromSeconds(seconds).Ticks;
}
