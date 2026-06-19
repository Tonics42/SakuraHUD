using System.Threading;
using System.Windows;
using System.Windows.Threading;
using SakuraHUD.Settings;
using WinApp = System.Windows.Application;
using WinBox = System.Windows.MessageBox;

namespace SakuraHUD;

public partial class App : WinApp
{
    private static Mutex? _mutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        _mutex = new Mutex(true, "SakuraHUD_SingleInstance", out bool isNew);
        if (!isNew)
        {
            WinBox.Show("SakuraHUD is already running.", "SakuraHUD",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);

        var settings = SettingsService.Load();
        var window   = new MainWindow(settings);
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // ReleaseMutex throws if this instance never actually owned it — true
        // whenever a second instance hits the "already running" branch above
        // and is just exiting cleanly, not an error worth surfacing.
        try { _mutex?.ReleaseMutex(); } catch (ApplicationException) { }
        _mutex?.Dispose();
        base.OnExit(e);
    }

    // Catches anything unanticipated on the UI thread — covers the vast majority
    // of this app's code (rendering, menu handlers, settings I/O) — so a stranger
    // on itch.io sees a short message instead of a raw .NET crash dialog.
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WinBox.Show($"SakuraHUD hit an unexpected error and needs to close:\n\n{e.Exception.Message}",
            "SakuraHUD", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
        Shutdown();
    }

    // Background-thread exceptions (e.g. ETW) can't be prevented from terminating
    // the process by this point, but a best-effort message beats a silent/Watson
    // crash with zero context for the user.
    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        try
        {
            WinBox.Show($"SakuraHUD hit a fatal error and must close:\n\n{(e.ExceptionObject as Exception)?.Message}",
                "SakuraHUD", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch { }
    }
}
