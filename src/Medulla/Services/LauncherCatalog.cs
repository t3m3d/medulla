using Medulla.Core.Models;
using Medulla.Core.Services;

namespace Medulla.Services;

public sealed class LauncherCatalog
{
    private readonly LauncherIndexService _index;
    private readonly DiagnosticLog _log;
    private Task? _buildTask;

    public LauncherCatalog(LauncherIndexService index, DiagnosticLog log)
    {
        _index = index ?? throw new ArgumentNullException(nameof(index));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public event EventHandler? Updated;

    public IReadOnlyList<LauncherEntry> Entries { get; private set; } = [];

    public bool IsReady { get; private set; }

    public Task StartAsync(CancellationToken cancellationToken = default) =>
        _buildTask ??= BuildAsync(cancellationToken);

    private async Task BuildAsync(CancellationToken cancellationToken)
    {
        try
        {
            Entries = await _index.BuildAsync(cancellationToken).ConfigureAwait(false);
            IsReady = true;
            _log.Write("launcher.indexed");
            Updated?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _log.Write("launcher.failed", exception);
        }
    }
}
