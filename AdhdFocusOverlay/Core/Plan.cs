using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AdhdFocusOverlay;

public sealed record FocusTask(string Title, int Minutes, int BreakAfter = 0);

public sealed record Plan(IReadOnlyList<FocusTask> Tasks, IReadOnlyList<string> Notes, bool NeedsReview)
{
    public int TotalMinutes => Tasks.Sum(task => task.Minutes + task.BreakAfter);
    public bool CanStart => Tasks.Count > 0 && !NeedsReview;
}

public static class PlanParser
{
    public const int MaxMinutes = 720;
    public const int MaxLength = 32000;
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;
    private static readonly Regex Prefix = new(@"^\s*(?:\d{1,4}\s*(?:\.\s*\)?|\)|:)|[•*–—-])\s*", Options);
    private static readonly Regex Duration = new(
        @"(?<from>[0-9]+)(?:\s*(?:[-‐‑–—−]|bis)\s*(?<to>[0-9]+))?\s*(?<unit>minuten?|mins?|m|minutes?|h|std|stunden?|hours?)?\.?\s*[\])]?[\s.!]*$", Options);
    private static readonly Regex Separator = new(@"(?:[-–—=]+\s*>|[→➜⟶⇒:|–—-])\s*$", Options);

    public static Plan Parse(string text, int breakMinutes)
    {
        if (breakMinutes is < 0 or > MaxMinutes || text.Length > MaxLength)
            throw new ArgumentOutOfRangeException(text.Length > MaxLength ? nameof(text) : nameof(breakMinutes));

        var tasks = new List<FocusTask>();
        var notes = new List<string>();
        bool needsReview = false;
        int lineNumber = 0;
        int? pendingBreak = null;
        foreach (var original in text.ReplaceLineEndings("\n").Split('\n'))
        {
            lineNumber++;
            string line = Prefix.Replace(original.Trim(), "").Trim();
            if (line.Length == 0 || line.TrimEnd(':').Trim().Equals("Plan", StringComparison.OrdinalIgnoreCase))
                continue;
            if (line.Trim('?', '.', '…', ' ').Length == 0)
            {
                notes.Add($"„{line}“ ausgelassen");
                continue;
            }
            if (!TryParseLine(line, out string title, out int minutes, out string? range))
            {
                notes.Add($"Z. {lineNumber} prüfen (Aufgabe → 1–720 min)");
                needsReview = true;
                continue;
            }

            // Only fill a gap once its following task is known. A plan never ends with a break.
            if (IsBreak(title))
            {
                if (tasks.Count == 0 || pendingBreak.HasValue)
                {
                    needsReview = true;
                    notes.Add($"Z. {lineNumber} braucht Aufgaben vor und nach der Pause");
                }
                else pendingBreak = minutes;
            }
            else
            {
                if (tasks.Count > 0)
                    tasks[^1] = tasks[^1] with { BreakAfter = pendingBreak ?? breakMinutes };
                pendingBreak = null;
                tasks.Add(new FocusTask(title, minutes));
            }

            if (range != null) notes.Add($"{range} → {minutes} min");
        }
        if (pendingBreak.HasValue)
        {
            needsReview = true;
            notes.Add("Nach der Pause fehlt eine Aufgabe");
        }
        return new Plan(tasks, notes, needsReview);
    }

    private static bool IsBreak(string title) => title.Equals("Pause", StringComparison.OrdinalIgnoreCase)
        || title.Equals("Break", StringComparison.OrdinalIgnoreCase);

    private static bool TryParseLine(string line, out string title, out int minutes, out string? range)
    {
        title = "";
        minutes = 0;
        range = null;
        var match = Duration.Match(line);
        if (!match.Success || match.Index == 0) return false;
        string prefix = line[..match.Index];
        string trimmed = prefix.TrimEnd(' ', '\t', '(', '[').TrimEnd();
        var separator = Separator.Match(trimmed);
        bool hasUnit = match.Groups["unit"].Success;
        if (!separator.Success && (!hasUnit || prefix == trimmed)) return false;
        if (!hasUnit && separator.Value is "-" or "–" or "—") return false;
        if (separator.Value == "-" && !prefix.EndsWith(' ')) return false;

        title = (separator.Success ? trimmed[..separator.Index] : trimmed).TrimEnd();
        if (title.Length == 0 || title.EndsWith("->") || title.EndsWith('→') || title.EndsWith(':')
            || title.Trim('?', '.', '…', ' ').Length == 0) return false;

        if (!int.TryParse(match.Groups["from"].Value, out int from) || from > MaxMinutes) return false;
        if (from == 0 && (!IsBreak(title) || match.Groups["to"].Success)) return false;
        int to = from;
        if (match.Groups["to"].Success)
        {
            if (!int.TryParse(match.Groups["to"].Value, out to) || to < from || to > MaxMinutes) return false;
            range = $"{from}–{to} {match.Groups["unit"].Value}";
            range = range.TrimEnd();
        }
        int factor = match.Groups["unit"].Value.ToLowerInvariant() switch
        {
            "h" or "std" or "stunde" or "stunden" or "hour" or "hours" => 60,
            _ => 1
        };
        if (to * factor > MaxMinutes) return false;
        minutes = ((from + to) * factor + 1) / 2;
        return true;
    }
}
