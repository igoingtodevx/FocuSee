/**
 * Portfolio Project Definition for sejerlaenner.tech
 * Ready to copy-paste into your portfolio's projects data configuration.
 */

export interface PortfolioProject {
  slug: string;
  title: string;
  descriptor: string;
  shortDescription: string;
  homepageDescriptor: string;
  homepageDescription: string;
  myRole: string[];
  stack: string[];
  liveUrl?: string;
  sourceUrl?: string;
  context: string;
  system: string;
  highlights: {
    id: string;
    title: string;
    description: string;
  }[];
  architectureCopy: string;
  architecture: {
    flow: string[];
    branches: string[];
    outcome: string;
    infra: string[];
  };
  verification: string[];
  qualityMetrics: {
    label: string;
    value: string;
  }[];
}

export const adhdFocusOverlayProject: PortfolioProject = {
  slug: 'adhd-focus-overlay',
  title: 'FocuSee',
  descriptor: 'Native Windows HUD · Win32 Click-Through · Calm Focus Sessions',
  shortDescription: 'A lightweight, translucent Windows desktop HUD designed for ADHD time blindness that never steals focus, blocks clicks, or grows into a productivity dashboard.',
  homepageDescriptor: 'Native Windows HUD · Win32 Click-Through',
  homepageDescription: 'A native, hardware-accelerated ambient focus overlay in C# and .NET 8 that keeps active tasks in view without stealing focus or intercepting mouse clicks.',
  myRole: [
    'Conceived the product around zero-friction ambient awareness and true OS-level click-through.',
    'Evaluated and rejected Electron bloat in favour of a lightweight native C# / .NET 8 architecture.',
    'Engineered low-level Win32 interop for layered hardware composition and global hotkey handling.',
    'Designed the dual-mode interaction model (interactive edit mode vs. pass-through focus mode).',
    'Added a one-step Start Focus flow, a custom resize grip, local recent-task memory, corner placement, and restrained visual presets.',
    'Steered the AI-assisted implementation, diagnosed edge cases in window lifecycle hooks, and verified deployment as a single-file binary.'
  ],
  stack: [
    'C#',
    '.NET 8',
    'WPF / XAML',
    'Win32 API (user32.dll)',
    'Single-File Deployment'
  ],
  liveUrl: 'https://github.com/igoingtodevx/AdhdFocusOverlay/releases',
  sourceUrl: 'https://github.com/igoingtodevx/AdhdFocusOverlay',
  context: `Traditional timer and task applications actively compete for attention. They cover crucial workspace real estate, require manual repositioning, steal keyboard focus, and intercept mouse clicks. For neurodivergent individuals with ADHD, this constant friction breaks fragile hyperfocus states.

FocuSee was built on the inverse principle: an ambient Heads-Up Display that remains permanently visible on top of all windows, while turning completely click-through and translucent in focus mode.

Every mouse click passes straight through to whatever tool the user is working in—whether in an IDE, terminal, or browser.`,
  system: `The application is built in C# targeting modern .NET 8 with WPF hardware-accelerated composition.

At its core, a deterministic state machine toggles between an interactive Edit Mode and a transparent Focus Mode. Switching to Focus Mode invokes Win32 API interop via P/Invoke (user32.dll) to inject WS_EX_TRANSPARENT, WS_EX_LAYERED, and WS_EX_NOACTIVATE into the window's extended styles. This hands hit-testing authority entirely over to the Windows desktop compositor, passing all mouse clicks through with zero latency.

Global system hotkeys (RegisterHotKey / WM_HOTKEY hook) ensure instant mode switching and configurable pause/resume from anywhere in the OS without activating or stealing focus. High-precision stopwatch mathematics eliminate timer drift across pause/resume cycles, while the local JSON store persists the window size, position, visual preset, recent tasks, and selected pause shortcut.`,
  highlights: [
    {
      id: 'native-click-through',
      title: 'Real Win32 Click-Through',
      description: 'Mice clicks pass directly to background apps via native OS-level WS_EX_TRANSPARENT, eliminating accidental interaction.'
    },
    {
      id: 'native-vs-electron',
      title: 'Native Performance over Runtime Bloat',
      description: 'Delivered as an autonomous ~14 MB single-file executable consuming < 35 MB RAM, avoiding the 200 MB overhead of Electron.'
    },
    {
      id: 'high-contrast-hud',
      title: 'High-Contrast Translucent Vector HUD',
      description: 'GPU-rendered drop shadows and dual-state alpha blending keep text and timer readouts legible over chaotic multi-monitor workspaces.'
    },
    {
      id: 'zero-drift-math',
      title: 'Decoupled Session Stopwatch',
      description: 'Elapsed session time is computed against high-precision hardware timestamps, avoiding UI-thread drift and progress bar distortion.'
    },
    {
      id: 'calm-controls',
      title: 'Small Surface, Useful Memory',
      description: 'Resizable bounds, corner placement, three visual presets, recent local tasks, and a quiet completion state add comfort without turning FocuSee into a task manager.'
    }
  ],
  architectureCopy: 'Global Hotkey / UI Input → Win32 Message Hook (WM_HOTKEY) → Deterministic State Engine → Window Extended Styles (WS_EX_LAYERED | WS_EX_TRANSPARENT) → GPU-accelerated WPF Vector Composition.',
  architecture: {
    flow: [
      'Global Hotkey / Input',
      'Win32 Message Hook',
      'Mode State Machine',
      'Extended Window Styles',
      'Hardware Alpha Composition'
    ],
    branches: [
      'Interactive Edit Mode (Task & Timer Configuration)',
      'Click-Through Focus Mode (WS_EX_TRANSPARENT)',
      'Zero-Drift Stopwatch Engine'
    ],
    outcome: 'Zero-friction ambient desktop companion',
    infra: [
      'C# .NET 8 BCL',
      'WPF Hardware Rendering',
      'Win32 user32.dll Interop',
      'Self-Contained Single-File Executable'
    ]
  },
  verification: [
    'Self-contained single-file publish builds with zero external NuGet dependencies',
    'Zero unhandled exceptions and robust DispatcherUnhandledException boundary',
    'Native click-through pass-through verified across IDEs, web browsers, and full-screen tools',
    'Global hotkey registration (Ctrl+Shift+Space, F2, and configurable pause shortcut) tested and confirmed.',
    'Resizable window bounds, corner placement, visual presets, recent-task memory, and calm completion state implemented in the local state model.',
    'Persistent JSON state store with automatic fallback for corrupted or legacy configurations',
    'Memory consumption verified under 35 MB working set'
  ],
  qualityMetrics: [
    { label: 'Startup Time', value: '< 150 ms' },
    { label: 'RAM Footprint', value: '< 35 MB' },
    { label: 'Binary Size', value: '~14 MB' },
    { label: 'External Dependencies', value: '0' },
    { label: 'Click Latency', value: '0 ms (OS Native)' },
    { label: 'OS Compatibility', value: 'Windows 10 / 11 (64-Bit)' }
  ]
};
