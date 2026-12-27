using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace AdhdFocusOverlay
{
    public partial class MainWindow : Window
    {
        private const int HOTKEY_ID_MAIN = 9001;
        private const int HOTKEY_ID_F2 = 9002;
        private const int HOTKEY_ID_PAUSE = 9003;
        private const int MaxRecentTasks = 5;

        private const string DefaultPauseHotkey = "Ctrl+Shift+P";
        private IntPtr _hwnd = IntPtr.Zero;
        private HwndSource? _hwndSource;
        private readonly DispatcherTimer _timer;
        private readonly Stopwatch _stopwatch;

        private TimeSpan _totalDuration = TimeSpan.FromMinutes(25);
        private TimeSpan _sessionRemainingAtStart = TimeSpan.FromMinutes(25);
        private TimeSpan _remainingTime = TimeSpan.FromMinutes(25);
        private bool _isRunning;
        private bool _isFocusMode;
        private bool _sessionCompleted;
        private bool _windowLoaded;
        private bool _isClamping;

        private AppSettings _settings = new();

        public MainWindow()
        {
            InitializeComponent();

            _timer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(200)
            };
            _timer.Tick += Timer_Tick;
            _stopwatch = new Stopwatch();

            LoadSettings();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            _hwndSource = HwndSource.FromHwnd(_hwnd);
            _hwndSource?.AddHook(HwndHook);

            RegisterGlobalHotkeys();
            RestoreWindowBounds();

            TaskInput.Text = string.IsNullOrWhiteSpace(_settings.CurrentTask)
                ? "Aufgabe fokussieren..."
                : _settings.CurrentTask;
            TaskDisplay.Text = TaskInput.Text;

            _totalDuration = TimeSpan.FromSeconds(_settings.TargetSeconds > 0 ? _settings.TargetSeconds : 1500);
            _remainingTime = _totalDuration;
            _sessionRemainingAtStart = _totalDuration;

            UpdateTimerDisplay();
            UpdateDurationButton();
            UpdatePauseHotkeyMenuState();
            SoundMenuItem.IsChecked = _settings.SoundOnFinish;

            _windowLoaded = true;
            SetMode(_settings.StartInFocusMode);
        }

        private void RegisterGlobalHotkeys()
        {
            // Bestehende globale Shortcuts bleiben kompatibel: Ctrl+Shift+Space und F2.
            Win32Interop.RegisterHotKey(
                _hwnd,
                HOTKEY_ID_MAIN,
                Win32Interop.MOD_CONTROL | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT,
                Win32Interop.VK_SPACE);

            Win32Interop.RegisterHotKey(
                _hwnd,
                HOTKEY_ID_F2,
                Win32Interop.MOD_NONE | Win32Interop.MOD_NOREPEAT,
                Win32Interop.VK_F2);

            RegisterPauseHotkey();
        }

        private void RegisterPauseHotkey()
        {
            if (_hwnd == IntPtr.Zero)
            {
                return;
            }

            Win32Interop.UnregisterHotKey(_hwnd, HOTKEY_ID_PAUSE);

            if (!TryGetHotkey(_settings.PauseHotkey, out var modifiers, out var virtualKey))
            {
                _settings.PauseHotkey = DefaultPauseHotkey;
                TryGetHotkey(_settings.PauseHotkey, out modifiers, out virtualKey);
            }

            Win32Interop.RegisterHotKey(
                _hwnd,
                HOTKEY_ID_PAUSE,
                modifiers,
                virtualKey);
        }

        private static bool TryGetHotkey(string? binding, out uint modifiers, out uint virtualKey)
        {
            modifiers = Win32Interop.MOD_NOREPEAT;
            virtualKey = Win32Interop.VK_P;

            switch (binding)
            {
                case "Ctrl+Shift+P":
                    modifiers |= Win32Interop.MOD_CONTROL | Win32Interop.MOD_SHIFT;
                    virtualKey = Win32Interop.VK_P;
                    return true;
                case "Ctrl+Shift+R":
                    modifiers |= Win32Interop.MOD_CONTROL | Win32Interop.MOD_SHIFT;
                    virtualKey = Win32Interop.VK_R;
                    return true;
                case "F3":
                    virtualKey = Win32Interop.VK_F3;
                    return true;
                default:
                    return false;
            }
        }

        private void RestoreWindowBounds()
        {
            if (_settings.WindowWidth >= MinWidth && _settings.WindowWidth <= MaxWidth)
            {
                Width = _settings.WindowWidth;
            }

            if (_settings.WindowHeight >= MinHeight && _settings.WindowHeight <= MaxHeight)
            {
                Height = _settings.WindowHeight;
            }

            var workArea = SystemParameters.WorkArea;
            if (_settings.WindowLeft >= workArea.Left - Width && _settings.WindowLeft <= workArea.Right)
            {
                Left = _settings.WindowLeft;
            }
            else
            {
                Left = Math.Max(workArea.Left + 24, workArea.Right - Width - 24);
            }

            if (_settings.WindowTop >= workArea.Top - Height && _settings.WindowTop <= workArea.Bottom)
            {
                Top = _settings.WindowTop;
            }
            else
            {
                Top = workArea.Top + 40;
            }

            ClampWindowToWorkArea();
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != Win32Interop.WM_HOTKEY)
            {
                return IntPtr.Zero;
            }

            var hotkeyId = wParam.ToInt32();
            if (hotkeyId == HOTKEY_ID_MAIN || hotkeyId == HOTKEY_ID_F2)
            {
                ToggleMode();
                handled = true;
            }
            else if (hotkeyId == HOTKEY_ID_PAUSE)
            {
                TogglePause();
                handled = true;
            }

            return IntPtr.Zero;
        }

        private void ToggleMode()
        {
            SetMode(!_isFocusMode);
        }

        private void SetMode(bool focusMode)
        {
            _isFocusMode = focusMode;

            if (_isFocusMode)
            {
                TaskDisplay.Text = string.IsNullOrWhiteSpace(TaskInput.Text) ? "Keine Aufgabe" : TaskInput.Text;
                TaskInput.Visibility = Visibility.Collapsed;
                TaskDisplay.Visibility = Visibility.Visible;

                TimerControls.Visibility = Visibility.Collapsed;
                ToggleModeBtn.Visibility = Visibility.Collapsed;
                OptionsBtn.Visibility = Visibility.Collapsed;
                CloseBtn.Visibility = Visibility.Collapsed;
                ResizeGrip.Visibility = Visibility.Collapsed;

                if (_hwnd != IntPtr.Zero)
                {
                    Win32Interop.EnableClickThrough(_hwnd);
                    Win32Interop.SetWindowPos(
                        _hwnd,
                        Win32Interop.HWND_TOPMOST,
                        0,
                        0,
                        0,
                        0,
                        Win32Interop.SWP_NOMOVE | Win32Interop.SWP_NOSIZE | Win32Interop.SWP_NOACTIVATE);
                }
            }
            else
            {
                if (_hwnd != IntPtr.Zero)
                {
                    Win32Interop.DisableClickThrough(_hwnd);
                }

                TaskDisplay.Visibility = Visibility.Collapsed;
                TaskInput.Visibility = Visibility.Visible;
                TimerControls.Visibility = Visibility.Visible;
                ToggleModeBtn.Visibility = Visibility.Visible;
                OptionsBtn.Visibility = Visibility.Visible;
                CloseBtn.Visibility = Visibility.Visible;
                ResizeGrip.Visibility = Visibility.Visible;

                TaskInput.Focus();
                TaskInput.SelectAll();
            }

            UpdateModePresentation();
            ApplyVisualPreset();
        }

        private void UpdateModePresentation()
        {
            if (_isFocusMode)
            {
                if (_sessionCompleted)
                {
                    ModeIndicatorDot.Fill = BrushFromHex("#8FAF9A");
                    ModeLabel.Text = "Erledigt";
                    ShortcutHint.Text = "Zeit vorbei · F2 zum Bearbeiten";
                }
                else if (_isRunning)
                {
                    ModeIndicatorDot.Fill = BrushFromHex("#10B981");
                    ModeLabel.Text = "Fokus (klick-durchlässig)";
                    ShortcutHint.Text = $"F2 / Ctrl+Shift+Space zum Bearbeiten · Pause: {_settings.PauseHotkey}";
                }
                else
                {
                    ModeIndicatorDot.Fill = BrushFromHex("#F59E0B");
                    ModeLabel.Text = "Fokus (pausiert)";
                    ShortcutHint.Text = $"Pausiert · Resume: {_settings.PauseHotkey} · F2 zum Bearbeiten";
                }

                return;
            }

            ModeIndicatorDot.Fill = BrushFromHex(_sessionCompleted ? "#8FAF9A" : "#F59E0B");
            ModeLabel.Text = _sessionCompleted
                ? "Bearbeitungsmodus · erledigt"
                : _isRunning ? "Bearbeitungsmodus · läuft" : "Bearbeitungsmodus (aktiv)";
            ShortcutHint.Text = $"Enter / Start Focus · F2 / Ctrl+Shift+Space zum Fokussieren · Pause: {_settings.PauseHotkey}";
            ToggleModeBtn.Content = "Fokus";

            if (_sessionCompleted)
            {
                StartPauseBtn.Content = "Restart";
            }
            else
            {
                StartPauseBtn.Content = _isRunning ? "Pause" : (_remainingTime < _totalDuration ? "Weiter" : "Start Focus");
            }
        }

        private void ApplyVisualPreset()
        {
            var preset = NormalizeVisualPreset(_settings.VisualPreset);
            _settings.VisualPreset = preset;

            var isFocus = _isFocusMode;
            var backgroundAlpha = preset switch
            {
                "Quiet" => isFocus ? (byte)20 : (byte)42,
                "Readable" => isFocus ? (byte)68 : (byte)112,
                _ => isFocus ? (byte)38 : (byte)75
            };
            var borderAlpha = preset switch
            {
                "Quiet" => isFocus ? (byte)28 : (byte)45,
                "Readable" => isFocus ? (byte)105 : (byte)145,
                _ => isFocus ? (byte)55 : (byte)78
            };

            MainContainer.Background = new SolidColorBrush(Color.FromArgb(backgroundAlpha, 18, 18, 18));
            MainContainer.BorderBrush = new SolidColorBrush(Color.FromArgb(borderAlpha, 255, 255, 255));
            TimerDisplay.FontSize = preset switch
            {
                "Quiet" => 24,
                "Readable" => 31,
                _ => 27
            };
            TaskInput.FontSize = preset == "Readable" ? 16 : 15;
            TaskDisplay.FontSize = preset == "Readable" ? 16 : 15;
            TimerProgressBar.Height = preset == "Readable" ? 4 : 3;
        }

        private static string NormalizeVisualPreset(string? preset)
        {
            return preset switch
            {
                "Quiet" => "Quiet",
                "Readable" => "Readable",
                _ => "Clear"
            };
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            if (!_isRunning)
            {
                return;
            }

            var currentRemaining = _sessionRemainingAtStart - _stopwatch.Elapsed;
            if (currentRemaining <= TimeSpan.Zero)
            {
                _stopwatch.Stop();
                _timer.Stop();
                _isRunning = false;
                _remainingTime = TimeSpan.Zero;
                _sessionCompleted = true;

                if (_settings.SoundOnFinish)
                {
                    SystemSounds.Asterisk.Play();
                }

                UpdateTimerDisplay();
                UpdateModePresentation();
                return;
            }

            _remainingTime = currentRemaining;
            UpdateTimerDisplay();
        }

        private void UpdateTimerDisplay()
        {
            if (_remainingTime < TimeSpan.Zero)
            {
                _remainingTime = TimeSpan.Zero;
            }

            if (_remainingTime.TotalHours >= 1)
            {
                TimerDisplay.Text = string.Format(
                    "{0:D2}:{1:D2}:{2:D2}",
                    (int)_remainingTime.TotalHours,
                    _remainingTime.Minutes,
                    _remainingTime.Seconds);
            }
            else
            {
                TimerDisplay.Text = string.Format(
                    "{0:D2}:{1:D2}",
                    (int)_remainingTime.TotalMinutes,
                    _remainingTime.Seconds);
            }

            TimerProgressBar.Maximum = Math.Max(1, _totalDuration.TotalSeconds);
            TimerProgressBar.Value = Math.Max(0, Math.Min(_remainingTime.TotalSeconds, TimerProgressBar.Maximum));
        }

        private void StartPauseBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunning)
            {
                PauseTimer();
                return;
            }

            if (_sessionCompleted || _remainingTime <= TimeSpan.Zero)
            {
                ResetSession();
            }

            RememberCurrentTask();
            ResumeTimer();
            SetMode(true);
        }

        private void ResumeTimer()
        {
            if (_remainingTime <= TimeSpan.Zero)
            {
                _remainingTime = _totalDuration;
            }

            _sessionRemainingAtStart = _remainingTime;
            _stopwatch.Restart();
            _timer.Start();
            _isRunning = true;
            _sessionCompleted = false;
            UpdateModePresentation();
        }

        private void PauseTimer()
        {
            _stopwatch.Stop();
            _timer.Stop();
            _isRunning = false;
            UpdateModePresentation();
        }

        private void TogglePause()
        {
            if (_sessionCompleted)
            {
                return;
            }

            if (_isRunning)
            {
                PauseTimer();
            }
            else if (_remainingTime > TimeSpan.Zero)
            {
                ResumeTimer();
            }
        }

        private void ResetSession()
        {
            _stopwatch.Reset();
            _timer.Stop();
            _isRunning = false;
            _sessionCompleted = false;
            _remainingTime = _totalDuration;
            _sessionRemainingAtStart = _totalDuration;
            UpdateTimerDisplay();
            UpdateModePresentation();
        }

        private void ResetBtn_Click(object sender, RoutedEventArgs e)
        {
            ResetSession();
        }

        public void SetTargetDuration(TimeSpan duration)
        {
            if (duration.TotalMinutes < 1)
            {
                duration = TimeSpan.FromMinutes(1);
            }

            if (duration.TotalHours > 12)
            {
                duration = TimeSpan.FromHours(12);
            }

            _totalDuration = duration;
            _settings.TargetSeconds = (int)_totalDuration.TotalSeconds;
            _sessionCompleted = false;

            _remainingTime = _totalDuration;
            _sessionRemainingAtStart = _totalDuration;
            if (_isRunning)
            {
                _stopwatch.Restart();
            }

            UpdateTimerDisplay();
            UpdateDurationButton();
            UpdateModePresentation();
            SaveSettings();
        }

        public void AdjustTargetDuration(int deltaMinutes)
        {
            var currentMinutes = (int)Math.Round(_totalDuration.TotalMinutes);
            var newMinutes = Math.Clamp(currentMinutes + deltaMinutes, 1, 720);
            SetTargetDuration(TimeSpan.FromMinutes(newMinutes));
        }

        private void UpdateDurationButton()
        {
            if (DurationButton != null)
            {
                DurationButton.Content = $"{(int)Math.Round(_totalDuration.TotalMinutes)} min";
            }
        }

        private void Minus20_Click(object sender, RoutedEventArgs e)
        {
            AdjustTargetDuration(-20);
        }

        private void Plus20_Click(object sender, RoutedEventArgs e)
        {
            AdjustTargetDuration(20);
        }

        private void DurationButton_Click(object sender, RoutedEventArgs e)
        {
            if (DurationContextMenu == null)
            {
                return;
            }

            DurationContextMenu.PlacementTarget = DurationButton;
            DurationContextMenu.Placement = PlacementMode.Bottom;
            DurationContextMenu.IsOpen = true;
        }

        private void PresetMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem item && int.TryParse(item.Tag?.ToString(), out var minutes))
            {
                SetTargetDuration(TimeSpan.FromMinutes(minutes));
            }
        }

        private void CustomMinutesMenuItem_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var currentMinutes = (int)Math.Round(_totalDuration.TotalMinutes);
                var input = Microsoft.VisualBasic.Interaction.InputBox(
                    "Gib die gewünschte Fokus-Dauer in Minuten ein:",
                    "Fokus-Zeit einstellen",
                    currentMinutes.ToString());

                if (int.TryParse(input, out var minutes) && minutes is >= 1 and <= 720)
                {
                    SetTargetDuration(TimeSpan.FromMinutes(minutes));
                }
            }
            catch
            {
                // Eine abgebrochene Eingabe soll den Fokus-Flow nicht stören.
            }
        }

        private void TimerDisplay_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (_isFocusMode)
            {
                return;
            }

            var delta = Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 5 : 1;
            AdjustTargetDuration(e.Delta > 0 ? delta : -delta);
        }

        private void TimerDisplay_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_isFocusMode && e.LeftButton == MouseButtonState.Pressed)
            {
                DurationButton_Click(sender, e);
            }
        }

        private void MainContainer_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_isFocusMode || e.ChangedButton != MouseButton.Left || IsInsideInteractiveControl(e.OriginalSource as DependencyObject))
            {
                return;
            }

            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // DragMove can be interrupted by a mode switch; ignore that single click.
            }
        }

        private static bool IsInsideInteractiveControl(DependencyObject? source)
        {
            var current = source;
            while (current != null)
            {
                if (current is Button || current is TextBox || current is Thumb || current is ContextMenu)
                {
                    return true;
                }

                try
                {
                    current = VisualTreeHelper.GetParent(current);
                }
                catch
                {
                    return false;
                }
            }

            return false;
        }

        private void ResizeGrip_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (_isFocusMode)
            {
                return;
            }

            Width = Math.Clamp(Width + e.HorizontalChange, MinWidth, MaxWidth);
            Height = Math.Clamp(Height + e.VerticalChange, MinHeight, MaxHeight);
        }

        private void ResizeGrip_DragCompleted(object sender, DragCompletedEventArgs e)
        {
            ClampWindowToWorkArea();
            SaveSettings();
        }

        private void ToggleModeBtn_Click(object sender, RoutedEventArgs e)
        {
            RememberCurrentTask();
            SetMode(true);
        }

        private void TaskInput_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_settings != null)
            {
                _settings.CurrentTask = TaskInput.Text;
            }
        }

        private void TaskInput_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
            {
                return;
            }

            e.Handled = true;
            RememberCurrentTask();
            if (!_isRunning)
            {
                ResumeTimer();
            }

            SetMode(true);
        }

        private void OptionsButton_Click(object sender, RoutedEventArgs e)
        {
            UpdatePauseHotkeyMenuState();
            SoundMenuItem.IsChecked = _settings.SoundOnFinish;
            OptionsContextMenu.PlacementTarget = OptionsBtn;
            OptionsContextMenu.Placement = PlacementMode.Bottom;
            OptionsContextMenu.IsOpen = true;
        }

        private void VisualPresetMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem item || item.Tag is not string preset)
            {
                return;
            }

            _settings.VisualPreset = NormalizeVisualPreset(preset);
            ApplyVisualPreset();
            SaveSettings();
        }

        private void PositionMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem item || item.Tag is not string position)
            {
                return;
            }

            var workArea = SystemParameters.WorkArea;
            const double margin = 24;
            var right = workArea.Right - Width - margin;
            var bottom = workArea.Bottom - Height - margin;

            Left = position switch
            {
                "TopLeft" => workArea.Left + margin,
                "BottomLeft" => workArea.Left + margin,
                "BottomRight" => right,
                _ => right
            };
            Top = position switch
            {
                "TopLeft" => workArea.Top + margin,
                "TopRight" => workArea.Top + margin,
                "BottomLeft" => bottom,
                _ => bottom
            };

            ClampWindowToWorkArea();
            SaveSettings();
        }

        private void RecentTasksMenu_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            RecentTasksMenu.Items.Clear();
            var recentTasks = (_settings.RecentTasks ?? new List<string>())
                .Where(task => !string.IsNullOrWhiteSpace(task))
                .Take(MaxRecentTasks)
                .ToList();

            if (recentTasks.Count == 0)
            {
                RecentTasksMenu.Items.Add(new MenuItem
                {
                    Header = "Noch keine Aufgaben",
                    IsEnabled = false
                });
                return;
            }

            foreach (var task in recentTasks)
            {
                var item = new MenuItem
                {
                    Header = task,
                    Tag = task,
                    ToolTip = task
                };
                item.Click += RecentTaskMenuItem_Click;
                RecentTasksMenu.Items.Add(item);
            }
        }

        private void RecentTaskMenuItem_Click(object? sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem item || item.Tag is not string task)
            {
                return;
            }

            TaskInput.Text = task;
            TaskDisplay.Text = task;
            RememberCurrentTask();
        }

        private void PauseHotkeyMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem item || item.Tag is not string binding || !TryGetHotkey(binding, out _, out _))
            {
                return;
            }

            _settings.PauseHotkey = binding;
            RegisterPauseHotkey();
            UpdatePauseHotkeyMenuState();
            UpdateModePresentation();
            SaveSettings();
        }

        private void UpdatePauseHotkeyMenuState()
        {
            PausePMenuItem.IsChecked = _settings.PauseHotkey == "Ctrl+Shift+P";
            PauseRMenuItem.IsChecked = _settings.PauseHotkey == "Ctrl+Shift+R";
            PauseF3MenuItem.IsChecked = _settings.PauseHotkey == "F3";
        }

        private void SoundMenuItem_Click(object sender, RoutedEventArgs e)
        {
            _settings.SoundOnFinish = SoundMenuItem.IsChecked;
            SaveSettings();
        }

        private void RememberCurrentTask()
        {
            var task = TaskInput.Text?.Trim();
            if (string.IsNullOrWhiteSpace(task))
            {
                return;
            }

            _settings.CurrentTask = task;
            _settings.RecentTasks ??= new List<string>();
            _settings.RecentTasks.RemoveAll(existing => string.Equals(existing, task, StringComparison.OrdinalIgnoreCase));
            _settings.RecentTasks.Insert(0, task);
            if (_settings.RecentTasks.Count > MaxRecentTasks)
            {
                _settings.RecentTasks.RemoveRange(MaxRecentTasks, _settings.RecentTasks.Count - MaxRecentTasks);
            }

            SaveSettings();
        }

        private void LoadSettings()
        {
            try
            {
                var path = GetSettingsPath();
                if (File.Exists(path))
                {
                    var json = File.ReadAllText(path);
                    _settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                }
            }
            catch
            {
                _settings = new AppSettings();
            }

            if (_settings.TargetSeconds <= 0)
            {
                _settings.TargetSeconds = 1500;
            }

            if (_settings.WindowWidth < 320 || _settings.WindowWidth > 900)
            {
                _settings.WindowWidth = 350;
            }

            if (_settings.WindowHeight < 205 || _settings.WindowHeight > 600)
            {
                _settings.WindowHeight = 220;
            }

            _settings.VisualPreset = NormalizeVisualPreset(_settings.VisualPreset);
            if (!TryGetHotkey(_settings.PauseHotkey, out _, out _))
            {
                _settings.PauseHotkey = DefaultPauseHotkey;
            }

            _settings.RecentTasks ??= new List<string>();
            _settings.RecentTasks = _settings.RecentTasks
                .Where(task => !string.IsNullOrWhiteSpace(task))
                .Select(task => task.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxRecentTasks)
                .ToList();
        }

        private void SaveSettings()
        {
            try
            {
                _settings.WindowLeft = Left;
                _settings.WindowTop = Top;
                _settings.WindowWidth = Width;
                _settings.WindowHeight = Height;
                _settings.CurrentTask = TaskInput?.Text ?? _settings.CurrentTask;
                _settings.TargetSeconds = (int)_totalDuration.TotalSeconds;

                var path = GetSettingsPath();
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var json = JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(path, json);
            }
            catch
            {
                // Ein schreibgeschütztes Settings-Verzeichnis darf die App nicht blockieren.
            }
        }

        private static string GetSettingsPath()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "AdhdFocusOverlay", "settings.json");
        }

        private void ClampWindowToWorkArea()
        {
            if (!_windowLoaded || _isClamping)
            {
                return;
            }

            _isClamping = true;
            try
            {
                var workArea = SystemParameters.WorkArea;
                Left = Math.Clamp(Left, workArea.Left + 2, Math.Max(workArea.Left + 2, workArea.Right - Width - 2));
                Top = Math.Clamp(Top, workArea.Top + 2, Math.Max(workArea.Top + 2, workArea.Bottom - Height - 2));
            }
            finally
            {
                _isClamping = false;
            }
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_windowLoaded)
            {
                ClampWindowToWorkArea();
            }
        }

        private static SolidColorBrush BrushFromHex(string hex)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_hwnd != IntPtr.Zero)
            {
                Win32Interop.UnregisterHotKey(_hwnd, HOTKEY_ID_MAIN);
                Win32Interop.UnregisterHotKey(_hwnd, HOTKEY_ID_F2);
                Win32Interop.UnregisterHotKey(_hwnd, HOTKEY_ID_PAUSE);
            }

            SaveSettings();
        }
    }
}