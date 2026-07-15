using System.Diagnostics;
using Medulla.Core.Models;

namespace Medulla.Services;

public sealed class ProcessLauncher
{
    private readonly DiagnosticLog _log;

    public ProcessLauncher(DiagnosticLog log)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public Task LaunchAsync(LauncherEntry entry, CancellationToken cancellationToken = default) =>
        LaunchAsync(
            entry.LaunchPath,
            entry.Arguments,
            entry.WorkingDirectory,
            cancellationToken);

    public Task LaunchAsync(PinnedApplication application, CancellationToken cancellationToken = default) =>
        LaunchAsync(
            application.ExecutablePath,
            application.Arguments,
            application.WorkingDirectory,
            cancellationToken);

    public Task LaunchAsync(ProcessCommand command, CancellationToken cancellationToken = default) =>
        StartWithDeadlineAsync(() =>
        {
            var startInfo = new ProcessStartInfo(command.FileName) { UseShellExecute = false };
            foreach (var argument in command.Arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            _ = Process.Start(startInfo);
        }, cancellationToken);

    private Task LaunchAsync(
        string path,
        string? arguments,
        string? workingDirectory,
        CancellationToken cancellationToken) =>
        StartWithDeadlineAsync(() =>
        {
            var startInfo = new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                Arguments = arguments ?? string.Empty
            };
            if (!string.IsNullOrWhiteSpace(workingDirectory) && Directory.Exists(workingDirectory))
            {
                startInfo.WorkingDirectory = workingDirectory;
            }

            _ = Process.Start(startInfo);
        }, cancellationToken);

    private async Task StartWithDeadlineAsync(Action start, CancellationToken cancellationToken)
    {
        try
        {
            var operation = Task.Run(start, CancellationToken.None);
            await operation.WaitAsync(TimeSpan.FromSeconds(3), cancellationToken).ConfigureAwait(false);
            _log.Write("launch.ok");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _log.Write("launch.failed", exception);
        }
    }
}
