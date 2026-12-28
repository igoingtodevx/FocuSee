using System;
using System.Globalization;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace AdhdFocusOverlay;

public partial class MainWindow
{
    private bool NearBottom => Top + Height / 2 > SystemParameters.WorkArea.Top + SystemParameters.WorkArea.Height / 2;
    private bool NearRight => Left + Width / 2 > SystemParameters.WorkArea.Left + SystemParameters.WorkArea.Width / 2;

    private void Focus_Click(object sender, RoutedEventArgs e) => SetMode(true);
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void ToggleMode()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
            Activate();
            return;
        }
        SetMode(!_isFocusMode);
    }

    private void SetMode(bool focus)
    {
        if (focus && ((!_f2Registered && !_spaceRegistered) || _page == Page.Plan)) return;
        if (focus)
        {
            SaveSettings();
            OptionsContextMenu.IsOpen = DurationContextMenu.IsOpen = false;
            Keyboard.ClearFocus();
            Win32Interop.EnableClickThrough(_hwnd);
            Win32Interop.SetWindowPos(_hwnd, Win32Interop.HWND_TOPMOST, 0, 0, 0, 0,
                Win32Interop.SWP_NOMOVE | Win32Interop.SWP_NOSIZE | Win32Interop.SWP_NOACTIVATE);
        }
        else Win32Interop.DisableClickThrough(_hwnd);

        _isFocusMode = focus;
        Editor.Visibility = VisibleIf(!focus);
        Hud.Visibility = VisibleIf(focus);
        Render();
        ResizeForMode();
        if (!focus)
        {
            Activate();
            if (_page == Page.Timer)
            {
                TaskInput.Focus();
                TaskInput.SelectAll();
            }
            else QueueStart.Focus();
        }
    }

    private void ApplyVisualPreset()
    {
        bool quiet = _settings.VisualPreset == "Quiet";
        bool readable = _settings.VisualPreset == "Readable";
        Hud.Background = BrushFromHex(quiet ? "#74101A24" : readable ? "#DA101820" : "#AD101821");
        HudTime.FontSize = quiet ? 14 : readable ? 19 : 16;
        HudTitle.FontSize = quiet ? 12 : readable ? 15 : 13;
        HudNumber.FontSize = readable ? 13 : 11;
        if (!readable)
        {
            var shadow = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 3, ShadowDepth = 0, Opacity = quiet ? 1 : .65 };
            HudTime.Effect = HudTitle.Effect = HudNumber.Effect = shadow;
        }
        else HudTime.Effect = HudTitle.Effect = HudNumber.Effect = null;
    }

    private string SingleTitle => string.IsNullOrWhiteSpace(TaskInput.Text) ? "Fokus" : TaskInput.Text.Trim();

    private void UpdateHud()
    {
        var inPlan = _page == Page.Queue;
        var title = inPlan ? _session.DisplayTitle : SingleTitle;
        HudTitle.Text = _session.IsBreak ? $"Pause → {title}" : title;
        HudNumber.Visibility = VisibleIf(inPlan && _session.Tasks.Count > 1);
        HudNumber.Text = $"{_session.DisplayIndex + 1}/{_session.Tasks.Count}";
        Arc.Stroke = ActiveBrush;
        HoldMark.Visibility = VisibleIf(!_session.Running && !_session.Finished);
        if (_session.Finished) Arc.Data = Geometry.Parse("M 4,8 L 7,11 L 12,5");
    }

    private double HudWidth()
    {
        double Measure(TextBlock block, string label) =>
            new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch),
                block.FontSize, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip).Width;

        // Reserve all digits for this phase, then fit just the visible text.
        string sample = _session.Duration.TotalHours >= 10 ? "00:00:00"
            : _session.Duration.TotalHours >= 1 ? "0:00:00" : "00:00";
        double width = 75 + Measure(HudTime, sample) + Measure(HudTitle, HudTitle.Text);
        if (HudNumber.Visibility == Visibility.Visible) width += 12 + Measure(HudNumber, HudNumber.Text);
        return Math.Clamp(Math.Ceiling(width), 150, _settings.WindowWidth);
    }

    private void ResizeForMode()
    {
        double width = _isFocusMode ? HudWidth() : _settings.WindowWidth;
        double height = _isFocusMode ? _settings.VisualPreset switch { "Quiet" => 30, "Readable" => 42, _ => 36 }
            : _page == Page.Timer ? _settings.WindowHeight : _settings.PlanHeight;
        if (_isFocusMode) Hud.CornerRadius = new CornerRadius(height / 2);
        bool right = NearRight, bottom = NearBottom;
        if (right) Left += Width - width;
        if (bottom) Top += Height - height;
        Width = width;
        Height = height;
        ClampWindowToWorkArea();
    }

    private void RestoreWindowBounds()
    {
        Rect work = SystemParameters.WorkArea;
        Width = _settings.WindowWidth;
        Height = _settings.WindowHeight;
        Left = _settings.WindowLeft == -1 ? work.Right - Width - 24 : _settings.WindowLeft;
        Top = _settings.WindowTop == -1 ? work.Top + 24 : _settings.WindowTop;
        ClampWindowToWorkArea();
    }

    private void ClampWindowToWorkArea()
    {
        Rect work = SystemParameters.WorkArea;
        Left = Math.Clamp(Left, work.Left, Math.Max(work.Left, work.Right - Width));
        Top = Math.Clamp(Top, work.Top, Math.Max(work.Top, work.Bottom - Height));
    }

    private void ResizeGrip_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_isFocusMode) return;
        _settings.WindowWidth = Width = Math.Clamp(Width + e.HorizontalChange, MinEditorWidth, 900);
        if (_page == Page.Timer)
            _settings.WindowHeight = Height = Math.Clamp(Height + e.VerticalChange, MinSingleHeight, 600);
        else
            _settings.PlanHeight = Height = Math.Clamp(Height + e.VerticalChange, MinPlanHeight, 840);
    }

    private void ResizeGrip_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        ClampWindowToWorkArea();
        SaveSettings();
    }
}
