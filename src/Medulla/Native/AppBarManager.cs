using System.Runtime.InteropServices;
using Medulla.Models;

namespace Medulla.Native;

public sealed class AppBarManager : IDisposable
{
    private readonly IntPtr _windowHandle;
    private readonly DisplayInfo _fallbackDisplay;
    private readonly Func<double> _heightProvider;
    private readonly uint _callbackMessage;
    private bool _registered;
    private bool _disposed;

    public AppBarManager(IntPtr windowHandle, DisplayInfo display, Func<double>? heightProvider = null)
    {
        if (windowHandle == IntPtr.Zero)
        {
            throw new ArgumentException("A valid window handle is required.", nameof(windowHandle));
        }

        _windowHandle = windowHandle;
        _fallbackDisplay = display ?? throw new ArgumentNullException(nameof(display));
        _heightProvider = heightProvider ?? (() => 76);
        _callbackMessage = NativeMethods.RegisterWindowMessage($"Cerebrum.Medulla.AppBar.{Environment.ProcessId}");
    }

    public int CallbackMessage => unchecked((int)_callbackMessage);

    public void Register()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_registered)
        {
            return;
        }

        var data = CreateData();
        data.CallbackMessage = _callbackMessage;
        _ = NativeMethods.SHAppBarMessage(NativeMethods.AbmNew, ref data);
        _registered = true;
        Reposition();
    }

    public void Reposition()
    {
        if (!_registered || _disposed)
        {
            return;
        }

        var geometry = GetCurrentGeometry();
        var desiredDip = Math.Clamp(_heightProvider(), 60, 96);
        var height = Math.Max(1, (int)Math.Round(desiredDip * geometry.DpiY / 96d));
        var data = CreateData();
        data.Edge = NativeMethods.AbeBottom;
        data.Rectangle = new NativeMethods.Rect
        {
            Left = geometry.Left,
            Top = geometry.Bottom - height,
            Right = geometry.Right,
            Bottom = geometry.Bottom
        };

        _ = NativeMethods.SHAppBarMessage(NativeMethods.AbmQueryPos, ref data);
        data.Rectangle.Top = data.Rectangle.Bottom - height;
        _ = NativeMethods.SHAppBarMessage(NativeMethods.AbmSetPos, ref data);
        _ = NativeMethods.SetWindowPos(
            _windowHandle,
            NativeMethods.HwndTopmost,
            data.Rectangle.Left,
            data.Rectangle.Top,
            data.Rectangle.Right - data.Rectangle.Left,
            data.Rectangle.Bottom - data.Rectangle.Top,
            NativeMethods.SwpNoActivate | NativeMethods.SwpShowWindow);
    }

    public bool HandleMessage(int message, IntPtr wParam)
    {
        if (message != CallbackMessage)
        {
            return false;
        }

        if (wParam.ToInt32() == NativeMethods.AbnPosChanged)
        {
            Reposition();
        }

        return true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_registered)
        {
            var data = CreateData();
            _ = NativeMethods.SHAppBarMessage(NativeMethods.AbmRemove, ref data);
            _registered = false;
        }

        GC.SuppressFinalize(this);
    }

    private (int Left, int Top, int Right, int Bottom, uint DpiY) GetCurrentGeometry()
    {
        var monitorHandle = NativeMethods.MonitorFromWindow(_windowHandle, NativeMethods.MonitorDefaultToNearest);
        var monitorInfo = new NativeMethods.MonitorInfo
        {
            Size = Marshal.SizeOf<NativeMethods.MonitorInfo>(),
            DeviceName = string.Empty
        };
        if (monitorHandle != IntPtr.Zero && NativeMethods.GetMonitorInfo(monitorHandle, ref monitorInfo))
        {
            var dpi = GetDpiForWindow(_windowHandle);
            return (
                monitorInfo.Monitor.Left,
                monitorInfo.Monitor.Top,
                monitorInfo.Monitor.Right,
                monitorInfo.Monitor.Bottom,
                dpi == 0 ? _fallbackDisplay.DpiY : dpi);
        }

        return (
            _fallbackDisplay.Left,
            _fallbackDisplay.Top,
            _fallbackDisplay.Right,
            _fallbackDisplay.Bottom,
            _fallbackDisplay.DpiY);
    }

    private NativeMethods.AppBarData CreateData() => new()
    {
        Size = Marshal.SizeOf<NativeMethods.AppBarData>(),
        WindowHandle = _windowHandle
    };

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr windowHandle);
}
