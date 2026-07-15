using Medulla.Core.Services;

namespace Medulla.Services;

public sealed class CortexClient
{
    private readonly ProcessLauncher _launcher;

    public CortexClient(ProcessLauncher launcher)
    {
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
    }

    public Task OpenAsync(string path, CancellationToken cancellationToken = default) =>
        _launcher.LaunchAsync(CortexCommandBuilder.Open(path), cancellationToken);

    public Task RevealAsync(string path, CancellationToken cancellationToken = default) =>
        _launcher.LaunchAsync(CortexCommandBuilder.Reveal(path), cancellationToken);

    public Task PinAsync(string path, CancellationToken cancellationToken = default) =>
        _launcher.LaunchAsync(CortexCommandBuilder.Pin(path), cancellationToken);

    public Task OpenInPaneAsync(string pane, string path, CancellationToken cancellationToken = default) =>
        _launcher.LaunchAsync(CortexCommandBuilder.OpenInPane(pane, path), cancellationToken);
}
