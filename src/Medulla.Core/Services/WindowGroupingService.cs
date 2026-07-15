using Medulla.Core.Models;

namespace Medulla.Core.Services;

public sealed class WindowGroupingService
{
    public IReadOnlyList<ApplicationGroupSnapshot> Group(IEnumerable<WindowSnapshot> windows)
    {
        ArgumentNullException.ThrowIfNull(windows);
        return windows
            .GroupBy(CreateKey, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var ordered = group
                    .OrderByDescending(window => window.IsForeground)
                    .ThenByDescending(window => window.ObservedAt)
                    .ToArray();
                var path = ordered.Select(window => window.ExecutablePath)
                    .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate));
                return new ApplicationGroupSnapshot(
                    group.Key,
                    CreateDisplayName(path, ordered[0]),
                    path,
                    ordered);
            })
            .OrderBy(group => group.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    public static string CreateKey(WindowSnapshot window)
    {
        if (!string.IsNullOrWhiteSpace(window.ExecutablePath))
        {
            return NormalizePath(window.ExecutablePath);
        }

        return $"pid:{window.ProcessId}:{window.ClassName.Trim().ToUpperInvariant()}";
    }

    public static string NormalizePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar).ToUpperInvariant();
    }

    private static string CreateDisplayName(string? path, WindowSnapshot primary)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name;
            }
        }

        return string.IsNullOrWhiteSpace(primary.Title) ? "Application" : primary.Title;
    }
}
