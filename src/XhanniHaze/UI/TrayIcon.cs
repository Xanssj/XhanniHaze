using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using XhanniHaze.Model;

namespace XhanniHaze.UI;

internal sealed class TrayIcon : IDisposable
{
    private static readonly Bitmap IconBitmap = CreateIconBitmap();
    private static readonly Icon AppIcon = Icon.FromHandle(IconBitmap.GetHicon());

    private readonly NotifyIcon _notify;
    private readonly ToolStripMenuItem _desktopItem;
    private readonly ToolStripMenuItem _registryItem;
    private readonly ToolStripMenuItem _taskItem;
    private readonly ToolStripMenuItem _noneItem;
    private bool _hideOnFullscreen = true;

    public event Action? OpenMenu;
    public event Action? ToggleDesktop;
    public event Action? Reload;
    public event Action? EditConfig;
    public event Action? Exit;
    public event Action<StartupMode>? StartupModeChanged;

    public TrayIcon()
    {
        _notify = new NotifyIcon { Icon = AppIcon, Text = "Xhanni Haze", Visible = true };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir menú", null, (_, _) => OpenMenu?.Invoke());
        _desktopItem = new ToolStripMenuItem("Ocultar escritorio", null, (_, _) => ToggleDesktop?.Invoke());
        menu.Items.Add(_desktopItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Recargar configuración", null, (_, _) => Reload?.Invoke());
        menu.Items.Add("Editar config.json", null, (_, _) => EditConfig?.Invoke());

        var startup = new ToolStripMenuItem("Iniciar con Windows");
        _registryItem = new ToolStripMenuItem("Registro de usuario (HKCU)", null,
            (_, _) => StartupModeChanged?.Invoke(StartupMode.Registry));
        _taskItem = new ToolStripMenuItem("Programador de tareas", null,
            (_, _) => StartupModeChanged?.Invoke(StartupMode.Task));
        _noneItem = new ToolStripMenuItem("Desactivado", null,
            (_, _) => StartupModeChanged?.Invoke(StartupMode.None));
        startup.DropDownItems.Add(_registryItem);
        startup.DropDownItems.Add(_taskItem);
        startup.DropDownItems.Add(_noneItem);
        menu.Items.Add(startup);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Salir", null, (_, _) => Exit?.Invoke());
        _notify.ContextMenuStrip = menu;
        _notify.DoubleClick += (_, _) => OpenMenu?.Invoke();
    }

    public void SetDesktopVisible(bool visible)
        => _desktopItem.Text = visible ? "Ocultar escritorio" : "Mostrar escritorio";

    public void SetStartupMode(StartupMode mode)
    {
        _registryItem.Checked = mode == StartupMode.Registry;
        _taskItem.Checked = mode == StartupMode.Task;
        _noneItem.Checked = mode == StartupMode.None;
    }

    public void SetHideOnFullscreen(bool hide) => _hideOnFullscreen = hide;

    public void SetSuspended(bool suspended)
    {
        _notify.Text = suspended ? "Xhanni Haze (suspendido: pantalla completa)" : "Xhanni Haze";
        _notify.Visible = !suspended || !_hideOnFullscreen;
    }

    public void Balloon(string title, string text, bool silent = false)
    {
        if (!_notify.Visible) return;
        _notify.ShowBalloonTip(2500, title, text, ToolTipIcon.None);
        if (silent) _notify.Text = "Xhanni Haze";
    }

    public void Dispose()
    {
        _notify.Visible = false;
        _notify.ContextMenuStrip?.Dispose();
        _notify.Dispose();
        GC.SuppressFinalize(this);
    }

    private static Bitmap CreateIconBitmap()
    {
        var bitmap = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = new GraphicsPath();
            path.AddArc(2, 2, 28, 28, 180, 90);
            path.AddArc(2, 2, 28, 28, 270, 90);
            path.AddArc(2, 2, 28, 28, 0, 90);
            path.AddArc(2, 2, 28, 28, 90, 90);
            path.CloseFigure();
            using var brush = new LinearGradientBrush(new Rectangle(2, 2, 28, 28),
                Color.FromArgb(124, 92, 252), Color.FromArgb(40, 190, 200), 45f);
            g.FillPath(brush, path);
            using var font = new Font("Segoe UI", 16f, FontStyle.Bold);
            using var text = new SolidBrush(Color.White);
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("X", font, text, new RectangleF(2, 2, 28, 28), fmt);
            fmt.Dispose();
        }
        return bitmap;
    }
}
