using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using NetPulse.Helpers;
using NetPulse.Services;

namespace NetPulse;

public partial class App : Application
{
    public const string RestartedArgument = "--restarted";

    private SingleInstanceService? _singleInstance;
    private AppController? _controller;
    private int _isShowingErrorDialog;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        RegisterGlobalExceptionHandlers();

        // A few lines of text do not need Direct3D; software rendering keeps the GPU driver out of the process.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        var wasRestarted = e.Args.Contains(RestartedArgument, StringComparer.OrdinalIgnoreCase);
        var startMinimized = e.Args.Contains(StartupService.MinimizedArgument, StringComparer.OrdinalIgnoreCase);

        _singleInstance = new SingleInstanceService();
        if (!_singleInstance.TryAcquire(waitForPreviousInstance: wasRestarted))
        {
            _singleInstance = null;
            // An automatic start (--minimized) finding a running copy stays quiet; a user launch opens its window.
            if (!startMinimized)
            {
                SingleInstanceService.SignalRunningInstance();
            }
            Shutdown();
            return;
        }

        // Before the controller loads settings, so an install of the old name (NetSpeedMeter) carries over.
        LegacyInstallMigration.Run();

        _controller = new AppController(Dispatcher);
        _singleInstance.ShowRequested += (_, _) => Dispatcher.BeginInvoke(() => _controller?.RespondToSecondLaunch());
        _controller.Start();

        // Automatic starts (Windows sign-in, Restart as administrator) stay quiet: just the bar and the tray icon.
        if (!startMinimized)
        {
            _controller.ShowMainWindow();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        _controller = null;
        _singleInstance?.Dispose();
        _singleInstance = null;
        base.OnExit(e);
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs eventArgs)
    {
        ReportUnhandledException(eventArgs.Exception, "Unhandled exception on the UI thread.");
        eventArgs.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs eventArgs)
    {
        var exception = eventArgs.ExceptionObject as Exception ?? new InvalidOperationException(eventArgs.ExceptionObject?.ToString());
        ReportUnhandledException(exception, "Unhandled exception on a background thread.");
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs eventArgs)
    {
        ReportUnhandledException(eventArgs.Exception, "Unobserved task exception.");
        eventArgs.SetObserved();
    }

    /// <summary>Logs every error but shows at most one dialog at a time, so a repeating failure cannot flood the screen.</summary>
    private void ReportUnhandledException(Exception exception, string context)
    {
        ErrorLogger.Log(exception, context);
        if (Interlocked.Exchange(ref _isShowingErrorDialog, 1) != 0)
        {
            return;
        }

        try
        {
            MessageBox.Show(
                $"{exception.GetType().Name}: {exception.Message}\n\nDetails were written to:\n{AppPaths.ErrorLogFile}",
                $"{AppPaths.ApplicationName} error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            Volatile.Write(ref _isShowingErrorDialog, 0);
        }
    }
}
