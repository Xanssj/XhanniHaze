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
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _openItem;
    private readonly ToolStripMenuItem _desktopItem;
    private readonly ToolStripMenuItem _reloadItem;
    private readonly ToolStripMenuItem _editConfigItem;
    private readonly ToolStripMenuItem _startupItem;
    private readonly ToolStripMenuItem _registryItem;
    private readonly ToolStripMenuItem _taskItem;
    private readonly ToolStripMenuItem _noneItem;
    private readonly ToolStripMenuItem _exitItem;

    private ThemePalette _theme = ThemeService.ReadFromSystem();
    private bool _hideOnFullscreen = true;

    public event Action? OpenMenu;
    public event Action? ToggleDesktop;
    public event Action? Reload;
    public event Action? EditConfig;
    public event Action? Exit;
    public event Action<StartupMode>? StartupModeChanged;

    internal ContextMenuStrip Menu => _menu;

    public TrayIcon()
    {
        _notify = new NotifyIcon { Icon = AppIcon, Text = "Xhanni Haze", Visible = true };

        _menu = new ContextMenuStrip
        {
            AccessibleName = "Menú de bandeja de Xhanni Haze",
            ShowImageMargin = true
        };

        _openItem = CreateItem("Abrir panel", (_, _) => OpenMenu?.Invoke());
        _desktopItem = CreateItem("Ocultar iconos del escritorio", (_, _) => ToggleDesktop?.Invoke());
        _reloadItem = CreateItem("Recargar configuración", (_, _) => Reload?.Invoke());
        _editConfigItem = CreateItem("Editar configuración", (_, _) => EditConfig?.Invoke());

        _startupItem = new ToolStripMenuItem("Iniciar con Windows")
        {
            AccessibleName = "Iniciar con Windows"
        };
        _registryItem = CreateItem("Al iniciar sesión",
            (_, _) => StartupModeChanged?.Invoke(StartupMode.Registry));
        _taskItem = CreateItem("Con el Programador de tareas",
            (_, _) => StartupModeChanged?.Invoke(StartupMode.Task));
        _noneItem = CreateItem("No",
            (_, _) => StartupModeChanged?.Invoke(StartupMode.None));
        _startupItem.DropDownItems.Add(_registryItem);
        _startupItem.DropDownItems.Add(_taskItem);
        _startupItem.DropDownItems.Add(_noneItem);

        _exitItem = CreateItem("Salir de Xhanni Haze", (_, _) => Exit?.Invoke());

        _menu.Items.Add(_openItem);
        _menu.Items.Add(_desktopItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_reloadItem);
        _menu.Items.Add(_editConfigItem);
        _menu.Items.Add(_startupItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_exitItem);

        ApplyTheme(_theme);

        _notify.ContextMenuStrip = _menu;
        _notify.DoubleClick += (_, _) => OpenMenu?.Invoke();
    }

    public void ApplyTheme(ThemePalette theme)
    {
        _theme = theme;
        var renderer = new ThemedTrayRenderer(theme);
        _menu.Renderer = renderer;
        _menu.BackColor = theme.TrayBackground;
        _menu.ForeColor = theme.TrayText;
        ApplyItemTheme(_menu.Items, theme);
    }

    public void SetDesktopVisible(bool visible)
    {
        string text = visible ? "Ocultar iconos del escritorio" : "Mostrar iconos del escritorio";
        _desktopItem.Text = text;
        _desktopItem.AccessibleName = text;
    }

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
        _menu.Dispose();
        _notify.Dispose();
        GC.SuppressFinalize(this);
    }

    private static ToolStripMenuItem CreateItem(string text, EventHandler onClick)
        => new(text, null, onClick) { AccessibleName = text };

    private static void ApplyItemTheme(ToolStripItemCollection items, ThemePalette theme)
    {
        foreach (ToolStripItem item in items)
        {
            item.ForeColor = theme.TrayText;
            item.BackColor = theme.TrayBackground;
            if (item is ToolStripMenuItem menuItem && menuItem.HasDropDownItems)
            {
                menuItem.DropDown.BackColor = theme.TrayBackground;
                menuItem.DropDown.ForeColor = theme.TrayText;
                ApplyItemTheme(menuItem.DropDownItems, theme);
            }
        }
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
                Color.FromArgb(41, 151, 255), Color.FromArgb(0, 113, 227), 45f);
            g.FillPath(brush, path);
            using var font = new Font("Segoe UI", 16f, FontStyle.Bold);
            using var text = new SolidBrush(Color.White);
            using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("X", font, text, new RectangleF(2, 2, 28, 28), fmt);
        }
        return bitmap;
    }

    private sealed class ThemedColorTable : ProfessionalColorTable
    {
        private readonly ThemePalette _theme;

        public ThemedColorTable(ThemePalette theme)
        {
            _theme = theme;
            UseSystemColors = theme.IsHighContrast;
        }

        public override Color ToolStripDropDownBackground => _theme.TrayBackground;
        public override Color MenuBorder => _theme.TrayBorder;
        public override Color MenuItemBorder => _theme.IsHighContrast ? _theme.Accent : _theme.TrayHover;
        public override Color MenuItemSelected => _theme.TrayHover;
        public override Color MenuItemSelectedGradientBegin => _theme.TrayHover;
        public override Color MenuItemSelectedGradientEnd => _theme.TrayHover;
        public override Color ImageMarginGradientBegin => _theme.TrayBackground;
        public override Color ImageMarginGradientMiddle => _theme.TrayBackground;
        public override Color ImageMarginGradientEnd => _theme.TrayBackground;
        public override Color SeparatorDark => _theme.TraySeparator;
        public override Color SeparatorLight => _theme.TraySeparator;
        public override Color CheckBackground => _theme.TrayCheckBack;
        public override Color CheckSelectedBackground => _theme.TrayCheckBack;
        public override Color CheckPressedBackground => _theme.TrayCheckBack;
    }

    private sealed class ThemedTrayRenderer : ToolStripProfessionalRenderer
    {
        private readonly ThemePalette _theme;

        public ThemedTrayRenderer(ThemePalette theme)
            : base(new ThemedColorTable(theme))
        {
            _theme = theme;
            RoundedEdges = !theme.IsHighContrast;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = _theme.IsHighContrast && e.Item.Selected
                ? SystemColors.HighlightText
                : _theme.TrayText;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = _theme.IsHighContrast && e.Item is { Selected: true }
                ? SystemColors.HighlightText
                : _theme.TextSecondary;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            using var pen = new Pen(_theme.Accent, 1.8f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            PointF p1 = new(r.Left + r.Width * 0.22f, r.Top + r.Height * 0.52f);
            PointF p2 = new(r.Left + r.Width * 0.43f, r.Top + r.Height * 0.72f);
            PointF p3 = new(r.Left + r.Width * 0.78f, r.Top + r.Height * 0.30f);
            e.Graphics.DrawLines(pen, new[] { p1, p2, p3 });
        }
    }
}
