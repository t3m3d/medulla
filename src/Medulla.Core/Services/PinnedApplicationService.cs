using Medulla.Core.Abstractions;
using Medulla.Core.Models;

namespace Medulla.Core.Services;

public sealed class PinnedApplicationService
{
    private readonly ISettingsStore _settingsStore;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private List<PinnedApplication> _applications = [];
    private MedullaSettings _settings = new();

    public PinnedApplicationService(ISettingsStore settingsStore)
    {
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
    }

    public event EventHandler? Changed;

    public event EventHandler? AppearanceChanged;

    public IReadOnlyList<PinnedApplication> Applications => _applications.ToArray();

    public DockAppearanceSettings Appearance => _settings.Appearance;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        _settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        _applications = _settings.PinnedApplications
            .Where(item => !string.IsNullOrWhiteSpace(item.ExecutablePath))
            .DistinctBy(item => item.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public bool IsPinned(string executablePath)
    {
        var id = CreateId(executablePath);
        return _applications.Any(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    public async Task PinAsync(PinnedApplication application, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var id = CreateId(application.ExecutablePath);
            if (_applications.Any(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            var next = _applications.Append(application with { Id = id }).ToList();
            await PersistApplicationsAsync(next, cancellationToken).ConfigureAwait(false);
            _applications = next;
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task UnpinAsync(string executablePath, CancellationToken cancellationToken = default)
    {
        var id = CreateId(executablePath);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        var changed = false;
        try
        {
            var next = _applications
                .Where(item => !string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase))
                .ToList();
            changed = next.Count != _applications.Count;
            if (changed)
            {
                await PersistApplicationsAsync(next, cancellationToken).ConfigureAwait(false);
                _applications = next;
            }
        }
        finally
        {
            _gate.Release();
        }

        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task UpdateAppearanceAsync(
        DockAppearanceSettings appearance,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        var changed = false;
        try
        {
            if (_settings.Appearance == appearance)
            {
                return;
            }

            var next = _settings with { Appearance = appearance };
            await _settingsStore.SaveAsync(next, cancellationToken).ConfigureAwait(false);
            _settings = next;
            changed = true;
        }
        finally
        {
            _gate.Release();
        }

        if (changed)
        {
            AppearanceChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public static string CreateId(string executablePath) => WindowGroupingService.NormalizePath(executablePath);

    private async Task PersistApplicationsAsync(
        List<PinnedApplication> applications,
        CancellationToken cancellationToken)
    {
        var next = _settings with { PinnedApplications = applications };
        await _settingsStore.SaveAsync(next, cancellationToken).ConfigureAwait(false);
        _settings = next;
    }
}
