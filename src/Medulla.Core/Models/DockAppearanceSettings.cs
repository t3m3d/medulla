namespace Medulla.Core.Models;

public sealed record DockAppearanceSettings
{
    public string Theme { get; init; } = "Cerebrum";

    public bool TransparencyEnabled { get; init; } = true;

    public double Opacity { get; init; } = 0.94;

    public double Scale { get; init; } = 1.0;

    public double CornerRadius { get; init; } = 20.0;

    public string Alignment { get; init; } = "Center";

    public string? AccentColor { get; init; }
}
