using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using XhanniHaze.Services;

namespace XhanniHaze.UI;

internal sealed class TrayIcon : IDisposable
{
    private readonly Icon _trayIcon;
    private readonly NotifyIcon _notify;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _openItem;
    private readonly ToolStripMenuItem _desktopItem;
    private readonly ToolStripMenuItem _seasonalDecorItem;
    private readonly ToolStripMenuItem _checkUpdatesItem;
    private readonly ToolStripMenuItem _settingsItem;
    private readonly ToolStripMenuItem _exitItem;

    private ThemePalette _theme = ThemeService.ReadFromSystem();
    private bool _hideOnFullscreen = true;
    private Action? _pendingClick;
    private string? _pendingReleaseUrl;

    public event Action? OpenMenu;
    public event Action? ToggleDesktop;
    public event Action? ToggleSeasonalDecor;
    public event Action? CheckUpdatesRequested;
    public event Action? OpenSettings;
    public event Action? Exit;

    internal ContextMenuStrip Menu => _menu;
    internal Icon CurrentIcon => _trayIcon;
    internal string? PendingReleaseUrl => _pendingReleaseUrl;

    public TrayIcon()
    {
        _trayIcon = AppIconLoader.LoadSmallIcon();
        _notify = new NotifyIcon { Icon = _trayIcon, Text = "Xhanni Haze", Visible = true };

        _menu = new ContextMenuStrip
        {
            AccessibleName = "Menú de bandeja de Xhanni Haze",
            ShowImageMargin = true
        };

        _openItem = CreateItem("Abrir panel", (_, _) => OpenMenu?.Invoke());
        _desktopItem = CreateItem("Ocultar iconos del escritorio", (_, _) => ToggleDesktop?.Invoke());
        _seasonalDecorItem = CreateItem("Decoración navideña", (_, _) => ToggleSeasonalDecor?.Invoke());
        _seasonalDecorItem.Checked = true;
        _checkUpdatesItem = CreateItem("Buscar actualizaciones", (_, _) => CheckUpdatesRequested?.Invoke());
        _settingsItem = CreateItem("Ajustes…", (_, _) => OpenSettings?.Invoke());
        _exitItem = CreateItem("Salir de Xhanni Haze", (_, _) => Exit?.Invoke());

        _menu.Items.Add(_openItem);
        _menu.Items.Add(_desktopItem);
        _menu.Items.Add(_seasonalDecorItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_checkUpdatesItem);
        _menu.Items.Add(_settingsItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_exitItem);

        ApplyTheme(_theme);

        _notify.ContextMenuStrip = _menu;
        _notify.DoubleClick += OnNotifyDoubleClick;
        _notify.BalloonTipClicked += OnBalloonTipClicked;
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

    public void SetSeasonalDecor(bool enabled)
        => _seasonalDecorItem.Checked = enabled;

    public void SetHideOnFullscreen(bool hide) => _hideOnFullscreen = hide;

    public void SetSuspended(bool suspended)
    {
        _notify.Text = suspended ? "Xhanni Haze (suspendido: pantalla completa)" : "Xhanni Haze";
        _notify.Visible = !suspended || !_hideOnFullscreen;
    }

    public void Balloon(string title, string text, bool silent = false, string? clickUrl = null,
        Action? onClick = null)
    {
        _pendingClick = onClick;
        if (!_notify.Visible)
        {
            _pendingReleaseUrl = null;
            _pendingClick = null;
            return;
        }

        _pendingReleaseUrl = UpdateChecker.IsSafeReleaseUrl(clickUrl) ? clickUrl!.Trim() : null;
        int timeoutMs = _pendingReleaseUrl != null || onClick != null ? 4000 : 2500;
        _notify.ShowBalloonTip(timeoutMs, title, text, ToolTipIcon.None);
        if (silent) _notify.Text = "Xhanni Haze";
    }

    internal bool OpenPendingReleaseUrl()
    {
        string? url = _pendingReleaseUrl;
        if (!UpdateChecker.IsSafeReleaseUrl(url)) return false;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url!,
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        _notify.DoubleClick -= OnNotifyDoubleClick;
        _notify.BalloonTipClicked -= OnBalloonTipClicked;
        _notify.Visible = false;
        _menu.Dispose();
        _notify.Dispose();
        _trayIcon.Dispose();
        GC.SuppressFinalize(this);
    }

    private void OnNotifyDoubleClick(object? sender, EventArgs e)
        => OpenMenu?.Invoke();

    private void OnBalloonTipClicked(object? sender, EventArgs e)
    {
        Action? click = _pendingClick;
        _pendingClick = null;
        if (click != null) click();
        else OpenPendingReleaseUrl();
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
            Color checkColor = _theme.IsHighContrast && e.Item.Selected
                ? SystemColors.HighlightText
                : _theme.Accent;
            using var pen = new Pen(checkColor, 1.8f)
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
