using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Medulla.Core.Models;

namespace Medulla.Native;

public sealed class WindowNativeApi : IWindowNativeApi
{
    private const int GclpIcon = -14;
    private const int GclpIconSmall = -34;
    private readonly NativeMethods.WinEventDelegate _eventCallback;
    private readonly ConcurrentDictionary<long, byte> _attentionWindows = new();
    private readonly List<IntPtr> _eventHooks = [];
    private bool _disposed;

    public WindowNativeApi()
    {
        _eventCallback = OnWinEvent;
    }

    public event EventHandler<NativeWindowEventArgs>? WindowChanged;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_eventHooks.Count > 0)
        {
            return;
        }

        AddHook(NativeMethods.EventSystemAlert, NativeMethods.EventSystemAlert);
        AddHook(NativeMethods.EventSystemForeground, NativeMethods.EventSystemForeground);
        AddHook(NativeMethods.EventSystemMinimizeStart, NativeMethods.EventSystemMinimizeEnd);
        AddHook(NativeMethods.EventObjectCreate, NativeMethods.EventObjectNameChange);
    }

    public async Task<IReadOnlyList<WindowSnapshot>> EnumerateWindowsAsync(CancellationToken cancellationToken = default)
    {
        var operation = Task.Run(EnumerateWindows, CancellationToken.None);
        return await operation.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
    }

    public async Task<ImageSource?> GetIconAsync(WindowSnapshot window, CancellationToken cancellationToken = default)
    {
        var operation = Task.Run(() => GetWindowIcon(window), CancellationToken.None);
        return await operation.WaitAsync(TimeSpan.FromMilliseconds(900), cancellationToken).ConfigureAwait(false);
    }

    public void Activate(long handle)
    {
        var windowHandle = new IntPtr(handle);
        _ = NativeMethods.ShowWindowAsync(
            windowHandle,
            NativeMethods.IsIconic(windowHandle) ? NativeMethods.SwRestore : NativeMethods.SwShow);
        _ = NativeMethods.SetForegroundWindow(windowHandle);
    }

    public void Minimize(long handle) =>
        _ = NativeMethods.ShowWindowAsync(new IntPtr(handle), NativeMethods.SwMinimize);

    public void Close(long handle) =>
        _ = NativeMethods.PostMessage(new IntPtr(handle), NativeMethods.WmClose, IntPtr.Zero, IntPtr.Zero);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var hook in _eventHooks)
        {
            if (hook != IntPtr.Zero)
            {
                _ = NativeMethods.UnhookWinEvent(hook);
            }
        }

        _eventHooks.Clear();
        GC.SuppressFinalize(this);
    }

    private IReadOnlyList<WindowSnapshot> EnumerateWindows()
    {
        var windows = new List<WindowSnapshot>();
        var foreground = NativeMethods.GetForegroundWindow();
        _ = NativeMethods.EnumWindows((windowHandle, _) =>
        {
            var snapshot = CreateSnapshot(windowHandle, foreground);
            if (snapshot is not null)
            {
                windows.Add(snapshot);
            }

            return true;
        }, IntPtr.Zero);
        return windows;
    }

    private WindowSnapshot? CreateSnapshot(IntPtr windowHandle, IntPtr foreground)
    {
        _ = NativeMethods.GetWindowThreadProcessId(windowHandle, out var processId);
        if (processId == 0)
        {
            return null;
        }

        var style = NativeMethods.GetWindowLongPtr(windowHandle, NativeMethods.GwlStyle).ToInt64();
        var exStyle = NativeMethods.GetWindowLongPtr(windowHandle, NativeMethods.GwlExStyle).ToInt64();
        var owner = NativeMethods.GetWindow(windowHandle, NativeMethods.GwOwner);
        var cloaked = NativeMethods.DwmGetWindowAttribute(
            windowHandle,
            NativeMethods.DwmwaCloaked,
            out var cloakedValue,
            sizeof(int)) == 0 && cloakedValue != 0;
        return new WindowSnapshot(
            windowHandle.ToInt64(),
            processId,
            ReadExecutablePath(processId),
            ReadWindowText(windowHandle),
            ReadClassName(windowHandle),
            owner.ToInt64(),
            NativeMethods.IsWindowVisible(windowHandle),
            cloaked,
            (exStyle & NativeMethods.WsExToolWindow) != 0,
            (exStyle & NativeMethods.WsExAppWindow) != 0,
            (style & NativeMethods.WsChild) != 0,
            (exStyle & NativeMethods.WsExNoActivate) != 0,
            NativeMethods.IsIconic(windowHandle),
            NativeMethods.MonitorFromWindow(windowHandle, NativeMethods.MonitorDefaultToNearest).ToInt64(),
            windowHandle == foreground,
            _attentionWindows.ContainsKey(windowHandle.ToInt64()),
            DateTimeOffset.UtcNow);
    }

    private static string ReadWindowText(IntPtr windowHandle)
    {
        var length = Math.Clamp(NativeMethods.GetWindowTextLength(windowHandle), 0, 4095);
        var builder = new StringBuilder(length + 1);
        _ = NativeMethods.GetWindowText(windowHandle, builder, builder.Capacity);
        return builder.ToString();
    }

    private static string ReadClassName(IntPtr windowHandle)
    {
        var builder = new StringBuilder(256);
        _ = NativeMethods.GetClassName(windowHandle, builder, builder.Capacity);
        return builder.ToString();
    }

    private static string? ReadExecutablePath(uint processId)
    {
        var processHandle = NativeMethods.OpenProcess(
            NativeMethods.ProcessQueryLimitedInformation,
            inheritHandle: false,
            processId);
        if (processHandle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var capacity = 32768u;
            var builder = new StringBuilder((int)capacity);
            return NativeMethods.QueryFullProcessImageName(processHandle, 0, builder, ref capacity)
                ? builder.ToString()
                : null;
        }
        finally
        {
            _ = NativeMethods.CloseHandle(processHandle);
        }
    }

    private static ImageSource? GetWindowIcon(WindowSnapshot window)
    {
        var iconHandle = GetBorrowedWindowIcon(new IntPtr(window.Handle));
        if (iconHandle != IntPtr.Zero)
        {
            return CreateFrozenBitmap(iconHandle);
        }

        if (string.IsNullOrWhiteSpace(window.ExecutablePath))
        {
            return null;
        }

        var info = new NativeMethods.ShellFileInfo();
        _ = NativeMethods.SHGetFileInfo(
            window.ExecutablePath,
            NativeMethods.FileAttributeNormal,
            ref info,
            (uint)Marshal.SizeOf<NativeMethods.ShellFileInfo>(),
            NativeMethods.ShgfiIcon | NativeMethods.ShgfiLargeIcon);
        if (info.IconHandle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return CreateFrozenBitmap(info.IconHandle);
        }
        finally
        {
            _ = NativeMethods.DestroyIcon(info.IconHandle);
        }
    }

    private static IntPtr GetBorrowedWindowIcon(IntPtr windowHandle)
    {
        var iconHandle = IntPtr.Zero;
        if (windowHandle != IntPtr.Zero)
        {
            _ = NativeMethods.SendMessageTimeout(
                windowHandle,
                NativeMethods.WmGetIcon,
                new IntPtr(NativeMethods.IconSmall2),
                IntPtr.Zero,
                NativeMethods.SmtoAbortIfHung,
                75,
                out iconHandle);
            if (iconHandle == IntPtr.Zero)
            {
                _ = NativeMethods.SendMessageTimeout(
                    windowHandle,
                    NativeMethods.WmGetIcon,
                    new IntPtr(NativeMethods.IconSmall),
                    IntPtr.Zero,
                    NativeMethods.SmtoAbortIfHung,
                    75,
                    out iconHandle);
            }

            if (iconHandle == IntPtr.Zero)
            {
                iconHandle = NativeMethods.GetClassLongPtr(windowHandle, GclpIconSmall);
            }

            if (iconHandle == IntPtr.Zero)
            {
                iconHandle = NativeMethods.GetClassLongPtr(windowHandle, GclpIcon);
            }
        }

        return iconHandle;
    }

    private static BitmapSource CreateFrozenBitmap(IntPtr iconHandle)
    {
        var bitmap = Imaging.CreateBitmapSourceFromHIcon(
            iconHandle,
            Int32Rect.Empty,
            BitmapSizeOptions.FromWidthAndHeight(32, 32));
        bitmap.Freeze();
        return bitmap;
    }

    private void AddHook(uint eventMinimum, uint eventMaximum)
    {
        var hook = NativeMethods.SetWinEventHook(
            eventMinimum,
            eventMaximum,
            IntPtr.Zero,
            _eventCallback,
            0,
            0,
            NativeMethods.WineventOutOfContext | NativeMethods.WineventSkipOwnProcess);
        if (hook != IntPtr.Zero)
        {
            _eventHooks.Add(hook);
        }
    }

    private void OnWinEvent(
        IntPtr hook,
        uint eventType,
        IntPtr windowHandle,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime)
    {
        _ = hook;
        _ = childId;
        _ = eventThread;
        _ = eventTime;
        if (_disposed || windowHandle == IntPtr.Zero)
        {
            return;
        }

        if (eventType >= NativeMethods.EventObjectCreate && objectId != NativeMethods.ObjidWindow)
        {
            return;
        }

        var handle = windowHandle.ToInt64();
        var kind = NativeWindowEventKind.Changed;
        if (eventType == NativeMethods.EventSystemForeground)
        {
            _attentionWindows.TryRemove(handle, out _);
            kind = NativeWindowEventKind.Foreground;
        }
        else if (eventType == NativeMethods.EventSystemAlert)
        {
            _attentionWindows.TryAdd(handle, 0);
            kind = NativeWindowEventKind.Attention;
        }
        else if (eventType == NativeMethods.EventObjectDestroy)
        {
            _attentionWindows.TryRemove(handle, out _);
            kind = NativeWindowEventKind.Destroyed;
        }

        WindowChanged?.Invoke(this, new NativeWindowEventArgs(handle, kind));
    }
}
