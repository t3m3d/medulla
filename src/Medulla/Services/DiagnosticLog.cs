using System.Threading.Channels;

namespace Medulla.Services;

public sealed class DiagnosticLog : IAsyncDisposable
{
    private readonly Channel<string> _entries = Channel.CreateBounded<string>(new BoundedChannelOptions(512)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
        SingleWriter = false
    });
    private readonly string _logPath;
    private readonly Task _writerTask;

    public DiagnosticLog(string logDirectory)
    {
        Directory.CreateDirectory(logDirectory);
        _logPath = Path.Combine(logDirectory, "medulla-diagnostic.log");
        _writerTask = Task.Run(WriteLoopAsync);
    }

    public void Write(string eventCode, Exception? exception = null)
    {
        if (string.IsNullOrWhiteSpace(eventCode))
        {
            return;
        }

        var exceptionType = exception is null ? string.Empty : $" {exception.GetType().Name}";
        _entries.Writer.TryWrite($"{DateTimeOffset.UtcNow:O} {eventCode}{exceptionType}");
    }

    public async ValueTask DisposeAsync()
    {
        _entries.Writer.TryComplete();
        try
        {
            await _writerTask.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
        }
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            await foreach (var entry in _entries.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                await File.AppendAllTextAsync(_logPath, entry + Environment.NewLine).ConfigureAwait(false);
                TrimIfNecessary();
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private void TrimIfNecessary()
    {
        try
        {
            var info = new FileInfo(_logPath);
            if (info.Exists && info.Length > 2 * 1024 * 1024)
            {
                File.Move(_logPath, _logPath + ".previous", overwrite: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
