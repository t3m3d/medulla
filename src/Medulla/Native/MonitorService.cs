using System.Runtime.InteropServices;
using Medulla.Models;

namespace Medulla.Native;

public sealed class MonitorService
{
    private const uint MonitorInfoPrimary = 1;
    private const int EffectiveDpi = 0;

    public IReadOnlyList<DisplayInfo> GetDisplays()
    {
        var displays = new List<DisplayInfo>();
        _ = NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (
            IntPtr monitorHandle,
            IntPtr monitorDc,
            ref NativeMethods.Rect monitorRect,
            IntPtr parameter) =>
        {
            _ = monitorDc;
            _ = monitorRect;
            _ = parameter;
            var info = new NativeMethods.MonitorInfo
            {
                Size = Marshal.SizeOf<NativeMethods.MonitorInfo>(),
                DeviceName = string.Empty
            };
            if (!NativeMethods.GetMonitorInfo(monitorHandle, ref info))
            {
                return true;
            }

            var dpiX = 96u;
            var dpiY = 96u;
            try
            {
                _ = NativeMethods.GetDpiForMonitor(monitorHandle, EffectiveDpi, out dpiX, out dpiY);
            }
            catch (DllNotFoundException)
            {
            }
            catch (EntryPointNotFoundException)
            {
            }

            displays.Add(new DisplayInfo(
                monitorHandle.ToInt64(),
                info.DeviceName,
                info.Monitor.Left,
                info.Monitor.Top,
                info.Monitor.Right,
                info.Monitor.Bottom,
                dpiX,
                dpiY,
                (info.Flags & MonitorInfoPrimary) != 0));
            return true;
        }, IntPtr.Zero);
        return displays.OrderByDescending(display => display.IsPrimary).ThenBy(display => display.Left).ToArray();
    }
}
