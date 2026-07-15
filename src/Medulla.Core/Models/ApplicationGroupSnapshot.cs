namespace Medulla.Core.Models;

public sealed record ApplicationGroupSnapshot(
    string Key,
    string DisplayName,
    string? ExecutablePath,
    IReadOnlyList<WindowSnapshot> Windows)
{
    public bool IsActive => Windows.Any(window => window.IsForeground);

    public bool IsMinimized => Windows.Count > 0 && Windows.All(window => window.IsMinimized);

    public bool RequestsAttention => Windows.Any(window => window.RequestsAttention);

    public WindowSnapshot PrimaryWindow =>
        Windows.FirstOrDefault(window => window.IsForeground)
        ?? Windows.OrderByDescending(window => window.ObservedAt).First();
}
