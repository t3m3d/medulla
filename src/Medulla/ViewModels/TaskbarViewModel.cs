using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;
using Medulla.Core.Models;
using Medulla.Core.Services;
using Medulla.Models;
using Medulla.Native;
using Medulla.Services;

namespace Medulla.ViewModels;

public sealed class TaskbarViewModel : ObservableObject, IDisposable
{
    private readonly DisplayInfo _display;
    private readonly WindowTrackerService _tracker;
    private readonly PinnedApplicationService _pins;
    private readonly LauncherCatalog _catalog;
    private readonly LauncherIndexService _index;
    private readonly IWindowNativeApi _nativeApi;
    private readonly ProcessLauncher _launcher;
    private readonly DiagnosticLog _log;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _clockTimer;
    private readonly Action _requestExit;
    private List<TaskbarItemViewModel> _allItems = [];
    private int _capacity = 12;
    private bool _isLauncherOpen;
    private bool _isCalendarOpen;
    private bool _isOverflowOpen;
    private string _searchQuery = string.Empty;
    private string _clockText = string.Empty;
    private string _dateText = string.Empty;
    private bool _isLauncherReady;
    private bool _disposed;

    public TaskbarViewModel(
        DisplayInfo display,
        WindowTrackerService tracker,
        PinnedApplicationService pins,
        LauncherCatalog catalog,
        LauncherIndexService index,
        IWindowNativeApi nativeApi,
        ProcessLauncher launcher,
        DiagnosticLog log,
        Dispatcher dispatcher,
        Action requestExit)
    {
        _display = display;
        _tracker = tracker;
        _pins = pins;
        _catalog = catalog;
        _index = index;
        _nativeApi = nativeApi;
        _launcher = launcher;
        _log = log;
        _dispatcher = dispatcher;
        _requestExit = requestExit;
        VisibleItems = [];
        OverflowItems = [];
        LauncherResults = [];
        ToggleLauncherCommand = new RelayCommand(() =>
        {
            IsCalendarOpen = false;
            IsOverflowOpen = false;
            IsLauncherOpen = !IsLauncherOpen;
        });
        ToggleCalendarCommand = new RelayCommand(() =>
        {
            IsLauncherOpen = false;
            IsOverflowOpen = false;
            IsCalendarOpen = !IsCalendarOpen;
        });
        ToggleOverflowCommand = new RelayCommand(() =>
        {
            IsLauncherOpen = false;
            IsCalendarOpen = false;
            IsOverflowOpen = !IsOverflowOpen;
        });
        ExitCommand = new RelayCommand(_requestExit);
        _clockTimer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, OnClockTick, dispatcher);
        _tracker.GroupsChanged += OnDataChanged;
        _pins.Changed += OnDataChanged;
        _catalog.Updated += OnCatalogUpdated;
        _clockTimer.Start();
        UpdateClock();
        RefreshItems();
        RefreshLauncherResults();
    }

    public ObservableCollection<TaskbarItemViewModel> VisibleItems { get; }

    public ObservableCollection<TaskbarItemViewModel> OverflowItems { get; }

    public ObservableCollection<LauncherEntryViewModel> LauncherResults { get; }

    public ICommand ToggleLauncherCommand { get; }

    public ICommand ToggleCalendarCommand { get; }

    public ICommand ToggleOverflowCommand { get; }

    public ICommand ExitCommand { get; }

    public bool HasOverflow => OverflowItems.Count > 0;

    public bool IsLauncherOpen
    {
        get => _isLauncherOpen;
        set => SetProperty(ref _isLauncherOpen, value);
    }

    public bool IsCalendarOpen
    {
        get => _isCalendarOpen;
        set => SetProperty(ref _isCalendarOpen, value);
    }

    public bool IsOverflowOpen
    {
        get => _isOverflowOpen;
        set => SetProperty(ref _isOverflowOpen, value);
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
            {
                RefreshLauncherResults();
            }
        }
    }

    public string ClockText
    {
        get => _clockText;
        private set => SetProperty(ref _clockText, value);
    }

    public string DateText
    {
        get => _dateText;
        private set => SetProperty(ref _dateText, value);
    }

    public bool IsLauncherReady
    {
        get => _isLauncherReady;
        private set => SetProperty(ref _isLauncherReady, value);
    }

    public void UpdateCapacity(int capacity)
    {
        capacity = Math.Max(1, capacity);
        if (_capacity == capacity)
        {
            return;
        }

        _capacity = capacity;
        ApplyOverflow();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _clockTimer.Stop();
        _tracker.GroupsChanged -= OnDataChanged;
        _pins.Changed -= OnDataChanged;
        _catalog.Updated -= OnCatalogUpdated;
        GC.SuppressFinalize(this);
    }

    private void OnDataChanged(object? sender, EventArgs args)
    {
        _ = sender;
        _ = args;
        if (_dispatcher.CheckAccess())
        {
            RefreshItems();
        }
        else
        {
            _ = _dispatcher.InvokeAsync(RefreshItems, DispatcherPriority.Background);
        }
    }

    private void OnCatalogUpdated(object? sender, EventArgs args)
    {
        _ = sender;
        _ = args;
        _ = _dispatcher.InvokeAsync(() =>
        {
            IsLauncherReady = _catalog.IsReady;
            RefreshLauncherResults();
        }, DispatcherPriority.Background);
    }

    private void RefreshItems()
    {
        var groups = _tracker.Groups
            .Where(group => group.Windows.Any(window => window.MonitorHandle == _display.Handle))
            .Select(group => group with
            {
                Windows = group.Windows.Where(window => window.MonitorHandle == _display.Handle).ToArray()
            })
            .ToList();

        var items = new List<TaskbarItemViewModel>();
        foreach (var pin in _pins.Applications)
        {
            var group = groups.FirstOrDefault(candidate =>
                string.Equals(candidate.Key, pin.Id, StringComparison.OrdinalIgnoreCase));
            if (group is not null)
            {
                groups.Remove(group);
            }

            items.Add(new TaskbarItemViewModel(group, pin, _nativeApi, _pins, _launcher, _log));
        }

        items.AddRange(groups.Select(group =>
            new TaskbarItemViewModel(group, null, _nativeApi, _pins, _launcher, _log)));
        _allItems = items;
        ApplyOverflow();
    }

    private void ApplyOverflow()
    {
        Replace(VisibleItems, _allItems.Take(_capacity));
        Replace(OverflowItems, _allItems.Skip(_capacity));
        OnPropertyChanged(nameof(HasOverflow));
        if (!HasOverflow)
        {
            IsOverflowOpen = false;
        }
    }

    private void RefreshLauncherResults()
    {
        var entries = LauncherIndexService.Search(_catalog.Entries, SearchQuery);
        Replace(LauncherResults, entries.Select(entry => new LauncherEntryViewModel(
            entry,
            _launcher,
            _pins,
            _log,
            () => IsLauncherOpen = false)));
        IsLauncherReady = _catalog.IsReady;
    }

    private void OnClockTick(object? sender, EventArgs args)
    {
        _ = sender;
        _ = args;
        UpdateClock();
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        ClockText = now.ToString("h:mm tt");
        DateText = now.ToString("ddd, MMM d");
    }

    private static void Replace<T>(ObservableCollection<T> destination, IEnumerable<T> source)
    {
        destination.Clear();
        foreach (var item in source)
        {
            destination.Add(item);
        }
    }
}
