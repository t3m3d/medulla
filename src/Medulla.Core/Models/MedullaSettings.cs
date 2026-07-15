namespace Medulla.Core.Models;

public sealed record MedullaSettings
{
    public int SchemaVersion { get; init; } = 2;

    public List<PinnedApplication> PinnedApplications { get; init; } = [];

    public DockAppearanceSettings Appearance { get; init; } = new();
}
