using System.Windows;
using System.Windows.Media;
using Medulla.Core.Models;
using Medulla.Core.Services;

namespace Medulla.Services;

public sealed class AppearanceManager
{
    private readonly PinnedApplicationService _settingsService;
    private readonly DiagnosticLog _log;
    private readonly object _saveLock = new();
    private CancellationTokenSource? _saveCancellation;

    public AppearanceManager(PinnedApplicationService settingsService, DiagnosticLog log)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        CurrentSettings = Sanitize(settingsService.Appearance);
        Current = this;
        ApplyResources();
    }

    public static AppearanceManager? Current { get; private set; }

    public event EventHandler? Changed;

    public DockAppearanceSettings CurrentSettings { get; private set; }

    public double ReservedHeightDip => 76 * CurrentSettings.Scale;

    public void Update(Func<DockAppearanceSettings, DockAppearanceSettings> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        var next = Sanitize(update(CurrentSettings));
        if (next == CurrentSettings)
        {
            return;
        }

        CurrentSettings = next;
        ApplyResources();
        Changed?.Invoke(this, EventArgs.Empty);
        ScheduleSave();
    }

    public void ApplyPreset(string theme)
    {
        Update(settings => settings with
        {
            Theme = NormalizeTheme(theme),
            AccentColor = null
        });
    }

    public void Reset() => Update(_ => new DockAppearanceSettings());

    public static bool IsValidAccent(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        try
        {
            _ = (Color)ColorConverter.ConvertFromString(value);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    public Task FlushAsync(CancellationToken cancellationToken = default)
    {
        lock (_saveLock)
        {
            _saveCancellation?.Cancel();
            _saveCancellation?.Dispose();
            _saveCancellation = null;
        }

        return _settingsService.UpdateAppearanceAsync(CurrentSettings, cancellationToken);
    }

    private void ApplyResources()
    {
        var palette = Palette.For(CurrentSettings.Theme);
        var accent = IsValidAccent(CurrentSettings.AccentColor)
            ? ParseColor(CurrentSettings.AccentColor!)
            : ParseColor(palette.Accent);
        var opacity = CurrentSettings.TransparencyEnabled ? CurrentSettings.Opacity : 1.0;
        var resources = Application.Current.Resources;
        resources["InkBrush"] = Brush(palette.Ink);
        resources["SurfaceBrush"] = Brush(palette.Surface, opacity);
        resources["ElevatedBrush"] = Brush(palette.Elevated, Math.Clamp(opacity + 0.03, 0.72, 1.0));
        resources["FlyoutBrush"] = Brush(palette.Flyout, Math.Clamp(opacity + 0.04, 0.76, 0.99));
        resources["TextBrush"] = Brush(palette.Text);
        resources["MutedBrush"] = Brush(palette.Muted);
        resources["AccentBrush"] = new SolidColorBrush(accent);
        resources["DockBorderBrush"] = Brush(palette.Border, Math.Clamp(opacity + 0.06, 0.55, 1.0));
        resources["LogoStartColor"] = ParseColor(palette.LogoStart);
        resources["LogoMiddleColor"] = ParseColor(palette.LogoMiddle);
        resources["LogoEndColor"] = ParseColor(palette.LogoEnd);
    }

    private void ScheduleSave()
    {
        CancellationTokenSource cancellation;
        lock (_saveLock)
        {
            _saveCancellation?.Cancel();
            _saveCancellation?.Dispose();
            _saveCancellation = new CancellationTokenSource();
            cancellation = _saveCancellation;
        }

        _ = SaveAfterDelayAsync(CurrentSettings, cancellation.Token);
    }

    private async Task SaveAfterDelayAsync(DockAppearanceSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(220), cancellationToken).ConfigureAwait(false);
            await _settingsService.UpdateAppearanceAsync(settings, cancellationToken).ConfigureAwait(false);
            _log.Write("appearance.saved");
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            _log.Write("appearance.save.failed", exception);
        }
    }

    private static DockAppearanceSettings Sanitize(DockAppearanceSettings settings) => settings with
    {
        Theme = NormalizeTheme(settings.Theme),
        Opacity = Math.Clamp(settings.Opacity, 0.45, 1.0),
        Scale = Math.Clamp(settings.Scale, 0.82, 1.15),
        CornerRadius = Math.Clamp(settings.CornerRadius, 6, 32),
        Alignment = settings.Alignment is "Left" or "Right" ? settings.Alignment : "Center",
        AccentColor = IsValidAccent(settings.AccentColor) ? settings.AccentColor : null
    };

    private static string NormalizeTheme(string? theme) => theme?.Trim().ToUpperInvariant() switch
    {
        "KRYPTON" => "Krypton",
        "GRAPHITE" => "Graphite",
        "FROST" => "Frost",
        _ => "Cerebrum"
    };

    private static SolidColorBrush Brush(string color, double opacity = 1.0) => new(ParseColor(color))
    {
        Opacity = opacity
    };

    private static Color ParseColor(string color) => (Color)ColorConverter.ConvertFromString(color);

    private sealed record Palette(
        string Ink,
        string Surface,
        string Elevated,
        string Flyout,
        string Text,
        string Muted,
        string Accent,
        string Border,
        string LogoStart,
        string LogoMiddle,
        string LogoEnd)
    {
        public static Palette For(string theme) => theme switch
        {
            "Krypton" => new(
                "#001413", "#001C1B", "#123E3C", "#002827", "#F3FFFF", "#8BD3D3",
                "#97E9EE", "#6FB7B7", "#B5FEFE", "#2CCFC1", "#006864"),
            "Graphite" => new(
                "#0B0B0D", "#18181C", "#303036", "#202024", "#FAFAFC", "#A6A6AE",
                "#D5D5DB", "#65656E", "#FFFFFF", "#9B9BA4", "#484850"),
            "Frost" => new(
                "#DCE6F2", "#EAF1FA", "#FFFFFF", "#E4EDF7", "#142033", "#56677E",
                "#3977D5", "#FFFFFF", "#FFFFFF", "#87B8F7", "#3977D5"),
            _ => new(
                "#0B0D13", "#1A1E29", "#272C39", "#171A23", "#F4F6FB", "#9EA7B7",
                "#7C8CFF", "#FFFFFF", "#98A4FF", "#6574E7", "#3D46A1")
        };
    }
}
