namespace Medulla.Core.Abstractions;

public interface IShortcutResolver
{
    ValueTask<ShortcutTarget?> ResolveAsync(string shortcutPath, CancellationToken cancellationToken = default);
}

public sealed record ShortcutTarget(string? TargetPath, string? Arguments, string? WorkingDirectory);
