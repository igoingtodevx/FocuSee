using System;
using System.Threading;
using System.Windows;

namespace AdhdFocusOverlay
{
    public partial class App : Application
    {
        private static Mutex? _mutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += (s, args) =>
            {
                MessageBox.Show($"Fehler aufgetreten: {args.Exception.Message}\n\n{args.Exception.StackTrace}", "FocuSee Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
                args.Handled = true;
            };

            const string appName = "AdhdFocusOverlay_SingleInstance_Mutex";
            _mutex = new Mutex(true, appName, out bool createdNew);

            if (!createdNew)
            {
                _mutex.Dispose();
                _mutex = null;
                // Wenn bereits eine Instanz läuft, sofort beenden
                MessageBox.Show("FocuSee läuft bereits im Hintergrund.\nDrücke [Ctrl + Shift + Space] oder [F2] zum Umschalten.",
                                "FocuSee", MessageBoxButton.OK, MessageBoxImage.Information);
                Current.Shutdown();
                return;
            }

            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _mutex?.ReleaseMutex();
            base.OnExit(e);
        }
    }
}