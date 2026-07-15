using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using Medulla.Core.Models;
using Medulla.Core.Services;
using Medulla.Native;
using Medulla.Services;

namespace Medulla.ViewModels;

public sealed class TaskbarItemViewModel : ObservableObject
{
    private readonly ApplicationGroupSnapshot? _group;
    private readonly PinnedApplication? _pinnedApplication;
    private readonly IWindowNativeApi _nativeApi;
    private readonly PinnedApplicationService _pins;
    private readonly ProcessLauncher _launcher;
    private readonly DiagnosticLog _log;
    private ImageSource? _icon;
    private bool _isWindowMenuOpen;

    public TaskbarItemViewModel(
        ApplicationGroupSnapshot? group,
        PinnedApplication? pinnedApplication,
        IWindowNativeApi nativeApi,
        PinnedApplicationService pins,
        ProcessLauncher launcher,
        DiagnosticLog log)
    {
        _group = group;
        _pinnedApplication = pinnedApplication;
        _nativeApi = nativeApi;
        _pins = pins;
        _launcher = launcher;
        _log = log;
        Title = pinnedApplication?.DisplayName ?? group?.DisplayName ?? "Application";
        Glyph = Title.Length > 0 ? Title[..1].ToUpperInvariant() : "•";
        IsRunning = group is not null;
        IsPinned = pinnedApplication is not null;
        IsActive = group?.IsActive ?? false;
        IsMinimized = group?.IsMinimized ?? false;
        RequestsAttention = group?.RequestsAttention ?? false;
        WindowCount = group?.Windows.Count ?? 0;
        HasMultipleWindows = WindowCount > 1;
        Windows = new ObservableCollection<WindowEntryViewModel>(
            group?.Windows.Select(window => new WindowEntryViewModel(window, nativeApi, () => IsWindowMenuOpen = false))
            ?? []);

        PrimaryCommand = new AsyncRelayCommand(PrimaryActionAsync, onException: OnCommandException);
        PinCommand = new AsyncRelayCommand(PinAsync, CanPin, OnCommandException);
        UnpinCommand = new AsyncRelayCommand(UnpinAsync, () => IsPinned, OnCommandException);
        CloseAllCommand = new RelayCommand(CloseAll, () => IsRunning);
        _ = LoadIconAsync();
    }

    public string Title { get; }

    public string Glyph { get; }

    public bool IsRunning { get; }

    public bool IsPinned { get; }

    public bool IsActive { get; }

    public bool IsMinimized { get; }

    public bool RequestsAttention { get; }

    public int WindowCount { get; }

    public bool HasMultipleWindows { get; }

    public ObservableCollection<WindowEntryViewModel> Windows { get; }

    public ImageSource? Icon
    {
        get => _icon;
        private set => SetProperty(ref _icon, value);
    }

    public bool IsWindowMenuOpen
    {
        get => _isWindowMenuOpen;
        set => SetProperty(ref _isWindowMenuOpen, value);
    }

    public ICommand PrimaryCommand { get; }

    public ICommand PinCommand { get; }

    public ICommand UnpinCommand { get; }

    public ICommand CloseAllCommand { get; }

    private Task PrimaryActionAsync()
    {
        if (_group is null)
        {
            return _pinnedApplication is null ? Task.CompletedTask : _launcher.LaunchAsync(_pinnedApplication);
        }

        if (_group.Windows.Count > 1)
        {
            IsWindowMenuOpen = !IsWindowMenuOpen;
            return Task.CompletedTask;
        }

        var window = _group.PrimaryWindow;
        if (window.IsForeground && !window.IsMinimized)
        {
            _nativeApi.Minimize(window.Handle);
        }
        else
        {
            _nativeApi.Activate(window.Handle);
        }

        return Task.CompletedTask;
    }

    private bool CanPin() => !IsPinned && !string.IsNullOrWhiteSpace(_group?.ExecutablePath);

    private async Task PinAsync()
    {
        if (_group?.ExecutablePath is not { Length: > 0 } executablePath)
        {
            return;
        }

        await _pins.PinAsync(new PinnedApplication(
            PinnedApplicationService.CreateId(executablePath),
            Title,
            executablePath)).ConfigureAwait(true);
    }

    private Task UnpinAsync() => _pinnedApplication is null
        ? Task.CompletedTask
        : _pins.UnpinAsync(_pinnedApplication.ExecutablePath);

    private void CloseAll()
    {
        if (_group is null)
        {
            return;
        }

        foreach (var window in _group.Windows)
        {
            _nativeApi.Close(window.Handle);
        }
    }

    private async Task LoadIconAsync()
    {
        WindowSnapshot? source = _group?.PrimaryWindow;
        if (source is null && _pinnedApplication is not null)
        {
            source = new WindowSnapshot(
                0,
                0,
                _pinnedApplication.ExecutablePath,
                Title,
                string.Empty,
                0,
                false,
                false,
                false,
                false,
                false,
                false,
                false,
                0,
                false,
                false,
                DateTimeOffset.UtcNow);
        }

        if (source is null)
        {
            return;
        }

        try
        {
            Icon = await _nativeApi.GetIconAsync(source).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is TimeoutException or InvalidOperationException)
        {
            _log.Write("icon.failed", exception);
        }
    }

    private void OnCommandException(Exception exception) => _log.Write("command.failed", exception);
}
