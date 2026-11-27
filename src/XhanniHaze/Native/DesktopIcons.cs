namespace XhanniHaze.Native;

/// <summary>
/// Alterna la visibilidad de los iconos del escritorio sin tocar el menú de Xhanni Haze.
/// El mensaje 0x7402 es un toggle: primero consultamos SysListView32 para fijar el estado deseado.
/// </summary>
internal static class DesktopIcons
{
    public static bool IsVisible(out IntPtr defView)
    {
        defView = FindDefView();
        IntPtr list = defView == IntPtr.Zero
            ? IntPtr.Zero
            : Win32.FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
        return list != IntPtr.Zero && Win32.IsWindowVisible(list);
    }

    public static void Set(bool visible)
    {
        if (IsVisible(out IntPtr defView) == visible) return;

        IntPtr progman = Win32.FindWindow("Progman", null);
        IntPtr target = defView != IntPtr.Zero ? defView : progman;
        if (target == IntPtr.Zero) return;

        Win32.SendMessageTimeout(target, Win32.WM_COMMAND, new UIntPtr(0x7402), IntPtr.Zero,
            Win32.SMTO_ABORTIFHUNG, 500, out _);
    }

    private static IntPtr FindDefView()
    {
        IntPtr found = IntPtr.Zero;
        Win32.EnumWindows((h, _) =>
        {
            IntPtr view = Win32.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (view != IntPtr.Zero)
            {
                found = view;
                return false;
            }
            return true;
        }, IntPtr.Zero);

        if (found != IntPtr.Zero) return found;

        IntPtr progman = Win32.FindWindow("Progman", null);
        return progman == IntPtr.Zero
            ? IntPtr.Zero
            : Win32.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
    }
}
