using Medulla.Core.Models;

namespace Medulla.Core.Services;

public static class CortexCommandBuilder
{
    public static ProcessCommand Open(string path) => BuildPathCommand("--open", path);

    public static ProcessCommand Reveal(string path) => BuildPathCommand("--reveal", path);

    public static ProcessCommand Pin(string path) => BuildPathCommand("--pin", path);

    public static ProcessCommand OpenInPane(string pane, string path)
    {
        if (!string.Equals(pane, "left", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(pane, "right", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentOutOfRangeException(nameof(pane), "Pane must be 'left' or 'right'.");
        }

        ValidatePath(path);
        return new ProcessCommand("cortex.exe", ["--pane", pane.ToLowerInvariant(), "--open", path]);
    }

    private static ProcessCommand BuildPathCommand(string verb, string path)
    {
        ValidatePath(path);
        return new ProcessCommand("cortex.exe", [verb, path]);
    }

    private static void ValidatePath(string path) => ArgumentException.ThrowIfNullOrWhiteSpace(path);
}
