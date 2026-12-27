using System.Collections.Generic;

namespace AdhdFocusOverlay
{
    public class AppSettings
    {
        public string CurrentTask { get; set; } = "Präsentation fertigstellen";
        public int TargetSeconds { get; set; } = 1500;
        public double WindowLeft { get; set; } = -1;
        public double WindowTop { get; set; } = -1;
        public double WindowWidth { get; set; } = 330;
        public double WindowHeight { get; set; } = 220;
        public double Opacity { get; set; } = 0.25;
        public bool StartInFocusMode { get; set; } = false;
        public string VisualPreset { get; set; } = "Clear";
        public bool SoundOnFinish { get; set; } = true;
        public string PauseHotkey { get; set; } = "Ctrl+Shift+P";
        public List<string> RecentTasks { get; set; } = new();
    }
}