using System.Windows.Threading;
using Medulla.Core.Models;
using Medulla.Core.Services;
using Medulla.Native;

namespace Medulla.Services;

public sealed class WindowTrackerService : IDisposable
{
    private static readonly TimeSpan EventDebounce = TimeSpan.FromMilliseconds(140);
    private static readonly TimeSpan ReconciliationInterval = TimeSpan.FromSeconds(12);
    private readonly IWindowNativeApi _nativeApi;
    private readonly WindowEligibility _eligibility;
    private readonly WindowGroupingService _groupingService;
    private readonly Dispatcher _dispatcher;
    private readonly DiagnosticLog _log;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly object _debounceLock = new();
    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _debounce;
    private IReadOnlyList<ApplicationGroupSnapshot> _groups = [];
    private bool _disposed;

    public WindowTrackerService(
        IWindowNativeApi nativeApi,
        WindowEligibility eligibility,
        WindowGroupingService groupingService,
        Dispatcher dispatcher,
        DiagnosticLog log)
    {
        _nativeApi = nativeApi ?? throw new ArgumentNullException(nameof(nativeApi));
        _eligibility = eligibility ?? throw new ArgumentNullException(nameof(eligibility));
        _groupingService = groupingService ?? throw new ArgumentNullException(nameof(groupingService));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public event EventHandler? GroupsChanged;

    public IReadOnlyList<ApplicationGroupSnapshot> Groups => _groups;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _nativeApi.WindowChanged += OnNativeWindowChanged;
        _nativeApi.Start();
        _ = ReconcileLoopAsync(_lifetime.Token);
        RequestRefresh(immediate: true);
    }

    public void RequestRefresh(bool immediate = false)
    {
        if (_disposed)
        {
            return;
        }

        CancellationTokenSource debounce;
        lock (_debounceLock)
        {
            _debounce?.Cancel();
            _debounce?.Dispose();
            _debounce = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            debounce = _debounce;
        }

        _ = DebouncedRefreshAsync(immediate ? TimeSpan.Zero : EventDebounce, debounce.Token);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _nativeApi.WindowChanged -= OnNativeWindowChanged;
        _lifetime.Cancel();
        lock (_debounceLock)
        {
            _debounce?.Cancel();
            _debounce?.Dispose();
            _debounce = null;
        }

        GC.SuppressFinalize(this);
    }

    private void OnNativeWindowChanged(object? sender, NativeWindowEventArgs args)
    {
        _ = sender;
        _ = args;
        RequestRefresh();
    }

    private async Task DebouncedRefreshAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        try
        {
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }

            await RefreshAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        if (!await _refreshGate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            var snapshots = await _nativeApi.EnumerateWindowsAsync(cancellationToken).ConfigureAwait(false);
            var next = _groupingService.Group(snapshots.Where(_eligibility.IsEligible));
            await _dispatcher.InvokeAsync(() =>
            {
                _groups = next;
                GroupsChanged?.Invoke(this, EventArgs.Empty);
            }, DispatcherPriority.Background, cancellationToken);
        }
        catch (TimeoutException exception)
        {
            _log.Write("windows.timeout", exception);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _log.Write("windows.failed", exception);
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private async Task ReconcileLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(ReconciliationInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                await RefreshAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
