using System.Collections.Generic;

namespace AdhdFocusOverlay
{
    public sealed record ApiProfile(string Name, string Endpoint, string Format);

    public class AppSettings
    {
        public string PlanningProvider { get; set; } = "Claude";
        public Dictionary<string, string> Models { get; set; } = new();
        public List<ApiProfile> ApiProfiles { get; set; } = new();
        public string CurrentTask { get; set; } = "";
        public int TargetSeconds { get; set; } = 1500;
        public double WindowLeft { get; set; } = -1;
        public double WindowTop { get; set; } = -1;
        public double WindowWidth { get; set; } = 410;
        public double WindowHeight { get; set; } = 178;
        public double PlanHeight { get; set; } = 364;
        public int BreakMinutes { get; set; }
        public bool StartInFocusMode { get; set; } = false;
        public string VisualPreset { get; set; } = "Clear";
        public bool SoundOnFinish { get; set; } = true;
        public string PauseHotkey { get; set; } = "Ctrl+Shift+P";
        public List<string> RecentTasks { get; set; } = new();
    }
}