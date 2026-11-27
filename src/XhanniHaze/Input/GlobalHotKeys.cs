using System.Windows.Forms;
using XhanniHaze.Native;

namespace XhanniHaze.Input;

/// <summary>
/// Ventana message-only que recibe WM_HOTKEY y mensajes WM_APP enviados por los hooks.
/// Todo se procesa en el thread de UI, sin activation ni ventana visible.
/// </summary>
internal sealed class GlobalHotKeys : NativeWindow, IDisposable
{
    public event Action<int>? HotKeyPressed;
    public event Action<int>? ExternalMessage;

    private readonly Dictionary<int, uint> _registered = new();

    public GlobalHotKeys()
    {
        var cp = new CreateParams
        {
            Caption = "XhanniHazeSink",
            Parent = Win32.HWND_MESSAGE
        };
        CreateHandle(cp);
    }

    public void Post(int message)
        => Win32.PostMessage(Handle, (uint)message, IntPtr.Zero, IntPtr.Zero);

    /// <summary>Registra (o reemplaza) un hotkey global. id=1 menú, id=2 Esc dinámico.</summary>
    public bool Set(int id, uint modifiers, Keys key)
    {
        Unregister(id);
        bool ok = Win32.RegisterHotKey(Handle, id, modifiers, (uint)key);
        if (ok) _registered[id] = modifiers;
        return ok;
    }

    public void Unregister(int id)
    {
        if (!_registered.ContainsKey(id)) return;
        Win32.UnregisterHotKey(Handle, id);
        _registered.Remove(id);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Win32.WM_HOTKEY)
        {
            HotKeyPressed?.Invoke(m.WParam.ToInt32());
            return;
        }

        if (m.Msg >= (int)Win32.WM_APP && m.Msg <= (int)Win32.WM_APP + 15)
        {
            ExternalMessage?.Invoke(m.Msg);
            return;
        }

        base.WndProc(ref m);
    }

    public void Dispose()
    {
        foreach (int id in _registered.Keys.ToArray()) Unregister(id);
        DestroyHandle();
        GC.SuppressFinalize(this);
    }
}
