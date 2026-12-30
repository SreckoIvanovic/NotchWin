using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;

namespace NotchWin.Tests;

/// <summary>
/// One thread for everything that WPF wants to have on a thread of its own, with the notch's theme loaded. The app's own
/// start is left out: it would change what the person running the tests has set to start with Windows.
/// </summary>
public sealed class WpfThread : IDisposable
{
    public const string Name = "WPF";

    private readonly Dispatcher _dispatcher;

    public WpfThread()
    {
        var ready = new TaskCompletionSource<Dispatcher>();
        var thread = new Thread(() =>
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/NotchWin;component/Theme.xaml") });
            ready.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        _dispatcher = ready.Task.GetAwaiter().GetResult();
    }

    public void Run(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        _dispatcher.Invoke(() =>
        {
            try { test(); }
            catch (Exception ex) { failure = ExceptionDispatchInfo.Capture(ex); }
        });
        failure?.Throw();
    }

    public void Dispose() => _dispatcher.InvokeShutdown();
}

[CollectionDefinition(WpfThread.Name)]
public sealed class WpfCollection : ICollectionFixture<WpfThread>;
