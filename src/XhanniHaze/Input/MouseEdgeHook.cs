using System.Drawing;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using XhanniHaze.Native;

namespace XhanniHaze.Input;

/// <summary>
/// Hook de ratón de bajo nivel. El callback solo lee el punto contra zonas y objetivos cacheados
/// y hace PostMessage: ningún trabajo de UI ni consultas Win32 de monitores/ventanas dentro del callback
/// (evita que Windows lo desinstale por timeout).
/// Además enruta hover, clics y rueda a la pestaña y al panel: las ventanas layered no
/// reciben mensajes de ratón en algunas sesiones de Windows.
/// </summary>
internal sealed class MouseEdgeHook : IDisposable
{
    public readonly record struct WindowTarget(IntPtr Handle, Rectangle Bounds, bool Menu);

    public delegate WindowTarget[] WindowTargetsProvider();

    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_MOUSEWHEEL = 0x020A;

    private readonly IntPtr _target;
    private readonly WindowTargetsProvider _targets;
    private LowLevelMouseProc? _proc;
    private IntPtr _hook;
    private bool _tabActive;
    private bool _menuHovering;
    private IntPtr _menuHoverHandle;
    private IntPtr _pressedMenuHandle;
    private int _lastX = int.MinValue;
    private bool _swallowUp;
    private bool _disposed;

    private int _edgeHeightPx = 4;
    private int _edgeZoneWidthPx = 240;

    private volatile Rectangle[] _edgeZones = Array.Empty<Rectangle>();
    private volatile WindowTarget[] _cachedTargets = Array.Empty<WindowTarget>();

    /// <summary>Alto de la franja superior sensible, en píxeles de pantalla.</summary>
    public int EdgeHeightPx
    {
        get => _edgeHeightPx;
        set
        {
            int normalized = Math.Max(1, value);
            if (_edgeHeightPx == normalized) return;
            _edgeHeightPx = normalized;
            RefreshMonitors();
        }
    }

    /// <summary>Ancho de la zona central de activación, en píxeles de pantalla.</summary>
    public int EdgeZoneWidthPx
    {
        get => _edgeZoneWidthPx;
        set
        {
            int normalized = Math.Max(40, value);
            if (_edgeZoneWidthPx == normalized) return;
            _edgeZoneWidthPx = normalized;
            RefreshMonitors();
        }
    }

    public bool Installed => _hook != IntPtr.Zero;

    public MouseEdgeHook(IntPtr target, WindowTargetsProvider targets)
    {
        _target = target;
        _targets = targets;
        RefreshMonitors();
        RefreshTargets();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    /// <summary>Actualiza las dimensiones de la franja sensible y recalcula las zonas cacheadas.</summary>
    public void Configure(int edgeHeightPx, int edgeZoneWidthPx)
    {
        _edgeHeightPx = Math.Max(1, edgeHeightPx);
        _edgeZoneWidthPx = Math.Max(40, edgeZoneWidthPx);
        RefreshMonitors();
    }

    /// <summary>Recalcula el caché de monitores y sus zonas de activación superior.</summary>
    public void RefreshMonitors()
    {
        RECT[] monitors = MonitorHelper.AllMonitors();
        _edgeZones = ComputeEdgeZones(monitors, _edgeHeightPx, _edgeZoneWidthPx);
    }

    /// <summary>Actualiza el caché de ventanas objetivo (pestaña y menú) desde el hilo de la interfaz.</summary>
    public void RefreshTargets()
    {
        if (_disposed) return;
        _cachedTargets = _targets();
    }

    internal static Rectangle[] ComputeEdgeZones(ReadOnlySpan<RECT> monitors, int edgeHeightPx, int edgeZoneWidthPx)
    {
        if (monitors.Length == 0) return Array.Empty<Rectangle>();

        int height = Math.Max(1, edgeHeightPx);
        int halfZone = Math.Max(20, edgeZoneWidthPx / 2);
        var zones = new Rectangle[monitors.Length];

        for (int i = 0; i < monitors.Length; i++)
        {
            RECT monitor = monitors[i];
            int centerX = (monitor.Left + monitor.Right) / 2;
            // +1 en ancho/alto porque Rectangle.Contains usa límite superior exclusivo.
            zones[i] = new Rectangle(
                centerX - halfZone,
                monitor.Top,
                halfZone * 2 + 1,
                height + 1);
        }

        return zones;
    }

    public void Install()
    {
        if (_disposed || _hook != IntPtr.Zero) return;
        RefreshMonitors();
        RefreshTargets();
        _proc = OnMouse;
        _hook = Win32.SetWindowsHookEx(Win32.WH_MOUSE_LL, _proc, Win32.GetModuleHandle(null), 0);
        Services.DebugLog.Write($"MouseHook.Install handle={_hook} lastError={Marshal.GetLastWin32Error()}");
    }

    public void Uninstall()
    {
        if (_hook == IntPtr.Zero) return;
        Services.DebugLog.Write("MouseHook.Uninstall");
        Win32.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        _proc = null;
        _tabActive = false;
        _menuHovering = false;
        _menuHoverHandle = IntPtr.Zero;
        _pressedMenuHandle = IntPtr.Zero;
        _lastX = int.MinValue;
        _swallowUp = false;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (_disposed) return;
        RefreshMonitors();
        RefreshTargets();
    }

    private IntPtr OnMouse(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0) return Win32.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);

        int message = wParam.ToInt32();
        MSLLHOOKSTRUCT data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
        var point = new Point(data.pt.X, data.pt.Y);
        WindowTarget[] targets = _cachedTargets;

        if (message == Win32.WM_MOUSEMOVE)
        {
            // Zona central superior de cada monitor (precalculada en caché, sin llamadas Win32).
            bool near = false;
            Rectangle[] zones = _edgeZones;
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i].Contains(point))
                {
                    near = true;
                    break;
                }
            }

            // El rectángulo real de la burbuja también cuenta: bajar de y=0 a y=8
            // sobre ella no debe interpretarse como salida.
            bool overTab = false;
            for (int i = 0; i < targets.Length; i++)
            {
                if (!targets[i].Menu && targets[i].Bounds.Contains(point))
                {
                    overTab = true;
                    break;
                }
            }

            bool active = near || overTab;
            if (active && (!_tabActive || Math.Abs(data.pt.X - _lastX) >= 6))
            {
                Win32.PostMessage(_target, Win32.WM_APP_EDGE,
                    new IntPtr(data.pt.X), new IntPtr(data.pt.Y));
                _lastX = data.pt.X;
            }
            else if (!active && _tabActive)
            {
                Win32.PostMessage(_target, Win32.WM_APP_LEAVE, IntPtr.Zero, IntPtr.Zero);
                _lastX = int.MinValue;
            }
            _tabActive = active;

            // Hover del menú (las ventanas layered pueden no recibir WM_MOUSEMOVE en algunas sesiones).
            bool overMenu = false;
            IntPtr menuHandle = IntPtr.Zero;
            if (_pressedMenuHandle != IntPtr.Zero)
            {
                overMenu = true;
                menuHandle = _pressedMenuHandle;
                Win32.PostMessage(menuHandle, Win32.WM_APP_MENU_MOVE,
                    new IntPtr(point.X), new IntPtr(point.Y));
            }
            else
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    if (targets[i].Menu && targets[i].Bounds.Contains(point))
                    {
                        overMenu = true;
                        menuHandle = targets[i].Handle;
                        Win32.PostMessage(menuHandle, Win32.WM_APP_MENU_MOVE,
                            new IntPtr(point.X), new IntPtr(point.Y));
                        break;
                    }
                }
            }
            if (!overMenu && _menuHovering && _menuHoverHandle != IntPtr.Zero)
            {
                Win32.PostMessage(_menuHoverHandle, Win32.WM_APP_MENU_LEAVE, IntPtr.Zero, IntPtr.Zero);
            }
            _menuHovering = overMenu;
            _menuHoverHandle = overMenu ? menuHandle : IntPtr.Zero;
        }
        else if (message == WM_MOUSEWHEEL)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                if (!targets[i].Menu || !targets[i].Bounds.Contains(point)) continue;

                int delta = (short)(data.mouseData >> 16);
                Win32.PostMessage(targets[i].Handle, Win32.WM_APP_MENU_SCROLL, new IntPtr(delta), IntPtr.Zero);
                return new IntPtr(1); // la rueda no afecta a la ventana de debajo
            }
        }
        else if (message == WM_LBUTTONDOWN)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                if (!targets[i].Bounds.Contains(point)) continue;

                if (targets[i].Menu)
                {
                    _pressedMenuHandle = targets[i].Handle;
                    Win32.PostMessage(targets[i].Handle, Win32.WM_APP_MENU_DOWN,
                        new IntPtr(point.X), new IntPtr(point.Y));
                }
                else
                {
                    _pressedMenuHandle = IntPtr.Zero;
                    Win32.PostMessage(targets[i].Handle, Win32.WM_APP_CLICK,
                        new IntPtr(point.X), new IntPtr(point.Y));
                }
                _swallowUp = true;
                return new IntPtr(1); // el clic no llega a la aplicación de debajo
            }

            for (int i = 0; i < targets.Length; i++)
            {
                if (!targets[i].Menu) continue;
                Win32.PostMessage(targets[i].Handle, Win32.WM_APP_DISMISS, IntPtr.Zero, IntPtr.Zero);
                Services.DebugLog.Write("Click fuera -> dismiss menu");
                break;
            }
        }
        else if (message == WM_LBUTTONUP && _swallowUp)
        {
            _swallowUp = false;
            if (_pressedMenuHandle != IntPtr.Zero)
            {
                IntPtr handle = _pressedMenuHandle;
                _pressedMenuHandle = IntPtr.Zero;
                Win32.PostMessage(handle, Win32.WM_APP_MENU_UP,
                    new IntPtr(point.X), new IntPtr(point.Y));
            }
            return new IntPtr(1);
        }

        return Win32.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    /// <summary>
    /// El borde superior solo asoma la barra sobre el escritorio (o sobre la propia app):
    /// en otras apps tapaba pestañas y barras de título. Ahí se usa el atajo.
    /// </summary>
    internal static bool ShouldReactOver(string rootClassName, bool isOwnProcess)
        => isOwnProcess
           || string.Equals(rootClassName, "Progman", StringComparison.OrdinalIgnoreCase)
           || string.Equals(rootClassName, "WorkerW", StringComparison.OrdinalIgnoreCase);

    /// <summary>Consulta la ventana raíz bajo el punto. Solo desde el hilo de UI, nunca en el callback del hook.</summary>
    internal static bool IsDesktopUnder(Point point)
    {
        IntPtr hwnd = Win32.WindowFromPoint(new POINT(point.X, point.Y));
        if (hwnd == IntPtr.Zero) return false;
        IntPtr root = Win32.GetAncestor(hwnd, Win32.GA_ROOT);
        if (root != IntPtr.Zero) hwnd = root;

        Win32.GetWindowThreadProcessId(hwnd, out uint pid);
        var className = new System.Text.StringBuilder(64);
        Win32.GetClassName(hwnd, className, className.Capacity);
        return ShouldReactOver(className.ToString(), pid == (uint)Environment.ProcessId);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        Uninstall();
        _cachedTargets = Array.Empty<WindowTarget>();
        _edgeZones = Array.Empty<Rectangle>();
        GC.SuppressFinalize(this);
    }
}
