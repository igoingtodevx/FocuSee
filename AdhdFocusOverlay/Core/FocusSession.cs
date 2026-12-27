using System;
using System.Collections.Generic;

namespace AdhdFocusOverlay;

// The UI can redraw late or be hidden. All elapsed time, including overshoot,
// is debited from the running sequence using the monotonic system clock.
public sealed class FocusSession
{
    private readonly TimeProvider _clock;
    private long _startedAt;
    private TimeSpan _accounted;
    public IReadOnlyList<FocusTask> Tasks { get; }
    public int Index { get; private set; }
    public FocusTask Task => Tasks[Index];
    public bool IsBreak { get; private set; }
    public bool Running { get; private set; }
    public bool Finished { get; private set; }
    public int DisplayIndex => Index + (IsBreak ? 1 : 0);
    public string DisplayTitle => Tasks[DisplayIndex].Title;
    public TimeSpan Duration => TimeSpan.FromMinutes(IsBreak ? Task.BreakAfter : Task.Minutes);
    public TimeSpan Remaining { get; private set; }
    public double Fraction => Remaining / Duration;

    public FocusSession(IReadOnlyList<FocusTask> tasks, TimeProvider? clock = null)
    {
        if (tasks.Count == 0) throw new ArgumentException("Leerer Plan", nameof(tasks));
        foreach (var task in tasks)
            if (task.Minutes is < 1 or > PlanParser.MaxMinutes || task.BreakAfter is < 0 or > PlanParser.MaxMinutes)
                throw new ArgumentOutOfRangeException(nameof(tasks));
        Tasks = tasks;
        _clock = clock ?? TimeProvider.System;
        Remaining = Duration;
    }

    public void Start()
    {
        if (Running || Finished) return;
        _startedAt = _clock.GetTimestamp();
        _accounted = TimeSpan.Zero;
        Running = true;
    }

    public void Pause()
    {
        Tick();
        Running = false;
    }

    public void Reset()
    {
        IsBreak = Running = Finished = false;
        Index = 0;
        Remaining = Duration;
    }

    public bool Tick()
    {
        if (!Running) return false;
        var sinceStart = _clock.GetElapsedTime(_startedAt, _clock.GetTimestamp());
        var elapsed = sinceStart - _accounted;
        _accounted = sinceStart;
        bool changed = elapsed >= Remaining;
        while (!Finished && elapsed >= Remaining)
        {
            elapsed -= Remaining;
            Advance();
        }
        if (!Finished) Remaining -= elapsed;
        return changed;
    }

    public void Skip()
    {
        if (Finished || Tick()) return;
        Advance();
    }

    private void Advance()
    {
        if (Index == Tasks.Count - 1)
        {
            Finished = true;
            Running = false;
            Remaining = TimeSpan.Zero;
            return;
        }
        if (!IsBreak && Task.BreakAfter > 0)
            IsBreak = true;
        else
        {
            Index++;
            IsBreak = false;
        }
        Remaining = Duration;
    }

    public string Readout
    {
        get
        {
            var value = TimeSpan.FromSeconds(Math.Ceiling(Remaining.TotalSeconds));
            return value.TotalHours >= 1 ? value.ToString(@"h\:mm\:ss") : value.ToString(@"mm\:ss");
        }
    }
}
