using Medulla.Core.Abstractions;
using Medulla.Core.Models;

namespace Medulla.Core.Services;

public sealed class LauncherIndexService
{
    private readonly string[] _roots;
    private readonly IShortcutResolver _shortcutResolver;

    public LauncherIndexService(IEnumerable<string> roots, IShortcutResolver shortcutResolver)
    {
        ArgumentNullException.ThrowIfNull(roots);
        _roots = roots.Where(root => !string.IsNullOrWhiteSpace(root)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        _shortcutResolver = shortcutResolver ?? throw new ArgumentNullException(nameof(shortcutResolver));
    }

    public async Task<IReadOnlyList<LauncherEntry>> BuildAsync(CancellationToken cancellationToken = default)
    {
        var shortcuts = await Task.Run(() => EnumerateShortcuts(cancellationToken), cancellationToken).ConfigureAwait(false);
        var entries = new List<LauncherEntry>(shortcuts.Count);

        foreach (var shortcut in shortcuts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ShortcutTarget? target = null;
            try
            {
                target = await _shortcutResolver.ResolveAsync(shortcut, cancellationToken).ConfigureAwait(false);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (InvalidOperationException)
            {
            }

            var displayName = Path.GetFileNameWithoutExtension(shortcut);
            if (string.IsNullOrWhiteSpace(displayName))
            {
                continue;
            }

            entries.Add(new LauncherEntry(
                shortcut,
                displayName,
                shortcut,
                target?.TargetPath,
                target?.Arguments,
                target?.WorkingDirectory));
        }

        return entries
            .DistinctBy(entry => entry.Id, StringComparer.OrdinalIgnoreCase)
            .OrderBy(entry => entry.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    public static IReadOnlyList<LauncherEntry> Search(
        IReadOnlyList<LauncherEntry> entries,
        string? query,
        int maximumResults = 40)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (maximumResults <= 0)
        {
            return [];
        }

        if (string.IsNullOrWhiteSpace(query))
        {
            return entries.Take(maximumResults).ToArray();
        }

        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return entries
            .Select(entry => (Entry: entry, Score: Score(entry.DisplayName, terms)))
            .Where(candidate => candidate.Score >= 0)
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.Entry.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .Take(maximumResults)
            .Select(candidate => candidate.Entry)
            .ToArray();
    }

    private List<string> EnumerateShortcuts(CancellationToken cancellationToken)
    {
        var shortcuts = new List<string>();
        foreach (var root in _roots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (Directory.Exists(root))
                {
                    shortcuts.AddRange(Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories));
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return shortcuts;
    }

    private static int Score(string value, IReadOnlyList<string> terms)
    {
        var score = 0;
        foreach (var term in terms)
        {
            var index = value.IndexOf(term, StringComparison.CurrentCultureIgnoreCase);
            if (index < 0)
            {
                return -1;
            }

            score += index == 0 ? 100 : 30;
            score -= index;
        }

        return score;
    }
}
