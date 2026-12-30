using System.Windows;
using NotchWin.Services;

namespace NotchWin;

public partial class App : Application
{
    private Mutex? _single;
    private EventWaitHandle? _reveal;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _single = new Mutex(true, "NotchWin.SingleInstance", out bool isFirst);
        _reveal = new EventWaitHandle(false, EventResetMode.AutoReset, "NotchWin.Reveal");
        if (!isFirst)
        {
            // Someone who starts it again is looking for it, so the running copy shows itself
            if (!AutoStart.StartedThis(e.Args)) _reveal.Set();
            Shutdown();
            return;
        }

        Log.Write($"Started (pid {Environment.ProcessId})");
        DispatcherUnhandledException += (_, ex) =>
        {
            Log.Write("UI error: " + ex.Exception);
            ex.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => Log.Write("Fatal: " + ex.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, ex) => { Log.Write("Task error: " + ex.Exception); ex.SetObserved(); };

        var settings = Settings.Load();
        AutoStart.Apply(settings.AutoStart);

        var window = new MainWindow(settings);
        window.Show();
        ThreadPool.RegisterWaitForSingleObject(_reveal, (_, _) => Dispatcher.BeginInvoke(window.Reveal), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (MainWindow != null) Log.Write($"Exit (code {e.ApplicationExitCode})");
        base.OnExit(e);
    }
}
