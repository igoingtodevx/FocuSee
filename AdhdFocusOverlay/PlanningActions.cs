using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace AdhdFocusOverlay;

public partial class MainWindow
{
    private bool _aiOpen;

    private void AiSettings_Click(object sender, RoutedEventArgs e) => OpenPlanner(null);
    private void Structure_Click(object sender, RoutedEventArgs e) => OpenPlanner(PlanningMode.Structure);
    private void Simplify_Click(object sender, RoutedEventArgs e) => OpenPlanner(PlanningMode.Simplify);
    private void Replan_Click(object sender, RoutedEventArgs e) => OpenPlanner(PlanningMode.Replan);

    private PlanningContext CreateContext(PlanningMode mode)
    {
        bool queue = _page == Page.Queue;
        int pause = _settings.BreakMinutes;
        IReadOnlyList<FocusTask> rest = queue ? PlanProposal.Remaining(_session) : [];
        string text;
        int? minutes;
        switch (mode)
        {
            case PlanningMode.Structure:
                text = PlanInput.Text;
                minutes = _draft?.CanStart == true ? _draft.TotalMinutes : null;
                break;
            case PlanningMode.Simplify:
                text = queue ? rest[0].Title : TaskInput.Text;
                minutes = queue ? rest[0].Minutes : _session.Finished ? _settings.TargetSeconds / 60
                    : (int)Math.Ceiling(_session.Remaining.TotalMinutes);
                break;
            default:
                text = PlanProposal.Format(rest, pause);
                minutes = rest.Sum(t => t.Minutes + t.BreakAfter);
                break;
        }
        return new(mode, text, minutes, pause, rest, queue);
    }

    private void OpenPlanner(PlanningMode? mode)
    {
        if (_aiOpen || _readingImage) return;
        _aiOpen = true;
        bool resume = mode != null && _page == Page.Queue && _session.Running;
        try
        {
            if (resume)
            {
                _session.Pause();
                _timer.Stop();
                Render();
            }
            if (mode != null && _page == Page.Queue && (_session.Finished ||
                mode == PlanningMode.Simplify && _session.IsBreak)) return;

            var dialog = new PlanningWindow(_settings, mode.HasValue ? CreateContext(mode.Value) : null);
            // Keep a single taskbar entry while the modal planner is open.
            Hide();
            try { dialog.ShowDialog(); }
            finally { Show(); Activate(); }
            SaveSettings();
            if (dialog.AcceptedText is not { } text) return;
            if (_page == Page.Timer && !string.IsNullOrWhiteSpace(PlanInput.Text) &&
                MessageBox.Show(this, "Vorhandenen Planentwurf ersetzen?", "FocuSee", MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            if (_page == Page.Queue)
            {
                resume = false;
                _session = NewSingle();
                _singleStarted = false;
            }
            BreakInput.Text = _settings.BreakMinutes.ToString();
            PlanInput.Text = text;
            ShowPage(Page.Plan);
        }
        finally
        {
            _aiOpen = false;
            if (resume && !_session.Finished)
            {
                _session.Start();
                _timer.Start();
                Render();
            }
        }
    }
}
