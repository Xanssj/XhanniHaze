using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using XhanniHaze.Model;
using XhanniHaze.Native;
using XhanniHaze.Services;

namespace XhanniHaze.UI;

/// <summary>
/// Panel minimalista: una única cuadrícula de iconos del escritorio con dos acciones en la cabecera.
/// </summary>
internal sealed class MenuPanel : LayeredForm
{
    private enum RegionKind { ToggleDesktop, Exit, Item }

    private const int HoverToggle = -2;
    private const int HoverExit = -3;
    private const int HoverItemBase = 100;

    private sealed class HotRegion
    {
        public Rectangle Bounds;
        public RegionKind Kind;
        public int Index;
    }

    /// <summary>Métricas únicas para dimensionar la ventana y colocar la cuadrícula.</summary>
    private readonly struct PanelLayout
    {
        public readonly int Pad;
        public readonly int HeaderH;
        public readonly int GridTop;
        public readonly int Gap;
        public readonly int Cell;
        public readonly int Control;
        public readonly int BottomPad;
        public readonly int ScrollReserve;

        public PanelLayout(int pad, int headerH, int gridTop, int gap, int cell,
            int control, int bottomPad, int scrollReserve)
        {
            Pad = pad;
            HeaderH = headerH;
            GridTop = gridTop;
            Gap = gap;
            Cell = cell;
            Control = control;
            BottomPad = bottomPad;
            ScrollReserve = scrollReserve;
        }

        public int GridWidth(int columns)
            => columns <= 0 ? 0 : columns * Cell + (columns - 1) * Gap;

        public int GridHeight(int rows)
            => rows <= 0 ? 0 : rows * Cell + (rows - 1) * Gap;

        public int ColumnsFor(int usableWidth)
            => Math.Max(1, (Math.Max(Cell, usableWidth) + Gap) / (Cell + Gap));

        public int RowsFor(int count, int columns)
            => count <= 0 ? 0 : (int)Math.Ceiling(count / (double)Math.Max(1, columns));

        public int VisibleRowsFor(int height)
            => Math.Max(1, (Math.Max(0, height - BottomPad - GridTop) + Gap) / (Cell + Gap));
    }

    private readonly List<MenuItemModel> _items = new();
    private readonly List<HotRegion> _regions = new();
    private readonly ShellIcons _icons = new();

    private AppConfig _config = ConfigDefaults.Create();
    private float _scale = 1f;
    private float _opacity = 0.96f;
    private int _hover = -1;

    private int _scrollRows;
    private int _maxScrollRows;
    private int _columns = 1;
    private int _rows;
    private int _visibleRows = 1;
    private int _gridLeft;
    private int _gridTop;
    private int _gridWidth;
    private int _gridBottom;

    public event Action<MenuItemModel>? ItemActivated;
    public event Action<string>? CommandRequested;
    /// <summary>Clic fuera del panel: el orquestador cierra el menú y libera Esc.</summary>
    public event Action? Dismissed;

    public MenuPanel()
    {
        Width = 520;
        Height = 420;
    }

    public void Configure(AppConfig config, float scale, double opacity)
    {
        _config = config;
        _scale = Math.Clamp(scale, 0.75f, 3f);
        _opacity = (float)Math.Clamp(opacity, 0.35, 1.0);

        _icons.Clear();
        ScanItems();
        ResizeForContent();
        if (Visible) Redraw();
    }

    public void Open(Point anchor, RECT monitor, int tabHeight)
    {
        ScanItems();
        ResizeForContent();

        int x = Math.Clamp(anchor.X - Width / 3, monitor.Left + S(8),
            Math.Max(monitor.Left + S(8), monitor.Right - Width - S(8)));
        int y = anchor.Y + tabHeight + S(6);
        if (y + Height > monitor.Bottom - S(8))
            y = Math.Max(monitor.Top + S(8), monitor.Bottom - Height - S(8));

        SetBoundsNoActivate(x, y, Width, Height);
        CaptureBackdrop(Bounds);
        RenderFrame();
        ShowWithFade();
        Services.DebugLog.Write($"Menu.Open elementos={_items.Count} columnas={_columns} filas={_rows} scrollMax={_maxScrollRows}");
    }

    public void HideMenu()
    {
        _hover = -1;
        Hide();
    }

    /// <summary>Libera bitmaps e iconos mientras la app está suspendida.</summary>
    public void ReleaseResources()
    {
        _icons.Clear();
        ReleaseBuffer();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _icons.Dispose();
        base.Dispose(disposing);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == (int)Win32.WM_APP_MENU_SCROLL)
        {
            int delta = m.WParam.ToInt32();
            ScrollRows(delta > 0 ? -2 : 2);
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_MENU_MOVE)
        {
            SetHover(ClientPoint(m));
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_CLICK)
        {
            HandleClick(ClientPoint(m));
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_DISMISS)
        {
            Dismissed?.Invoke();
            return;
        }

        base.WndProc(ref m);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        SetHover(e.Location);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        ScrollRows(e.Delta > 0 ? -2 : 2);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover == -1) return;
        _hover = -1;
        Cursor = Cursors.Default;
        Redraw();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        HandleClick(e.Location);
    }

    private Point ClientPoint(Message m)
        => new(m.WParam.ToInt32() - Left, m.LParam.ToInt32() - Top);

    private void ScanItems()
    {
        _items.Clear();
        _items.AddRange(DesktopItems.Scan());
        _hover = -1;
        _scrollRows = 0;
    }

    private void SetHover(Point location)
    {
        HotRegion? hit = HitTest(location);
        int hover;
        if (hit == null) hover = -1;
        else if (hit.Kind == RegionKind.ToggleDesktop) hover = HoverToggle;
        else if (hit.Kind == RegionKind.Exit) hover = HoverExit;
        else hover = HoverItemBase + hit.Index;

        if (hover == _hover) return;

        _hover = hover;
        Cursor = hit == null ? Cursors.Default : Cursors.Hand;
        Redraw();
    }

    private void ScrollRows(int rows)
    {
        int old = _scrollRows;
        _scrollRows = Math.Clamp(_scrollRows + rows, 0, _maxScrollRows);
        if (_scrollRows == old) return;

        Redraw();
        Services.DebugLog.Write($"Scroll={_scrollRows}/{_maxScrollRows}");
    }

    private void HandleClick(Point location)
    {
        HotRegion? region = HitTest(location);
        if (region == null) return;

        switch (region.Kind)
        {
            case RegionKind.ToggleDesktop:
                CommandRequested?.Invoke("desktop");
                break;
            case RegionKind.Exit:
                CommandRequested?.Invoke("exit");
                break;
            case RegionKind.Item:
                if (region.Index >= 0 && region.Index < _items.Count)
                    ItemActivated?.Invoke(_items[region.Index]);
                break;
        }
    }

    private PanelLayout Metrics()
        => new(S(10), S(34), S(34) + S(6), S(4), S(56), S(28), S(10), S(4) + S(6));

    private void ResizeForContent()
    {
        PanelLayout m = Metrics();
        int minWidth = m.Pad * 2 + Math.Max(m.Cell, m.Control * 2 + m.Gap * 2);
        int minHeight = m.GridTop + m.Cell + m.BottomPad;

        int maxWidth = Math.Max(minWidth, S(_config.Settings.MenuWidthPx));
        int maxHeight = Math.Max(minHeight, S(_config.Settings.MenuMaxHeightPx));
        int usable = Math.Max(m.Cell, maxWidth - m.Pad * 2);

        _columns = m.ColumnsFor(usable);
        _rows = m.RowsFor(_items.Count, _columns);
        int height = FitHeight(m, _rows, minHeight, maxHeight);
        bool scroll = _rows > m.VisibleRowsFor(height);

        if (scroll)
        {
            // Con scrollbar se reserva su hueco antes de contar columnas para no salirse del ancho.
            _columns = m.ColumnsFor(usable - m.ScrollReserve);
            _rows = m.RowsFor(_items.Count, _columns);
            height = FitHeight(m, _rows, minHeight, maxHeight);
            scroll = _rows > m.VisibleRowsFor(height);
        }

        int width = Math.Max(minWidth, m.Pad * 2 + m.GridWidth(_columns) + (scroll ? m.ScrollReserve : 0));
        _visibleRows = m.VisibleRowsFor(height);
        _maxScrollRows = Math.Max(0, _rows - _visibleRows);
        _scrollRows = Math.Clamp(_scrollRows, 0, _maxScrollRows);

        if (Size != new Size(width, height))
        {
            Size = new Size(width, height);
            ReleaseBuffer();
        }
    }

    private static int FitHeight(PanelLayout m, int rows, int minHeight, int maxHeight)
    {
        int natural = m.GridTop + m.GridHeight(rows) + m.BottomPad;
        if (natural > maxHeight)
            natural = m.GridTop + m.GridHeight(m.VisibleRowsFor(maxHeight)) + m.BottomPad;
        return Math.Clamp(natural, minHeight, maxHeight);
    }

    private HotRegion? HitTest(Point point)
    {
        for (int i = _regions.Count - 1; i >= 0; i--)
            if (_regions[i].Bounds.Contains(point)) return _regions[i];
        return null;
    }

    protected override void Draw(Graphics g, Size size)
    {
        RecomputeLayout(size);

        int backgroundAlpha = (int)(_opacity * 255 * 0.90f);
        float radius = S(12);
        using GraphicsPath path = RoundedRectangle(
            new RectangleF(0.5f, 0.5f, size.Width - 1f, size.Height - 1f), radius);

        DrawGlass(g, size, radius, Color.FromArgb(110, 155, 205), 96, 20);

        using LinearGradientBrush background = new(
            new RectangleF(0, 0, size.Width, size.Height),
            Color.FromArgb(backgroundAlpha, 24, 29, 38),
            Color.FromArgb(backgroundAlpha, 13, 16, 22),
            90f);
        using Pen border = RoundedBorderPen(Color.FromArgb(125, 74, 96, 124));

        g.FillPath(background, path);
        g.DrawPath(border, path);

        using var secondary = new SolidBrush(Color.FromArgb(138, 147, 163));
        using var dim = new SolidBrush(Color.FromArgb(105, 113, 126));

        Rectangle toggleRect = RegionOf(RegionKind.ToggleDesktop, 0);
        Rectangle exitRect = RegionOf(RegionKind.Exit, 0);
        using var iconPen = new Pen(_hover == HoverToggle || _hover == HoverExit
            ? Color.FromArgb(230, 233, 239)
            : Color.FromArgb(138, 147, 163), Math.Max(1f, 1.3f * _scale))
        {
            LineJoin = LineJoin.Round
        };

        DrawEye(g, toggleRect, _config.Settings.DesktopIconsVisible, iconPen, secondary);
        DrawCross(g, exitRect, iconPen);

        int iconSize = S(32);
        foreach (HotRegion region in _regions)
        {
            if (region.Kind != RegionKind.Item) continue;
            Rectangle cell = region.Bounds;

            if (_hover == HoverItemBase + region.Index)
            {
                using var hoverFill = new SolidBrush(Color.FromArgb(30, 38, 48));
                using var hoverPath = RoundedRectangle(cell, S(6));
                g.FillPath(hoverFill, hoverPath);
            }

            MenuItemModel item = _items[region.Index];
            Bitmap? icon = _icons.Get(item.Path, iconSize);
            if (icon != null)
            {
                var target = new RectangleF(
                    cell.X + (cell.Width - iconSize) / 2f,
                    cell.Y + (cell.Height - iconSize) / 2f,
                    iconSize,
                    iconSize);
                g.DrawImage(icon, target);
            }
            else
            {
                DrawFallback(g, cell, dim);
            }
        }

        if (_maxScrollRows > 0) DrawScrollbar(g, size);
    }

    private void RecomputeLayout(Size size)
    {
        _regions.Clear();

        PanelLayout m = Metrics();
        int controlY = (m.HeaderH - m.Control) / 2;
        int exitX = size.Width - m.Pad - m.Control;
        int toggleX = exitX - m.Gap * 2 - m.Control;

        _regions.Add(new HotRegion
        {
            Bounds = new Rectangle(toggleX, controlY, m.Control, m.Control),
            Kind = RegionKind.ToggleDesktop
        });
        _regions.Add(new HotRegion
        {
            Bounds = new Rectangle(exitX, controlY, m.Control, m.Control),
            Kind = RegionKind.Exit
        });

        _columns = Math.Max(1, _columns);
        _rows = m.RowsFor(_items.Count, _columns);
        _visibleRows = m.VisibleRowsFor(size.Height);
        _maxScrollRows = Math.Max(0, _rows - _visibleRows);
        _scrollRows = Math.Clamp(_scrollRows, 0, _maxScrollRows);

        _gridWidth = m.GridWidth(_columns);
        _gridTop = m.GridTop;
        _gridBottom = m.GridTop + m.GridHeight(_visibleRows);

        int contentWidth = Math.Max(0, size.Width - m.Pad * 2);
        int occupied = _gridWidth + (_maxScrollRows > 0 ? m.ScrollReserve : 0);
        _gridLeft = m.Pad + Math.Max(0, (contentWidth - occupied) / 2);

        for (int row = _scrollRows; row < Math.Min(_rows, _scrollRows + _visibleRows); row++)
        {
            int y = _gridTop + (row - _scrollRows) * (m.Cell + m.Gap);
            for (int column = 0; column < _columns; column++)
            {
                int index = row * _columns + column;
                if (index >= _items.Count) break;

                int x = _gridLeft + column * (m.Cell + m.Gap);
                _regions.Add(new HotRegion
                {
                    Bounds = new Rectangle(x, y, m.Cell, m.Cell),
                    Kind = RegionKind.Item,
                    Index = index
                });
            }
        }
    }

    private void DrawEye(Graphics g, Rectangle bounds, bool visible, Pen pen, Brush pupil)
    {
        float w = S(18);
        float h = S(12);
        float x = bounds.X + (bounds.Width - w) / 2f;
        float y = bounds.Y + (bounds.Height - h) / 2f;

        g.DrawEllipse(pen, x, y, w, h);
        float d = S(4);
        g.FillEllipse(pupil, x + (w - d) / 2f, y + (h - d) / 2f, d, d);

        if (!visible)
            g.DrawLine(pen, x - S(2), y + h + S(2), x + w + S(2), y - S(2));
    }

    private void DrawCross(Graphics g, Rectangle bounds, Pen pen)
    {
        float cx = bounds.X + bounds.Width / 2f;
        float cy = bounds.Y + bounds.Height / 2f;
        float d = S(5);
        g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d);
        g.DrawLine(pen, cx + d, cy - d, cx - d, cy + d);
    }

    private void DrawFallback(Graphics g, Rectangle cell, Brush brush)
    {
        float d = S(16);
        using var shape = RoundedRectangle(
            new RectangleF(cell.X + (cell.Width - d) / 2f, cell.Y + (cell.Height - d) / 2f, d, d), S(4));
        g.FillPath(brush, shape);
    }

    private void DrawScrollbar(Graphics g, Size size)
    {
        int trackHeight = Math.Max(0, _gridBottom - _gridTop);
        int thumbHeight = Math.Clamp(trackHeight * _visibleRows / Math.Max(1, _rows), S(16), trackHeight);
        int thumbY = _gridTop + (trackHeight - thumbHeight) * _scrollRows / _maxScrollRows;
        int x = _gridLeft + _gridWidth + S(4);

        using var track = new SolidBrush(Color.FromArgb(32, 38, 46));
        using var thumb = new SolidBrush(Color.FromArgb(120, 138, 147, 163));
        using GraphicsPath trackPath = RoundedRectangle(
            new RectangleF(x, _gridTop, S(2), trackHeight), S(1));
        using GraphicsPath thumbPath = RoundedRectangle(
            new RectangleF(x, thumbY, S(2), thumbHeight), S(1));
        g.FillPath(track, trackPath);
        g.FillPath(thumb, thumbPath);
    }

    private Rectangle RegionOf(RegionKind kind, int index)
    {
        foreach (HotRegion region in _regions)
            if (region.Kind == kind && region.Index == index) return region.Bounds;
        return Rectangle.Empty;
    }

    private int S(int dip) => (int)Math.Round(dip * _scale);
}
