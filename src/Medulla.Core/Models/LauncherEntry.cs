namespace Medulla.Core.Models;

public sealed record LauncherEntry(
    string Id,
    string DisplayName,
    string ShortcutPath,
    string? TargetPath,
    string? Arguments,
    string? WorkingDirectory)
{
    public string LaunchPath => string.IsNullOrWhiteSpace(TargetPath) ? ShortcutPath : TargetPath;
}
