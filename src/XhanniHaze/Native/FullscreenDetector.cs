using System.Runtime.InteropServices;
using System.Text;

namespace XhanniHaze.Native;

/// <summary>
/// Detecta ventana en primer plano que cubre el monitor activo (exclusivo / borderless / F11).
/// Solo mantiene un WinEvent OUTOFCONTEXT; nunca inyecta DLL ni hace polling del ratón.
/// </summary>
internal sealed class FullscreenDetector : IDisposable
{
    private static readonly HashSet<string> ExcludedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"
    };

    private readonly Action<int> _post;
    private WinEventProc? _proc;
    private IntPtr _hook;

    public FullscreenDetector(Action<int> post) => _post = post;

    public void Start()
    {
        if (_hook != IntPtr.Zero) return;
        _proc = OnWinEvent;
        _hook = Win32.SetWinEventHook(Win32.EVENT_SYSTEM_FOREGROUND, Win32.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero, _proc, 0, 0,
            Win32.WINEVENT_OUTOFCONTEXT | Win32.WINEVENT_SKIPOWNPROCESS);
    }

    public void Stop()
    {
        if (_hook == IntPtr.Zero) return;
        Win32.UnhookWinEvent(_hook);
        _hook = IntPtr.Zero;
        _proc = null;
    }

    private void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild,
        uint dwEventThread, uint dwmsEventTime)
    {
        if (eventType == Win32.EVENT_SYSTEM_FOREGROUND)
            _post((int)Win32.WM_APP_FOREGROUND);
    }

    public static bool IsFullscreen(IntPtr self1, IntPtr self2, int tolerance, double minCoverage)
    {
        IntPtr hwnd = Win32.GetForegroundWindow();
        if (hwnd == IntPtr.Zero || hwnd == self1 || hwnd == self2) return false;
        if (!Win32.IsWindowVisible(hwnd) || Win32.IsIconic(hwnd)) return false;

        Win32.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == (uint)Environment.ProcessId) return false;

        var className = new StringBuilder(64);
        Win32.GetClassName(hwnd, className, className.Capacity);
        if (ExcludedClasses.Contains(className.ToString())) return false;

        IntPtr monitor = Win32.MonitorFromWindow(hwnd, Win32.MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        if (!Win32.GetMonitorInfo(monitor, ref info)) return false;

        // Extended frame bounds evita falsos positivos al maximizar (bordes invisibles).
        if (Win32.DwmGetWindowAttribute(hwnd, Win32.DWMWA_EXTENDED_FRAME_BOUNDS,
                out RECT visible, Marshal.SizeOf<RECT>()) != 0)
        {
            Win32.GetWindowRect(hwnd, out visible);
        }

        RECT mon = info.rcMonitor;
        int monitorWidth = mon.Right - mon.Left;
        int monitorHeight = mon.Bottom - mon.Top;
        if (monitorWidth <= 0 || monitorHeight <= 0) return false;

        int width = Math.Max(0, Math.Min(visible.Right, mon.Right + tolerance)
                              - Math.Max(visible.Left, mon.Left - tolerance));
        int height = Math.Max(0, Math.Min(visible.Bottom, mon.Bottom + tolerance)
                               - Math.Max(visible.Top, mon.Top - tolerance));

        double coverage = (double)(width * height) / (monitorWidth * monitorHeight);
        return coverage >= minCoverage;
    }

    public void Dispose()
    {
        Stop();
        GC.SuppressFinalize(this);
    }
}
