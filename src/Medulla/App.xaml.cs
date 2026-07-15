using System.Windows;
using System.Windows.Threading;
using Medulla.Core.Services;
using Medulla.Native;
using Medulla.Services;
using Medulla.ViewModels;
using Medulla.Views;
using Microsoft.Win32;

namespace Medulla;

public partial class App : Application
{
    private readonly Dictionary<long, TaskbarWindow> _taskbars = [];
    private readonly CancellationTokenSource _lifetime = new();
    private DiagnosticLog? _log;
    private SingleInstanceCoordinator? _singleInstance;
    private WindowNativeApi? _nativeApi;
    private WindowTrackerService? _tracker;
    private PinnedApplicationService? _pins;
    private AppearanceManager? _appearance;
    private LauncherCatalog? _catalog;
    private LauncherIndexService? _launcherIndex;
    private ProcessLauncher? _processLauncher;
    private MonitorService? _monitorService;
    private bool _isShuttingDown;

    protected override async void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Cerebrum",
            "Medulla");
        _log = new DiagnosticLog(Path.Combine(appData, "logs"));
        _singleInstance = new SingleInstanceCoordinator(() =>
            _ = Dispatcher.InvokeAsync(ActivatePrimaryDock, DispatcherPriority.Send));
        if (!_singleInstance.IsPrimary)
        {
            Shutdown();
            return;
        }

        try
        {
            _log.Write("app.starting");
            var store = new AtomicJsonSettingsStore(Path.Combine(appData, "settings.json"));
            _pins = new PinnedApplicationService(store);
            await _pins.InitializeAsync(_lifetime.Token).ConfigureAwait(true);
            _appearance = new AppearanceManager(_pins, _log);

            _nativeApi = new WindowNativeApi();
            _processLauncher = new ProcessLauncher(_log);
            _monitorService = new MonitorService();
            var roots = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Start Menu", "Programs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows", "Start Menu", "Programs")
            };
            _launcherIndex = new LauncherIndexService(roots, new WindowsShortcutResolver());
            _catalog = new LauncherCatalog(_launcherIndex, _log);
            _tracker = new WindowTrackerService(
                _nativeApi,
                new WindowEligibility((uint)Environment.ProcessId),
                new WindowGroupingService(),
                Dispatcher,
                _log);

            await RefreshDisplaysAsync().ConfigureAwait(true);
            _tracker.Start();
            _ = _catalog.StartAsync(_lifetime.Token);
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            _log.Write("app.ready");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _log.Write("app.start.failed", exception);
            MessageBox.Show(
                "Medulla could not start. See the local diagnostic log for an error code.",
                "Medulla",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            RequestShutdown();
        }
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs args)
    {
        _isShuttingDown = true;
        base.OnSessionEnding(args);
    }

    protected override void OnExit(ExitEventArgs args)
    {
        _isShuttingDown = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _lifetime.Cancel();
        foreach (var taskbar in _taskbars.Values.ToArray())
        {
            taskbar.Close();
        }

        _taskbars.Clear();
        _tracker?.Dispose();
        _nativeApi?.Dispose();
        _singleInstance?.Dispose();
        _lifetime.Dispose();
        if (_log is not null)
        {
            _log.Write("app.stopped");
            _ = _log.DisposeAsync();
        }

        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        base.OnExit(args);
    }

    private async Task RefreshDisplaysAsync()
    {
        if (_monitorService is null
            || _tracker is null
            || _pins is null
            || _catalog is null
            || _launcherIndex is null
            || _nativeApi is null
            || _processLauncher is null
            || _log is null)
        {
            return;
        }

        var displays = await Task.Run(_monitorService.GetDisplays, _lifetime.Token).ConfigureAwait(true);
        var handles = displays.Select(display => display.Handle).ToHashSet();
        foreach (var obsolete in _taskbars.Where(pair => !handles.Contains(pair.Key)).ToArray())
        {
            obsolete.Value.Close();
            _taskbars.Remove(obsolete.Key);
        }

        foreach (var display in displays.Where(display => !_taskbars.ContainsKey(display.Handle)))
        {
            var viewModel = new TaskbarViewModel(
                display,
                _tracker,
                _pins,
                _catalog,
                _launcherIndex,
                _nativeApi,
                _processLauncher,
                _log,
                Dispatcher,
                RequestShutdown);
            var window = new TaskbarWindow(display, viewModel);
            window.Closed += (_, _) => _taskbars.Remove(display.Handle);
            _taskbars.Add(display.Handle, window);
            window.Show();
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs args)
    {
        _ = sender;
        _ = args;
        _ = Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                await RefreshDisplaysAsync().ConfigureAwait(true);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _log?.Write("display.refresh.failed", exception);
            }
        }, DispatcherPriority.Background);
    }

    private void ActivatePrimaryDock()
    {
        var window = _taskbars.Values.FirstOrDefault(taskbar => taskbar.IsVisible);
        if (window is null)
        {
            return;
        }

        window.Topmost = false;
        window.Topmost = true;
        window.Activate();
    }

    private async void RequestShutdown()
    {
        if (_isShuttingDown)
        {
            return;
        }

        _isShuttingDown = true;
        try
        {
            if (_appearance is not null)
            {
                await _appearance.FlushAsync().ConfigureAwait(true);
            }
        }
        catch (Exception exception)
        {
            _log?.Write("appearance.flush.failed", exception);
        }
        finally
        {
            Shutdown();
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs args)
    {
        _ = sender;
        _log?.Write("dispatcher.unhandled", args.Exception);
        args.Handled = true;
    }
}
