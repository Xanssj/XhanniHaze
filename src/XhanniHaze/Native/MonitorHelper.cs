using System.Drawing;
using System.Runtime.InteropServices;

namespace XhanniHaze.Native;

internal static class MonitorHelper
{
    public static RECT[] AllMonitors()
    {
        var monitors = new List<RECT>(2);
        Win32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
            (IntPtr hMonitor, IntPtr _, ref RECT _, IntPtr _) =>
            {
                var info = NewInfo();
                if (Win32.GetMonitorInfo(hMonitor, ref info))
                    monitors.Add(info.rcMonitor);
                return true;
            },
            IntPtr.Zero);

        if (monitors.Count == 0)
            monitors.Add(new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 });

        return monitors.ToArray();
    }

    public static RECT ForWindow(IntPtr hwnd)
    {
        var info = NewInfo();
        return Win32.GetMonitorInfo(Win32.MonitorFromWindow(hwnd, Win32.MONITOR_DEFAULTTONEAREST), ref info)
            ? info.rcMonitor
            : new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };
    }

    public static RECT ForPoint(Point point)
    {
        var info = NewInfo();
        return Win32.GetMonitorInfo(
            Win32.MonitorFromPoint(new POINT(point.X, point.Y), Win32.MONITOR_DEFAULTTONEAREST), ref info)
            ? info.rcMonitor
            : new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };
    }

    /// <summary>Frecuencia real del monitor de la ventana; 60 Hz si Windows no la reporta.</summary>
    public static int RefreshHzForWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return 60;

        var info = new MONITORINFOEX { cbSize = (uint)Marshal.SizeOf<MONITORINFOEX>() };
        IntPtr monitor = Win32.MonitorFromWindow(hwnd, Win32.MONITOR_DEFAULTTONEAREST);
        if (!Win32.GetMonitorInfo(monitor, ref info)) return 60;

        IntPtr devMode = Marshal.AllocHGlobal(Win32.DevModeByteSize);
        try
        {
            for (int i = 0; i < Win32.DevModeByteSize; i++) Marshal.WriteByte(devMode, i, 0);
            Marshal.WriteInt16(devMode, Win32.DevModeSizeOffset, (short)Win32.DevModeByteSize);

            if (!Win32.EnumDisplaySettings(info.szDevice, Win32.ENUM_CURRENT_SETTINGS, devMode))
                return 60;

            int hz = Marshal.ReadInt32(devMode, Win32.DevModeFrequencyOffset);
            return hz >= 30 && hz <= 240 ? hz : 60;
        }
        catch
        {
            return 60;
        }
        finally
        {
            Marshal.FreeHGlobal(devMode);
        }
    }

    private static MONITORINFO NewInfo()
        => new() { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
}
