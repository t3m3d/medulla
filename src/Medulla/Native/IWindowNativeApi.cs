using System.Windows.Media;
using Medulla.Core.Models;

namespace Medulla.Native;

public interface IWindowNativeApi : IDisposable
{
    event EventHandler<NativeWindowEventArgs>? WindowChanged;

    void Start();

    Task<IReadOnlyList<WindowSnapshot>> EnumerateWindowsAsync(CancellationToken cancellationToken = default);

    Task<ImageSource?> GetIconAsync(WindowSnapshot window, CancellationToken cancellationToken = default);

    void Activate(long handle);

    void Minimize(long handle);

    void Close(long handle);
}

public enum NativeWindowEventKind
{
    Changed,
    Foreground,
    Attention,
    Destroyed
}

public sealed class NativeWindowEventArgs(long handle, NativeWindowEventKind kind) : EventArgs
{
    public long Handle { get; } = handle;

    public NativeWindowEventKind Kind { get; } = kind;
}
