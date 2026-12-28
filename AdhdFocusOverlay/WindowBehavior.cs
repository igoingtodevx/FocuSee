using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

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
        private bool _f2Registered;
        private bool _spaceRegistered;
        private bool _pauseRegistered;
        private bool _isFocusMode;
        private bool _windowLoaded;
        private AppSettings _settings = new();
        private const double MinEditorWidth = 370;
        private const double MinSingleHeight = 170;
        private const double MinPlanHeight = 328;

        private void RegisterGlobalHotkeys()
        {
            // Bestehende globale Shortcuts bleiben kompatibel: Ctrl+Shift+Space und F2.
            _spaceRegistered = Win32Interop.RegisterHotKey(
                _hwnd,
                HOTKEY_ID_MAIN,
                Win32Interop.MOD_CONTROL | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT,
                Win32Interop.VK_SPACE);

            _f2Registered = Win32Interop.RegisterHotKey(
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

            _pauseRegistered = Win32Interop.RegisterHotKey(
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

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != Win32Interop.WM_HOTKEY || !IsEnabled || _aiOpen)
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

        private static string NormalizeVisualPreset(string? preset)
        {
            return preset switch
            {
                "Quiet" => "Quiet",
                "Readable" => "Readable",
                _ => "Clear"
            };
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
                var currentMinutes = _settings.TargetSeconds / 60;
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

        private void Editor_MouseDown(object sender, MouseButtonEventArgs e)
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
                if (current is Button || current is TextBox || current is Thumb || current is ContextMenu || current is ScrollBar)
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
            Render();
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

            if (_settings.TargetSeconds is < 60 or > 43200)
                _settings.TargetSeconds = 1500;
            _settings.TargetSeconds = 60 * (_settings.TargetSeconds / 60);
            if (_settings.BreakMinutes is < 0 or > PlanParser.MaxMinutes)
                _settings.BreakMinutes = 0;
            // Do not carry the old, oversized default editor rectangle into the compact layout.
            if (_settings.WindowWidth is 330 or 350 && _settings.WindowHeight == 220)
                (_settings.WindowWidth, _settings.WindowHeight) = (410, 178);
            _settings.WindowWidth = Math.Clamp(_settings.WindowWidth, MinEditorWidth, 900);
            _settings.WindowHeight = Math.Clamp(_settings.WindowHeight, MinSingleHeight, 600);
            _settings.PlanHeight = Math.Clamp(_settings.PlanHeight, MinPlanHeight, 840);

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
            if (!_windowLoaded) return;
            try
            {
                if (!_isFocusMode)
                {
                    _settings.WindowLeft = Left;
                    _settings.WindowTop = Top + (NearBottom ? Height - _settings.WindowHeight : 0);
                }
                _settings.CurrentTask = TaskInput.Text;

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

            _hwndSource?.RemoveHook(HwndHook);
            SaveSettings();
        }
    }
}