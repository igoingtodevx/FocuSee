using System;
using System.Linq;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace AdhdFocusOverlay;

public partial class MainWindow : Window
{
    private enum Page { Timer, Plan, Queue }
    private Page _page;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private FocusSession _session = null!;
    private Plan? _draft;
    private bool _readingImage;
    private bool _singleStarted;
    private bool HasActiveSingle => _page != Page.Queue && _singleStarted && !_session.Finished;

    public MainWindow()
    {
        InitializeComponent();
        LoadSettings();
        _timer.Tick += Timer_Tick;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        _hwndSource = HwndSource.FromHwnd(_hwnd);
        _hwndSource?.AddHook(HwndHook);
        RegisterGlobalHotkeys();
        RestoreWindowBounds();
        TaskInput.Text = _settings.CurrentTask;
        BreakInput.Text = _settings.BreakMinutes.ToString();
        _session = NewSingle();
        _windowLoaded = true;
        ApplyVisualPreset();
        UpdatePauseHotkeyMenuState();
        SoundMenuItem.IsChecked = _settings.SoundOnFinish;
        ShowPage(Page.Timer);
        if (_settings.StartInFocusMode) SetMode(true);
    }

    private FocusSession NewSingle() => new([new FocusTask(TaskInput.Text, _settings.TargetSeconds / 60)]);

    private void ShowPage(Page page)
    {
        _page = page;
        Single.Visibility = VisibleIf(page == Page.Timer);
        Planner.Visibility = VisibleIf(page == Page.Plan);
        Queue.Visibility = PhaseLabel.Visibility = VisibleIf(page == Page.Queue);
        Tabs.Visibility = VisibleIf(page != Page.Queue);
        TimerTab.Background = page == Page.Timer ? BrushFromHex("#34414C") : Brushes.Transparent;
        PlanTab.Background = page == Page.Plan ? BrushFromHex("#34414C") : Brushes.Transparent;
        RecentTasksMenu.IsEnabled = page == Page.Timer;
        if (page == Page.Plan) UpdateDraft();
        Render();
        ResizeForMode();
        if (page == Page.Timer)
        {
            TaskInput.Focus();
            TaskInput.SelectAll();
        }
        else if (page == Page.Plan)
            PlanInput.Focus();
    }

    private static Visibility VisibleIf(bool show) => show ? Visibility.Visible : Visibility.Collapsed;

    private void TimerTab_Click(object sender, RoutedEventArgs e) => ShowPage(Page.Timer);
    private void PlanTab_Click(object sender, RoutedEventArgs e) => ShowPage(Page.Plan);
    private void Break_Click(object sender, RoutedEventArgs e) => BreakInput.Text = (string)((Button)sender).Tag;

    private void PlanChanged(object sender, TextChangedEventArgs e)
    {
        if (_windowLoaded) UpdateDraft();
    }

    private void UpdateDraft()
    {
        bool validBreak = int.TryParse(BreakInput.Text, out int minutes) && minutes is >= 0 and <= PlanParser.MaxMinutes;
        if (validBreak) _settings.BreakMinutes = minutes;
        _draft = validBreak && PlanInput.Text.Length <= PlanParser.MaxLength
            ? PlanParser.Parse(PlanInput.Text, minutes) : null;
        Placeholder.Visibility = VisibleIf(PlanInput.Text.Length == 0);
        PlanWithAi.IsEnabled = !_readingImage && validBreak;
        PlanStart.IsEnabled = !_readingImage && _draft?.CanStart == true;
        var count = _draft?.Tasks.Count ?? 0;
        var total = _draft?.TotalMinutes ?? 0;
        string time = total < 60 ? $"{total} min" : $"{total / 60} h {total % 60:00} min";
        Summary.Text = count == 0 ? "" : $"{count} {(count == 1 ? "Aufgabe" : "Aufgaben")}  ·  {time}";
        Notes.Foreground = (Brush)FindResource(_draft?.NeedsReview != false ? "Gold" : "Muted");
        Notes.Text = _readingImage ? "Windows liest den Screenshot …"
            : !validBreak ? "Bitte 0 bis 720 Minuten Pause eingeben."
            : _draft == null ? "Der Plan ist zu lang. Bitte in kürzere Listen teilen."
            : count == 0 && _draft.NeedsReview && !PlanInput.Text.Contains('→') && !PlanInput.Text.Contains("->")
                ? "Zeiten ergänzen oder mit KI in Schritte aufteilen."
            : _draft.Notes.Count > 0 ? string.Join("  ·  ", _draft.Notes)
            : "Für eine andere Pause dazwischen „Pause → 3 min“ einfügen.";
        Notes.ToolTip = Notes.Text;
        if (_page == Page.Plan)
            Hint.Text = HasActiveSingle ? "Planstart ersetzt den Einzeltimer" : "Strg+Enter   Start";
    }

    private void TaskInput_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.SourceDataObject.GetData(DataFormats.UnicodeText) is string text && TryPastePlan(text))
            e.CancelCommand();
    }

    private bool TryPastePlan(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (text.Length > PlanParser.MaxLength)
        {
            MessageBox.Show(this, "Der Plan ist zu lang. Bitte in kürzere Listen teilen.", "FocuSee");
            return true;
        }
        var parsed = PlanParser.Parse(text, _settings.BreakMinutes);
        if (parsed.Tasks.Count == 0 && !text.Contains("->") && !text.Contains('→')
            && !text.Trim().Contains('\n') && !text.Trim().Contains('\r')) return false;
        PlanInput.Text = text;
        BreakInput.Text = _settings.BreakMinutes.ToString();
        ShowPage(Page.Plan);
        return true;
    }

    private async void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (_isFocusMode || !_windowLoaded || _readingImage) return;
        bool control = Keyboard.Modifiers == ModifierKeys.Control;
        if (control && e.Key == Key.V && _page != Page.Queue && !BreakInput.IsKeyboardFocused)
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    if (_page == Page.Timer) e.Handled = TryPastePlan(Clipboard.GetText());
                    return;
                }
                if (!Clipboard.ContainsImage() || Clipboard.GetImage() is not { } image) return;
                e.Handled = true;
                _readingImage = true;
                ShowPage(Page.Plan);
                Tabs.IsEnabled = PlanInput.IsEnabled = false;
                string result = await ScreenshotReader.ReadAsync(image);
                if (string.IsNullOrWhiteSpace(result) || result.Length > PlanParser.MaxLength)
                    throw new InvalidOperationException();
                PlanInput.Text = result;
            }
            catch (Exception)
            {
                MessageBox.Show(this, "Der Inhalt konnte nicht gelesen werden. Bitte den Plan als Text einfügen. Für Screenshots muss Windows-Texterkennung verfügbar sein.", "FocuSee");
            }
            finally
            {
                if (_readingImage)
                {
                    _readingImage = false;
                    Tabs.IsEnabled = PlanInput.IsEnabled = true;
                    UpdateDraft();
                    PlanInput.Focus();
                }
            }
        }
        else if (e.Key == Key.Enter && _page == Page.Plan && control)
        {
            e.Handled = true;
            StartPlan();
        }
        else if (e.Key == Key.Enter && _page == Page.Timer && TaskInput.IsKeyboardFocused)
        {
            e.Handled = true;
            if (!_session.Running) BeginOrResume();
            else SetMode(true);
        }
        else if (e.Key == Key.Escape && _page == Page.Plan)
        {
            e.Handled = true;
            ShowPage(Page.Timer);
        }
    }

    private void PlanStart_Click(object sender, RoutedEventArgs e) => StartPlan();

    private void StartPlan()
    {
        UpdateDraft();
        if (_draft?.CanStart != true || _readingImage) return;
        if (HasActiveSingle && MessageBox.Show(this, "Einzeltimer beenden und den Plan starten?", "FocuSee",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _singleStarted = false;
        _session = new FocusSession(_draft.Tasks);
        ShowPage(Page.Queue);
        BeginOrResume();
    }

    private void BeginOrResume()
    {
        if (_session.Finished) _session.Reset();
        if (_page == Page.Timer)
        {
            _singleStarted = true;
            RememberCurrentTask();
        }
        _session.Start();
        _timer.Start();
        Render();
        SetMode(true);
    }

    private void StartPauseBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_session.Running) TogglePause();
        else BeginOrResume();
    }

    private void TogglePause()
    {
        if (_session.Finished || _readingImage || (_page == Page.Plan && !_singleStarted)) return;
        if (_session.Running)
        {
            _session.Pause();
            _timer.Stop();
        }
        else
        {
            if (_page == Page.Timer) _singleStarted = true;
            _session.Start();
            _timer.Start();
        }
        Render();
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        _session.Skip();
        Render();
    }

    private void ResetBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_page == Page.Queue && !_session.Finished && MessageBox.Show(this,
                "Laufenden Plan beenden? Der Text bleibt zum Bearbeiten erhalten.", "FocuSee",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _timer.Stop();
        _singleStarted = false;
        _session = NewSingle();
        ShowPage(_page == Page.Queue ? Page.Plan : Page.Timer);
    }

    private void SetTargetDuration(TimeSpan duration)
    {
        var running = _session.Running;
        _settings.TargetSeconds = Math.Clamp((int)duration.TotalMinutes, 1, PlanParser.MaxMinutes) * 60;
        _session = NewSingle();
        _singleStarted = running;
        if (running) _session.Start();
        Render();
        SaveSettings();
    }

    private void AdjustTargetDuration(int delta) =>
        SetTargetDuration(TimeSpan.FromMinutes(_settings.TargetSeconds / 60 + delta));

    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (_session.Tick())
        {
            Render();
            if (_isFocusMode) ResizeForMode();
            if (_settings.SoundOnFinish) SystemSounds.Asterisk.Play();
        }
        else UpdateReadout();
    }

    private void Render()
    {
        if (_session.Finished) _timer.Stop();
        var inPlan = _page == Page.Queue;
        var done = _session.Finished;
        string button = done ? "Neustart" : _session.Running ? "Pause" : inPlan || _singleStarted ? "Weiter" : "Start";
        SingleStart.Content = QueueStart.Content = button;
        PlanWithAi.Visibility = VisibleIf(_page == Page.Plan);
        SimplifyItem.Visibility = VisibleIf(_page == Page.Timer || inPlan && !done && !_session.IsBreak);
        ReplanItem.Visibility = VisibleIf(inPlan && !done);
        FocusButton.Visibility = VisibleIf(_page != Page.Plan);
        FocusButton.Content = _f2Registered ? "F2   Overlay" : "Overlay";
        FocusButton.IsEnabled = _f2Registered || _spaceRegistered;
        if (_page == Page.Plan) UpdateDraft();
        else
        {
            Hint.Text = !_f2Registered && !_spaceRegistered ? "Overlay-Tastenkürzel belegt"
                : !_f2Registered ? "Strg+Shift+Leertaste   Zurück"
                : !_pauseRegistered ? "Pausen-Tastenkürzel belegt"
                : done ? "Erledigt"
                : inPlan || _singleStarted ? $"{_settings.PauseHotkey.Replace("Ctrl+Shift+", "Strg+Umschalt+")}   Pause / Weiter"
                : $"Strg+V   Plan einfügen   ·   {(_settings.BreakMinutes == 0 ? "ohne Pausen" : _settings.BreakMinutes + " min Pause")}";
        }
        if (inPlan)
        {
            string phase = done ? "Fertig" : !_session.Running ? "Pausiert" : _session.IsBreak ? "Pause" : "Aufgabe";
            PhaseLabel.Text = $"{phase}   {_session.DisplayIndex + 1} / {_session.Tasks.Count}";
            PhaseLabel.Foreground = ActiveBrush;
            QueueTime.Foreground = ActiveBrush;
            SkipBtn.Visibility = VisibleIf(!done && _session.Index < _session.Tasks.Count - 1);
            SkipBtn.Content = _session.IsBreak ? "Pause beenden" : "Überspringen";
            EditPlan.Content = done ? "Zum Plan" : "Plan ändern";
            QueueNotes.Text = _draft == null ? "" : string.Join("  ·  ", _draft.Notes);
            QueueNotes.ToolTip = QueueNotes.Text;
            RenderQueue();
        }
        UpdateHud();
        UpdateReadout();
    }

    private Brush ActiveBrush => (Brush)FindResource(!_session.Finished && (_session.IsBreak || !_session.Running) ? "Gold" : "Mint");

    private void RenderQueue()
    {
        QueueList.Children.Clear();
        int current = 0;
        for (int i = 0; i < _session.Tasks.Count; i++)
        {
            var task = _session.Tasks[i];
            bool now = i == _session.Index;
            AddRow(task.Title, task.Minutes, now && !_session.IsBreak, i < _session.Index || now && _session.IsBreak);
            if (task.BreakAfter > 0) AddRow("Pause", task.BreakAfter, now && _session.IsBreak, i < _session.Index);
        }
        QueueScroll.ScrollToVerticalOffset(Math.Max(0, current * 30 - 30));

        void AddRow(string title, int minutes, bool active, bool past)
        {
            var color = active ? ActiveBrush : past ? BrushFromHex("#82909D") : (Brush)FindResource("Muted");
            var row = new DockPanel { Height = 30, LastChildFill = true, ToolTip = title };
            var time = new TextBlock { Text = $"{minutes} min", Foreground = color, Margin = new Thickness(12, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            DockPanel.SetDock(time, Dock.Right);
            row.Children.Add(time);
            row.Children.Add(new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center, Foreground = color, Margin = new Thickness(5, 0, 0, 0),
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal });
            if (active) current = QueueList.Children.Count;
            QueueList.Children.Add(row);
        }
    }

    private void UpdateReadout()
    {
        string readout = _session.Readout;
        DurationButton.Content = QueueTime.Text = readout;
        HudTime.Text = _session.Finished ? "Fertig" : readout;
        if (!_isFocusMode || _session.Finished) return;
        double angle = 2 * Math.PI * Math.Clamp(_session.Fraction, 0.0001, .99999);
        var end = new Point(8 + 7 * Math.Sin(angle), 8 - 7 * Math.Cos(angle));
        var arc = new ArcSegment(end, new Size(7, 7), 0, angle > Math.PI, SweepDirection.Clockwise, true);
        Arc.Data = new PathGeometry([new PathFigure(new Point(8, 1), [arc], false)]);
    }
}
