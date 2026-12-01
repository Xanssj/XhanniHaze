using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;
using XhanniHaze.Model;
using XhanniHaze.Native;
using XhanniHaze.Services;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze.UI;

internal readonly record struct AccessibleElement(string Name, string Role, Rectangle Bounds);

/// <summary>
/// Panel principal de Xhanni Haze: cabecera de 44 px con logo/búsqueda y acciones rápidas,
/// y cuadrícula de iconos del escritorio con navegación por teclado y animaciones fluidas.
/// </summary>
internal sealed class MenuPanel : LayeredForm
{
    private enum RegionKind { LogoSearch, SearchField, ToggleDesktop, Close, Item }
    private enum PanelTransition { None, Opening, Closing }

    private const int HoverLogo = -2;
    private const int HoverToggle = -3;
    private const int HoverClose = -4;
    private const int HoverSearch = -5;
    private const int HoverItemBase = 100;

    private const int ShadowPadX = 16;
    private const int ShadowPadTop = 12;
    private const int ShadowPadBottom = 24;

    internal const int MaxSnowflakes = 20;
    internal const int MaxSnowAlpha = 89; // <= 35 % de 255
    private const int SnowIdleIntervalMs = 33; // ~30 fps máximo cuando el panel está quieto

    private struct Snowflake
    {
        public float NormalizedX;
        public float NormalizedY;
        public float SizeDip;
        public float FallSpeedPerSec;
        public float DriftAmpDip;
        public float DriftFreqRad;
        public float DriftPhase;
        public byte Alpha;
    }

    private sealed class HotRegion
    {
        public Rectangle Bounds;
        public RegionKind Kind;
        public int Index;
    }

    private readonly struct PanelLayout
    {
        public readonly int Pad;
        public readonly int HeaderH;
        public readonly int GridTop;
        public readonly int Gap;
        public readonly int CellW;
        public readonly int CellH;
        public readonly int IconSize;
        public readonly int Control;
        public readonly int BottomPad;
        public readonly int ScrollReserve;

        public PanelLayout(int pad, int headerH, int gridTop, int gap, int cellW, int cellH,
            int iconSize, int control, int bottomPad, int scrollReserve)
        {
            Pad = pad;
            HeaderH = headerH;
            GridTop = gridTop;
            Gap = gap;
            CellW = cellW;
            CellH = cellH;
            IconSize = iconSize;
            Control = control;
            BottomPad = bottomPad;
            ScrollReserve = scrollReserve;
        }

        public int GridWidth(int columns)
            => columns <= 0 ? 0 : columns * CellW + (columns - 1) * Gap;

        public int GridHeight(int rows)
            => rows <= 0 ? 0 : rows * CellH + (rows - 1) * Gap;

        public int ColumnsFor(int usableWidth)
            => Math.Max(1, (Math.Max(CellW, usableWidth) + Gap) / (CellW + Gap));

        public int RowsFor(int count, int columns)
            => count <= 0 ? 0 : (int)Math.Ceiling(count / (double)Math.Max(1, columns));

        public int VisibleRowsFor(int panelHeight)
            => Math.Max(1, (Math.Max(0, panelHeight - BottomPad - GridTop) + Gap) / (CellH + Gap));
    }

    private readonly List<MenuItemModel> _allItems = new();
    private readonly List<MenuItemModel> _items = new();
    private readonly List<HotRegion> _regions = new();
    private readonly ShellIcons _icons = new();
    private readonly ToolTip _toolTip = new() { InitialDelay = 350, ReshowDelay = 120, ShowAlways = true };
    private readonly Timer _caretTimer = new() { Interval = 530 };
    private readonly Dictionary<int, double> _itemHoverProgress = new();
    private readonly List<int> _hoverKeysScratch = new(8);
    private readonly List<int> _hoverRemoveScratch = new(8);
    private readonly Snowflake[] _snowflakes = new Snowflake[MaxSnowflakes];

    private bool _snowInitialized;
    private double _snowElapsedSec;
    private long _lastSnowStepMs;
    private long _lastSnowRenderMs;
    private bool _seasonalDecorEnabled = true;
    private SeasonalMode? _previewSeasonalMode;


    private AppConfig _config = ConfigDefaults.Create();
    private ThemePalette _theme = ThemeService.ReadFromSystem();
    private float _scale = 1f;
    private int _hover = -1;
    private int _pressed = -1;
    private int _focusedIndex = -1;
    private string _activeTooltip = string.Empty;

    private bool _searchOpen;
    private string _searchQuery = string.Empty;
    private bool _caretVisible = true;

    // Animaciones (todas usan Motion.EaseStandard)
    private PanelTransition _transition = PanelTransition.None;
    private long _transitionStartMs;
    private double _panelProgress = 1.0;

    private double _logoHoverProgress;
    private double _logoHoverFrom;
    private double _logoHoverTarget;
    private long _logoHoverStartMs;
    private bool _logoHoverAnimating;

    private double _searchExpandProgress;
    private double _searchExpandFrom;
    private double _searchExpandTarget;
    private long _searchExpandStartMs;
    private bool _searchExpandAnimating;

    private int _scrollRows;
    private int _maxScrollRows;
    private int _columns = 1;
    private int _rows;
    private int _visibleRows = 1;
    private int _panelWidth = 520;
    private int _panelHeight = 420;
    private int _gridLeft;
    private int _gridTop;
    private int _gridWidth;
    private int _gridBottom;

    public event Action<MenuItemModel>? ItemActivated;
    public event Action<string>? CommandRequested;
    /// <summary>Cierre del panel (clic fuera, Esc o botón Cerrar).</summary>
    public event Action? Dismissed;
    /// <summary>Se dispara al iniciar el arrastre del panel desde una zona vacía.</summary>
    public event Action<Point>? DragStarted;
    /// <summary>Se dispara en cada movimiento mientras se arrastra el panel.</summary>
    public event Action<Point>? DragMoved;
    /// <summary>Se dispara al soltar el panel tras arrastrarlo.</summary>
    public event Action<Point>? DragEnded;

    protected override bool ActivateOnShow => true;

    public MenuPanel()
    {
        AccessibleName = "Panel de Xhanni Haze";
        AccessibleRole = AccessibleRole.Dialog;
        KeyPreview = true;
        Width = 560;
        Height = 460;
        AnimationsEnabled = _theme.AnimationsEnabled;


        _caretTimer.Tick += OnCaretTick;
    }

    private SeasonalMode EffectiveSeasonalMode
        => _theme.IsHighContrast
            ? SeasonalMode.None
            : (_previewSeasonalMode ?? SeasonalTheme.ResolveCurrent(_seasonalDecorEnabled, _theme.IsHighContrast));

    private bool ShouldShowSnow
        => SeasonalTheme.ShouldRenderSnow(EffectiveSeasonalMode, AnimationsEnabled, _theme.IsHighContrast);

    public void ApplyTheme(ThemePalette theme)
    {
        _theme = theme;
        AnimationsEnabled = theme.AnimationsEnabled;
        if (!Visible) return;

        if (ShouldShowSnow)
        {
            EnsureSnowInitialized();
            long now = Environment.TickCount64;
            _lastSnowStepMs = now;
            _lastSnowRenderMs = now;
            RequestAnimation();
        }
        Redraw();
    }

    public void SetSeasonalDecor(bool enabled)
    {
        if (_seasonalDecorEnabled == enabled) return;
        _seasonalDecorEnabled = enabled;
        if (!Visible) return;

        if (ShouldShowSnow)
        {
            EnsureSnowInitialized();
            long now = Environment.TickCount64;
            _lastSnowStepMs = now;
            _lastSnowRenderMs = now;
            RequestAnimation();
        }
        Redraw();
    }

    public void Configure(AppConfig config, float scale, double opacity)
    {
        _config = config;
        _seasonalDecorEnabled = config.Settings.SeasonalDecor;
        _scale = Math.Clamp(scale, 0.75f, 3f);
        _ = opacity; // La opacidad del material sigue el estándar 72 % de ThemeTokens.

        _icons.Clear();
        ScanItems();
        ResizeForContent();
        if (!Visible) return;

        if (ShouldShowSnow)
        {
            EnsureSnowInitialized();
            long now = Environment.TickCount64;
            _lastSnowStepMs = now;
            _lastSnowRenderMs = now;
            RequestAnimation();
        }
        Redraw();
    }

    public void Open(Point anchor, RECT monitor, int tabHeight)
    {
        ResetInteractiveState();
        ScanItems();
        ResizeForContent();

        int padX = S(ShadowPadX);
        int padTop = S(ShadowPadTop);
        int x = Math.Clamp(anchor.X - _panelWidth / 3, monitor.Left + S(8),
            Math.Max(monitor.Left + S(8), monitor.Right - _panelWidth - S(8)));
        int y = anchor.Y + tabHeight + S(6);
        if (y + _panelHeight > monitor.Bottom - S(8))
            y = Math.Max(monitor.Top + S(8), monitor.Bottom - _panelHeight - S(8));

        int winX = x - padX;
        int winY = y - padTop;
        SetBounds(winX, winY, Width, Height);
        Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0,
            Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);

        if (_theme.UseBlur) CaptureBackdrop(Bounds);

        if (ShouldShowSnow)
        {
            EnsureSnowInitialized();
            long now = Environment.TickCount64;
            _lastSnowStepMs = now;
            _lastSnowRenderMs = now;
        }

        if (AnimationsEnabled)
        {
            _transition = PanelTransition.Opening;
            _transitionStartMs = Environment.TickCount64;
            _panelProgress = 0.0;
            SetFrameAlpha(1.0);
            RenderFrame();
            Show();
            Activate();
            Present();
            RequestAnimation();
        }
        else
        {
            _transition = PanelTransition.None;
            _panelProgress = 1.0;
            SetFrameAlpha(1.0);
            RenderFrame();
            Show();
            Activate();
            Present();
        }

        Services.DebugLog.Write($"Menu.Open elementos={_items.Count} columnas={_columns} filas={_rows} scrollMax={_maxScrollRows}");
    }

    public void HideMenu(bool immediate = false)
    {
        _caretTimer.Stop();
        HideTooltip();
        _dragging = false;
        _dragScale = 1.0;
        _dragOpacity = 1.0;
        SetFrameAlpha(1.0);
        _hover = -1;
        _pressed = -1;
        _focusedIndex = -1;

        if (!Visible)
        {
            _transition = PanelTransition.None;
            return;
        }

        if (immediate || !AnimationsEnabled)
        {
            _transition = PanelTransition.None;
            _panelProgress = 0.0;
            HideNow();
            return;
        }

        if (_transition == PanelTransition.Closing) return;

        _transition = PanelTransition.Closing;
        _transitionStartMs = Environment.TickCount64;
        RequestAnimation();
    }

    /// <summary>
    /// Aplica escala y factor de opacidad durante el arrastre hacia la barra superior,
    /// sin invalidar el caché del cromo ni asignar bitmaps extra por frame.
    /// </summary>
    public void SetDragAbsorption(double scale, double opacityFactor)
    {
        double nextScale = double.IsFinite(scale)
            ? Math.Clamp(scale, DragAbsorption.MinPanelScale, 1.0)
            : 1.0;
        double nextOpacity = double.IsFinite(opacityFactor)
            ? Math.Clamp(opacityFactor, 0.0, 1.0)
            : 1.0;

        bool scaleChanged = Math.Abs(nextScale - _dragScale) >= 0.0005;
        bool opacityChanged = Math.Abs(nextOpacity - _dragOpacity) >= 0.0005;
        if (!scaleChanged && !opacityChanged) return;

        _dragScale = nextScale;
        _dragOpacity = nextOpacity;
        SetFrameAlpha(_dragOpacity);

        if (!Visible) return;
        if (scaleChanged) RenderFrame();
        Present();
    }

    /// <summary>Libera bitmaps e iconos mientras la app está suspendida.</summary>
    public void ReleaseResources()
    {
        _caretTimer.Stop();
        _dragging = false;
        _dragScale = 1.0;
        _dragOpacity = 1.0;
        _icons.Clear();
        ReleaseBuffer();
    }

    /// <summary>Devuelve los elementos interactivos accesibles actuales del panel.</summary>
    internal IReadOnlyList<AccessibleElement> GetAccessibleElements()
    {
        RecomputeLayout(new Size(Width, Height), PanelRect(new Size(Width, Height)));
        var list = new List<AccessibleElement>(_regions.Count);
        foreach (HotRegion region in _regions)
        {
            switch (region.Kind)
            {
                case RegionKind.LogoSearch:
                    list.Add(new AccessibleElement("Buscar (Ctrl+F)", "button", region.Bounds));
                    break;
                case RegionKind.SearchField:
                    list.Add(new AccessibleElement("Buscar en el escritorio", "textbox", region.Bounds));
                    break;
                case RegionKind.ToggleDesktop:
                    list.Add(new AccessibleElement(DesktopToggleTooltip(), "button", region.Bounds));
                    break;
                case RegionKind.Close:
                    list.Add(new AccessibleElement("Cerrar", "button", region.Bounds));
                    break;
                case RegionKind.Item:
                    if (region.Index >= 0 && region.Index < _items.Count)
                        list.Add(new AccessibleElement(_items[region.Index].Name, "listitem", region.Bounds));
                    break;
            }
        }
        return list;
    }

    /// <summary>
    /// Renderiza de forma determinista el panel en un Bitmap (sin premultiplicar)
    /// para pruebas visuales e informes de calidad.
    /// </summary>
    internal Bitmap RenderPreview(
        ThemePalette theme,
        IReadOnlyList<MenuItemModel> items,
        bool hoverLogo = false,
        bool searchOpen = false,
        string searchQuery = "",
        int focusedIndex = -1,
        int hoverIndex = -1,
        SeasonalMode seasonalMode = SeasonalMode.None)
    {
        ThemePalette prevTheme = _theme;
        bool prevAnimEnabled = AnimationsEnabled;
        SeasonalMode? prevPreviewSeasonal = _previewSeasonalMode;
        var prevSnow = (Snowflake[])_snowflakes.Clone();
        bool prevSnowInit = _snowInitialized;
        double prevSnowElapsed = _snowElapsedSec;
        var prevAll = new List<MenuItemModel>(_allItems);
        var prevItems = new List<MenuItemModel>(_items);
        bool prevSearchOpen = _searchOpen;
        string prevQuery = _searchQuery;
        int prevHover = _hover;
        int prevFocused = _focusedIndex;
        int prevPressed = _pressed;
        double prevPanelProgress = _panelProgress;
        double prevLogoHover = _logoHoverProgress;
        double prevSearchExpand = _searchExpandProgress;
        PanelTransition prevTransition = _transition;
        int prevScroll = _scrollRows;
        double prevDragScale = _dragScale;
        var prevHoverMap = new Dictionary<int, double>(_itemHoverProgress);

        try
        {
            _theme = theme;
            AnimationsEnabled = theme.AnimationsEnabled;
            _previewSeasonalMode = seasonalMode;
            InitializeSnowflakes();
            _allItems.Clear();
            _allItems.AddRange(items);
            _searchOpen = searchOpen;
            _searchQuery = searchQuery ?? string.Empty;
            ApplyFilter();

            _transition = PanelTransition.None;
            _panelProgress = 1.0;
            _dragScale = 1.0;
            _logoHoverProgress = hoverLogo ? 1.0 : 0.0;
            _searchExpandProgress = searchOpen ? 1.0 : 0.0;
            _pressed = -1;
            _focusedIndex = focusedIndex;
            _scrollRows = 0;
            _itemHoverProgress.Clear();
            if (hoverLogo)
            {
                _hover = HoverLogo;
            }
            else if (hoverIndex >= 0 && hoverIndex < _items.Count)
            {
                _hover = HoverItemBase + hoverIndex;
                _itemHoverProgress[hoverIndex] = 1.0;
            }
            else
            {
                _hover = -1;
            }

            ResizeForContent();
            var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                ConfigureGraphics(g);
                g.Clear(Color.Transparent);
                DrawCore(g, new Size(Width, Height), allowBackdrop: false, previewMode: true);
            }
            return bmp;
        }
        finally
        {
            _theme = prevTheme;
            AnimationsEnabled = prevAnimEnabled;
            _previewSeasonalMode = prevPreviewSeasonal;
            Array.Copy(prevSnow, _snowflakes, MaxSnowflakes);
            _snowInitialized = prevSnowInit;
            _snowElapsedSec = prevSnowElapsed;
            _allItems.Clear();
            _allItems.AddRange(prevAll);
            _items.Clear();
            _items.AddRange(prevItems);
            _searchOpen = prevSearchOpen;
            _searchQuery = prevQuery;
            _hover = prevHover;
            _focusedIndex = prevFocused;
            _pressed = prevPressed;
            _panelProgress = prevPanelProgress;
            _logoHoverProgress = prevLogoHover;
            _searchExpandProgress = prevSearchExpand;
            _transition = prevTransition;
            _scrollRows = prevScroll;
            _dragScale = prevDragScale;
            _itemHoverProgress.Clear();
            foreach (var kv in prevHoverMap) _itemHoverProgress[kv.Key] = kv.Value;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _caretTimer.Dispose();
            _toolTip.Dispose();
            _icons.Dispose();
            _chromeCache?.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible)
        {
            _dragging = false;
            _dragScale = 1.0;
            _dragOpacity = 1.0;
        }
        base.OnVisibleChanged(e);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (Visible && _transition != PanelTransition.Closing)
            Dismissed?.Invoke();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F))
        {
            OpenSearch();
            return true;
        }

        if (keyData == Keys.Escape)
        {
            HandleEscape();
            return true;
        }

        if (keyData == Keys.Enter)
        {
            ActivateFocusedOrFirst();
            return true;
        }

        if (keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down)
        {
            MoveFocus(keyData);
            return true;
        }

        if (keyData == Keys.Back && _searchOpen)
        {
            if (_searchQuery.Length > 0)
            {
                _searchQuery = _searchQuery[..^1];
                OnSearchQueryChanged();
            }
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (char.IsControl(e.KeyChar)) return;

        if (!_searchOpen) OpenSearch();
        _searchQuery += e.KeyChar;
        OnSearchQueryChanged();
        e.Handled = true;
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
            if (_dragging)
            {
                Point c = Cursor.Position;
                Location = new Point(_dragStartLocation.X + c.X - _dragStartCursor.X,
                                     _dragStartLocation.Y + c.Y - _dragStartCursor.Y);
                DragMoved?.Invoke(c);
                Present();
                return;
            }
            SetHover(ClientPoint(m));
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_MENU_LEAVE)
        {
            if (_dragging) return;
            ClearHover();
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_MENU_DOWN)
        {
            HandlePointerDown(ClientPoint(m));
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_MENU_UP)
        {
            HandlePointerUp(ClientPoint(m));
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
        if (_dragging)
        {
            Point c = Cursor.Position;
            Location = new Point(_dragStartLocation.X + c.X - _dragStartCursor.X,
                                 _dragStartLocation.Y + c.Y - _dragStartCursor.Y);
            DragMoved?.Invoke(c);
            Present();
            return;
        }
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
        ClearHover();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) HandlePointerDown(e.Location);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left) HandlePointerUp(e.Location);
    }

    protected override bool OnAnimationFrame(double deltaMs)
    {
        long now = Environment.TickCount64;
        bool interactiveAnimating = false;
        bool interactiveDirty = false;

        if (_transition == PanelTransition.Opening)
        {
            double t = Math.Clamp((now - _transitionStartMs) / (double)Motion.PanelOpenMs, 0.0, 1.0);
            _panelProgress = Motion.EaseStandard(t);
            interactiveDirty = true;

            int maxStaggerWindow = _items.Count > 1
                ? (int)Motion.StaggerDelayMs(_items.Count - 1) + 120
                : 0;
            int totalOpenMs = Math.Max(Motion.PanelOpenMs, maxStaggerWindow);
            if (now - _transitionStartMs < totalOpenMs)
            {
                interactiveAnimating = true;
            }
            else
            {
                _panelProgress = 1.0;
                _transition = PanelTransition.None;
            }
        }
        else if (_transition == PanelTransition.Closing)
        {
            double t = Math.Clamp((now - _transitionStartMs) / (double)Motion.PanelCloseMs, 0.0, 1.0);
            _panelProgress = 1.0 - Motion.EaseStandard(t);
            interactiveDirty = true;
            if (t < 1.0)
            {
                interactiveAnimating = true;
            }
            else
            {
                _panelProgress = 0.0;
                _transition = PanelTransition.None;
                HideNow();
                return false;
            }
        }

        if (_logoHoverAnimating)
        {
            double t = Math.Clamp((now - _logoHoverStartMs) / (double)Motion.LogoHoverMs, 0.0, 1.0);
            _logoHoverProgress = _logoHoverFrom + (_logoHoverTarget - _logoHoverFrom) * Motion.EaseStandard(t);
            interactiveDirty = true;
            if (t < 1.0) interactiveAnimating = true;
            else
            {
                _logoHoverProgress = _logoHoverTarget;
                _logoHoverAnimating = false;
            }
        }

        if (_searchExpandAnimating)
        {
            double t = Math.Clamp((now - _searchExpandStartMs) / (double)Motion.SearchExpandMs, 0.0, 1.0);
            _searchExpandProgress = _searchExpandFrom + (_searchExpandTarget - _searchExpandFrom) * Motion.EaseStandard(t);
            interactiveDirty = true;
            if (t < 1.0) interactiveAnimating = true;
            else
            {
                _searchExpandProgress = _searchExpandTarget;
                _searchExpandAnimating = false;
            }
        }

        // Animación suave de escala de iconos en hover (120 ms), reutilizando listas scratch
        if (_itemHoverProgress.Count > 0)
        {
            double step = Math.Min(deltaMs, 100.0) / Motion.IconHoverMs;
            int hoveredItem = _hover >= HoverItemBase ? _hover - HoverItemBase : -1;
            _hoverRemoveScratch.Clear();
            _hoverKeysScratch.Clear();
            foreach (int idx in _itemHoverProgress.Keys)
                _hoverKeysScratch.Add(idx);

            for (int i = 0; i < _hoverKeysScratch.Count; i++)
            {
                int idx = _hoverKeysScratch[i];
                double current = _itemHoverProgress[idx];
                double target = idx == hoveredItem ? 1.0 : 0.0;
                if (Math.Abs(current - target) < 0.005)
                {
                    if (target == 0.0) _hoverRemoveScratch.Add(idx);
                    else _itemHoverProgress[idx] = 1.0;
                    interactiveDirty = true;
                }
                else
                {
                    double next = current < target
                        ? Math.Min(target, current + step)
                        : Math.Max(target, current - step);
                    _itemHoverProgress[idx] = next;
                    interactiveAnimating = true;
                    interactiveDirty = true;
                }
            }

            for (int i = 0; i < _hoverRemoveScratch.Count; i++)
                _itemHoverProgress.Remove(_hoverRemoveScratch[i]);
        }

        bool snowActive = Visible && ShouldShowSnow;
        if (snowActive)
        {
            if (interactiveAnimating || interactiveDirty)
            {
                double dt = _lastSnowStepMs > 0
                    ? Math.Clamp((now - _lastSnowStepMs) / 1000.0, 0.0, 0.1)
                    : 0.0;
                _lastSnowStepMs = now;
                _lastSnowRenderMs = now;
                if (dt > 0.0) StepSnowflakes(dt);
                if (Visible) RenderFrame();
                return true;
            }

            if (now - _lastSnowRenderMs >= SnowIdleIntervalMs)
            {
                double dt = _lastSnowStepMs > 0
                    ? Math.Clamp((now - _lastSnowStepMs) / 1000.0, 0.0, 0.1)
                    : SnowIdleIntervalMs / 1000.0;
                _lastSnowStepMs = now;
                _lastSnowRenderMs = now;
                StepSnowflakes(dt);
                AmbientOnlyFrame = true;
                if (Visible) RenderFrame();
                return true;
            }

            SkipPresentThisFrame = true;
            AmbientOnlyFrame = true;
            return true;
        }

        if (interactiveDirty && Visible)
        {
            RenderFrame();
            if (!interactiveAnimating)
                Present();
        }

        return interactiveAnimating;
    }

    private void OnCaretTick(object? sender, EventArgs e)
    {
        if (!Visible || !_searchOpen)
        {
            _caretTimer.Stop();
            return;
        }
        _caretVisible = !_caretVisible;
        Redraw();
    }

    private void ResetInteractiveState()
    {
        _dragging = false;
        _dragScale = 1.0;
        _dragOpacity = 1.0;
        SetFrameAlpha(1.0);
        _hover = -1;
        _pressed = -1;
        _focusedIndex = -1;
        _searchOpen = false;
        _searchQuery = string.Empty;
        _logoHoverProgress = 0.0;
        _logoHoverTarget = 0.0;
        _logoHoverAnimating = false;
        _searchExpandProgress = 0.0;
        _searchExpandTarget = 0.0;
        _searchExpandAnimating = false;
        _itemHoverProgress.Clear();
        _caretVisible = true;
        _caretTimer.Stop();
        HideTooltip();
    }

    private void OpenSearch()
    {
        if (_searchOpen) return;
        _searchOpen = true;
        _caretVisible = true;
        _caretTimer.Start();
        StartLogoHover(0.0);
        StartSearchExpand(1.0);
        Redraw();
    }

    private void CloseSearch()
    {
        if (!_searchOpen) return;
        _searchOpen = false;
        _searchQuery = string.Empty;
        _caretTimer.Stop();
        ApplyFilter();
        ResizeForContent();
        StartSearchExpand(0.0);
        Redraw();
    }

    private void HandleEscape()
    {
        if (_searchOpen)
        {
            if (_searchQuery.Length > 0)
            {
                _searchQuery = string.Empty;
                OnSearchQueryChanged();
            }
            else
            {
                CloseSearch();
            }
            return;
        }

        Dismissed?.Invoke();
    }

    private void OnSearchQueryChanged()
    {
        _caretVisible = true;
        _scrollRows = 0;
        ApplyFilter();
        _focusedIndex = _items.Count > 0 ? 0 : -1;
        ResizeForContent();
        Redraw();
    }

    private void ApplyFilter()
    {
        _items.Clear();
        _items.AddRange(DesktopSearch.Filter(_allItems, _searchOpen ? _searchQuery : null));
        if (_focusedIndex >= _items.Count)
            _focusedIndex = _items.Count - 1;
    }

    private void ActivateFocusedOrFirst()
    {
        if (_items.Count == 0) return;
        int index = _focusedIndex >= 0 && _focusedIndex < _items.Count ? _focusedIndex : 0;
        ItemActivated?.Invoke(_items[index]);
    }

    private void MoveFocus(Keys key)
    {
        if (_items.Count == 0) return;

        int next = _focusedIndex;
        if (next < 0)
        {
            next = 0;
        }
        else
        {
            switch (key)
            {
                case Keys.Left:
                    next = Math.Max(0, next - 1);
                    break;
                case Keys.Right:
                    next = Math.Min(_items.Count - 1, next + 1);
                    break;
                case Keys.Up:
                    next = Math.Max(0, next - _columns);
                    break;
                case Keys.Down:
                    next = Math.Min(_items.Count - 1, next + _columns);
                    break;
            }
        }

        if (next == _focusedIndex) return;
        _focusedIndex = next;

        int row = _focusedIndex / Math.Max(1, _columns);
        if (row < _scrollRows) _scrollRows = row;
        else if (row >= _scrollRows + _visibleRows)
            _scrollRows = Math.Clamp(row - _visibleRows + 1, 0, _maxScrollRows);

        Redraw();
    }

    private Point ClientPoint(Message m)
        => new(m.WParam.ToInt32() - Left, m.LParam.ToInt32() - Top);

    private void ScanItems()
    {
        _allItems.Clear();
        _allItems.AddRange(DesktopItems.Scan());
        ApplyFilter();
        _hover = -1;
        _pressed = -1;
        _scrollRows = 0;
    }

    private void SetHover(Point location)
    {
        HotRegion? hit = HitTest(location);
        int hover;
        if (hit == null) hover = -1;
        else if (hit.Kind == RegionKind.LogoSearch) hover = HoverLogo;
        else if (hit.Kind == RegionKind.SearchField) hover = HoverSearch;
        else if (hit.Kind == RegionKind.ToggleDesktop) hover = HoverToggle;
        else if (hit.Kind == RegionKind.Close) hover = HoverClose;
        else hover = HoverItemBase + hit.Index;

        Cursor nextCursor = hit == null
            ? Cursors.Default
            : hit.Kind == RegionKind.SearchField ? Cursors.IBeam : Cursors.Hand;
        if (Cursor != nextCursor) Cursor = nextCursor;

        if (hover == _hover) return;

        _hover = hover;

        StartLogoHover(hover == HoverLogo && !_searchOpen ? 1.0 : 0.0);

        if (hover >= HoverItemBase)
        {
            int idx = hover - HoverItemBase;
            if (!AnimationsEnabled)
            {
                _itemHoverProgress.Clear();
                _itemHoverProgress[idx] = 1.0;
            }
            else
            {
                _itemHoverProgress.TryAdd(idx, 0.0);
                RequestAnimation();
            }
        }
        else if (_itemHoverProgress.Count > 0)
        {
            if (!AnimationsEnabled) _itemHoverProgress.Clear();
            else RequestAnimation();
        }

        UpdateTooltip(hit);
        Redraw();
    }

    private void ClearHover()
    {
        HideTooltip();
        if (_hover == -1 && _pressed == -1) return;

        _hover = -1;
        _pressed = -1;
        Cursor = Cursors.Default;
        StartLogoHover(0.0);

        if (_itemHoverProgress.Count > 0)
        {
            if (!AnimationsEnabled) _itemHoverProgress.Clear();
            else RequestAnimation();
        }

        Redraw();
    }

    private void StartLogoHover(double target)
    {
        if (Math.Abs(target - _logoHoverTarget) < 0.001) return;
        _logoHoverTarget = target;
        if (!AnimationsEnabled)
        {
            _logoHoverProgress = target;
            _logoHoverAnimating = false;
            return;
        }
        _logoHoverFrom = _logoHoverProgress;
        _logoHoverStartMs = Environment.TickCount64;
        _logoHoverAnimating = true;
        RequestAnimation();
    }

    private void StartSearchExpand(double target)
    {
        _searchExpandTarget = target;
        if (!AnimationsEnabled)
        {
            _searchExpandProgress = target;
            _searchExpandAnimating = false;
            return;
        }
        _searchExpandFrom = _searchExpandProgress;
        _searchExpandStartMs = Environment.TickCount64;
        _searchExpandAnimating = true;
        RequestAnimation();
    }

    private void UpdateTooltip(HotRegion? hit)
    {
        if (!Visible || hit == null)
        {
            HideTooltip();
            return;
        }

        string text = hit.Kind switch
        {
            RegionKind.LogoSearch => "Buscar (Ctrl+F)",
            RegionKind.ToggleDesktop => DesktopToggleTooltip(),
            RegionKind.Close => "Cerrar",
            _ => string.Empty
        };

        if (string.IsNullOrEmpty(text))
        {
            HideTooltip();
            return;
        }

        if (text == _activeTooltip) return;
        _activeTooltip = text;
        int tx = hit.Bounds.X + hit.Bounds.Width / 2;
        int ty = hit.Bounds.Bottom + S(6);
        _toolTip.Show(text, this, tx, ty, 4000);
    }

    private void HideTooltip()
    {
        if (string.IsNullOrEmpty(_activeTooltip)) return;
        _activeTooltip = string.Empty;
        if (IsHandleCreated) _toolTip.Hide(this);
    }

    private string DesktopToggleTooltip()
        => _config.Settings.DesktopIconsVisible
            ? "Ocultar iconos del escritorio"
            : "Mostrar iconos del escritorio";

    private void ScrollRows(int rows)
    {
        int old = _scrollRows;
        _scrollRows = Math.Clamp(_scrollRows + rows, 0, _maxScrollRows);
        if (_scrollRows == old) return;

        Redraw();
        Services.DebugLog.Write($"Scroll={_scrollRows}/{_maxScrollRows}");
    }

    private void HandlePointerDown(Point location)
    {
        HotRegion? region = HitTest(location);
        if (region == null)
        {
            // Zona vacía del panel: arrastrar para moverlo (vuelve a su sitio al reabrir).
            _pressed = -1;
            _dragging = true;
            _dragStartCursor = Cursor.Position;
            _dragStartLocation = Location;
            HideTooltip();
            DragStarted?.Invoke(_dragStartCursor);
            return;
        }

        _pressed = region.Kind switch
        {
            RegionKind.LogoSearch => HoverLogo,
            RegionKind.ToggleDesktop => HoverToggle,
            RegionKind.Close => HoverClose,
            RegionKind.Item => HoverItemBase + region.Index,
            _ => -1
        };

        Redraw();
    }

    private void HandlePointerUp(Point location)
    {
        if (_dragging)
        {
            _dragging = false;
            DragEnded?.Invoke(Cursor.Position);
            return;
        }

        int wasPressed = _pressed;
        _pressed = -1;
        if (wasPressed != -1) Redraw();
        HandleClick(location);
    }

    private void HandleClick(Point location)
    {
        HotRegion? region = HitTest(location);
        if (region == null) return;

        switch (region.Kind)
        {
            case RegionKind.LogoSearch:
                OpenSearch();
                break;
            case RegionKind.SearchField:
                _caretVisible = true;
                Redraw();
                break;
            case RegionKind.ToggleDesktop:
                CommandRequested?.Invoke("desktop");
                break;
            case RegionKind.Close:
                Dismissed?.Invoke();
                break;
            case RegionKind.Item:
                if (region.Index >= 0 && region.Index < _items.Count)
                    ItemActivated?.Invoke(_items[region.Index]);
                break;
        }
    }

    private PanelLayout Metrics()
        => new(
            pad: S(12),
            headerH: S(52),
            gridTop: S(52) + S(4),
            gap: S(6),
            cellW: S(88),
            cellH: S(104),
            iconSize: S(48),
            control: S(32),
            bottomPad: S(12),
            scrollReserve: S(8));

    private void ResizeForContent()
    {
        PanelLayout m = Metrics();
        int minWidth = m.Pad * 2 + Math.Max(m.CellW * 3 + m.Gap * 2, m.Control * 4 + m.Gap * 4);
        int minHeight = m.GridTop + m.CellH + m.BottomPad;

        int maxWidth = Math.Max(minWidth, S(_config.Settings.MenuWidthPx));
        int maxHeight = Math.Max(minHeight, S(_config.Settings.MenuMaxHeightPx));
        int usable = Math.Max(m.CellW, maxWidth - m.Pad * 2);

        int countForLayout = Math.Max(1, _allItems.Count);
        _columns = m.ColumnsFor(usable);
        _rows = m.RowsFor(countForLayout, _columns);
        int panelHeight = FitHeight(m, _rows, minHeight, maxHeight);
        bool scroll = _rows > m.VisibleRowsFor(panelHeight);

        if (scroll)
        {
            _columns = m.ColumnsFor(usable - m.ScrollReserve);
            _rows = m.RowsFor(countForLayout, _columns);
            panelHeight = FitHeight(m, _rows, minHeight, maxHeight);
            scroll = _rows > m.VisibleRowsFor(panelHeight);
        }

        int panelWidth = Math.Max(minWidth, m.Pad * 2 + m.GridWidth(_columns) + (scroll ? m.ScrollReserve : 0));
        // Al buscar, el ancho se mantiene (no salta) y el alto se ajusta a los resultados.
        if (_searchOpen)
            panelHeight = FitHeight(m, m.RowsFor(Math.Max(1, _items.Count), _columns), minHeight, maxHeight);

        _panelWidth = panelWidth;
        _panelHeight = panelHeight;

        _rows = m.RowsFor(_items.Count, _columns);
        _visibleRows = m.VisibleRowsFor(panelHeight);
        _maxScrollRows = Math.Max(0, _rows - _visibleRows);
        _scrollRows = Math.Clamp(_scrollRows, 0, _maxScrollRows);

        int totalWidth = panelWidth + S(ShadowPadX) * 2;
        int totalHeight = panelHeight + S(ShadowPadTop) + S(ShadowPadBottom);

        if (Size != new Size(totalWidth, totalHeight))
        {
            Size = new Size(totalWidth, totalHeight);
            ReleaseBuffer();
        }
    }

    private static int FitHeight(PanelLayout m, int rows, int minHeight, int maxHeight)
    {
        int natural = m.GridTop + m.GridHeight(Math.Max(1, rows)) + m.BottomPad;
        if (natural > maxHeight)
            natural = m.GridTop + m.GridHeight(m.VisibleRowsFor(maxHeight)) + m.BottomPad;
        return Math.Clamp(natural, minHeight, maxHeight);
    }

    private RectangleF PanelRect(Size canvasSize)
    {
        float x = S(ShadowPadX);
        float y = S(ShadowPadTop);
        float w = Math.Max(1, canvasSize.Width - S(ShadowPadX) * 2);
        float h = Math.Max(1, canvasSize.Height - S(ShadowPadTop) - S(ShadowPadBottom));
        return new RectangleF(x, y, w, h);
    }

    private HotRegion? HitTest(Point point)
    {
        for (int i = _regions.Count - 1; i >= 0; i--)
            if (_regions[i].Bounds.Contains(point)) return _regions[i];
        return null;
    }

    protected override void Draw(Graphics g, Size size)
        => DrawCore(g, size, allowBackdrop: true, previewMode: false);

    private void DrawCore(Graphics g, Size size, bool allowBackdrop, bool previewMode)
    {
        RectangleF baseRect = PanelRect(size);
        double progress = Math.Clamp(_panelProgress, 0.0, 1.0);
        float scaleFactor = (float)(0.96 + 0.04 * progress);
        float offsetY = (float)((1.0 - progress) * -S(8)); // entra 8 px hacia abajo

        float drawW = baseRect.Width * scaleFactor;
        float drawH = baseRect.Height * scaleFactor;
        float drawX = baseRect.X + (baseRect.Width - drawW) / 2f;
        float drawY = baseRect.Y + (baseRect.Height - drawH) / 2f + offsetY;
        RectangleF panelRect = new(drawX, drawY, drawW, drawH);

        RecomputeLayout(size, baseRect);

        GraphicsState state = g.Save();
        try
        {
            float dragScale = (float)Math.Clamp(_dragScale, DragAbsorption.MinPanelScale, 1.0);
            bool hasDragScale = dragScale < 0.999f;
            if (hasDragScale)
            {
                float anchorX = baseRect.X + baseRect.Width / 2f;
                float anchorY = baseRect.Y;
                g.TranslateTransform(anchorX, anchorY);
                g.ScaleTransform(dragScale, dragScale);
                g.TranslateTransform(-anchorX, -anchorY);
            }

            // El fondo (sombra, cristal, relleno y borde) solo cambia con el tamaño, el tema o el
            // fondo capturado: con el panel abierto se dibuja una vez y se reutiliza en cada frame.
            if (progress >= 0.999 && allowBackdrop)
            {
                string key = $"{size.Width}x{size.Height}|{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_theme)}|{BackdropVersion}|{panelRect}";
                if (_chromeCache == null || _chromeKey != key)
                {
                    _chromeCache?.Dispose();
                    _chromeCache = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using Graphics cg = Graphics.FromImage(_chromeCache);
                    ConfigureGraphics(cg);
                    DrawChrome(cg, panelRect, progress, allowBackdrop);
                    _chromeKey = key;
                }
                if (hasDragScale)
                {
                    g.DrawImage(_chromeCache, 0, 0, size.Width, size.Height);
                }
                else
                {
                    var oldMode = g.CompositingMode;
                    g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    g.DrawImageUnscaled(_chromeCache, 0, 0);
                    g.CompositingMode = oldMode;
                }
            }
            else
            {
                DrawChrome(g, panelRect, progress, allowBackdrop);
            }

            // Transformación suave del contenido acompañando la escala/desplazamiento del panel
            if (progress < 0.999)
            {
                float cx = baseRect.X + baseRect.Width / 2f;
                float cy = baseRect.Y + baseRect.Height / 2f;
                g.TranslateTransform(cx, cy + offsetY);
                g.ScaleTransform(scaleFactor, scaleFactor);
                g.TranslateTransform(-cx, -cy);
            }

            // Nieve ligera navideña: recortada al interior del panel y SIEMPRE detrás de cabecera e iconos,
            // sin invalidar jamás _chromeCache.
            if (ShouldShowSnow)
            {
                DrawSnow(g, baseRect, progress);
            }

            DrawHeader(g, baseRect, progress);
            DrawGrid(g, baseRect, progress, previewMode);

            if (_maxScrollRows > 0) DrawScrollbar(g, progress);
        }
        finally
        {
            g.Restore(state);
        }
    }

    private bool _dragging;
    private double _dragScale = 1.0;
    private double _dragOpacity = 1.0;
    private Point _dragStartCursor;
    private Point _dragStartLocation;
    private Bitmap? _chromeCache;
    private string? _chromeKey;

    private void DrawChrome(Graphics g, RectangleF panelRect, double progress, bool allowBackdrop)
    {
        // Sombra suave debajo del panel (estilo --shadow-float)
        if (!_theme.IsHighContrast)
        {
            Color shadow = Color.FromArgb(
                ClampAlpha((int)Math.Round(_theme.ShadowColor.A * progress)),
                _theme.ShadowColor);
            DrawSoftShadow(g, panelRect, S(ThemePalette.PanelRadiusDip), shadow, _scale);
        }

        float radius = S(ThemePalette.PanelRadiusDip);
        using GraphicsPath panelPath = RoundedRectangle(panelRect, radius);

        if (_theme.UseBlur && allowBackdrop)
        {
            int backdropAlpha = ClampAlpha((int)Math.Round(240 * progress));
            DrawGlass(g, panelRect, radius, _theme.BackgroundOpaque, backdropAlpha, _theme.Background.A);
        }

        int fillAlpha = _theme.UseBlur
            ? ClampAlpha((int)Math.Round(_theme.Background.A * progress))
            : ClampAlpha((int)Math.Round(255 * progress));
        using var bgBrush = new SolidBrush(Color.FromArgb(fillAlpha, _theme.BackgroundOpaque));
        g.FillPath(bgBrush, panelPath);

        int borderAlpha = ClampAlpha((int)Math.Round(_theme.Border.A * progress));
        using var borderPen = RoundedBorderPen(
            Color.FromArgb(borderAlpha, _theme.Border),
            _theme.IsHighContrast ? Math.Max(1.5f, 1.5f * _scale) : 1f);
        g.DrawPath(borderPen, panelPath);
    }

    private void EnsureSnowInitialized()
    {
        if (!_snowInitialized)
            InitializeSnowflakes();
    }

    private void InitializeSnowflakes()
    {
        const float goldenConjugate = 0.6180339887f;
        for (int i = 0; i < MaxSnowflakes; i++)
        {
            float fx = ((i + 0.5f) / MaxSnowflakes + ((i * 7) % 5) * 0.013f) % 1.0f;
            float fy = ((i * goldenConjugate) + 0.11f) % 1.0f;
            float fSize = ((i * 5 + 3) % 11) / 10f;
            float fSpeed = ((i * 3 + 1) % 13) / 12f;
            float fDrift = ((i * 9 + 2) % 10) / 9f;
            float durationSec = 8.0f + 6.0f * fSpeed; // 8 a 14 s por recorrido vertical completo

            _snowflakes[i] = new Snowflake
            {
                NormalizedX = 0.06f + 0.88f * fx,
                NormalizedY = 0.05f + 0.90f * fy,
                SizeDip = 2.0f + 1.0f * fSize, // 2 a 3 DIP
                FallSpeedPerSec = 1.0f / durationSec,
                DriftAmpDip = 2.5f + 3.0f * fDrift,
                DriftFreqRad = 0.65f + 0.55f * (1.0f - fSpeed),
                DriftPhase = i * 1.15f,
                Alpha = (byte)Math.Clamp((int)Math.Round(52 + 37 * fSize), 45, MaxSnowAlpha)
            };
        }
        _snowElapsedSec = 0.0;
        _snowInitialized = true;
    }

    private void StepSnowflakes(double deltaSeconds)
    {
        EnsureSnowInitialized();
        _snowElapsedSec += deltaSeconds;
        for (int i = 0; i < MaxSnowflakes; i++)
        {
            ref Snowflake flake = ref _snowflakes[i];
            flake.NormalizedY += (float)(flake.FallSpeedPerSec * deltaSeconds);
            if (flake.NormalizedY > 1.03f)
                flake.NormalizedY -= 1.06f;
        }
    }

    private void DrawSnow(Graphics g, RectangleF panelRect, double panelAlpha)
    {
        if (panelAlpha <= 0.01 || panelRect.Width <= 4f || panelRect.Height <= 4f) return;
        EnsureSnowInitialized();

        RectangleF innerClip = RectangleF.Inflate(panelRect, -1.5f, -1.5f);
        if (innerClip.Width <= 2f || innerClip.Height <= 2f) return;

        float clipRadius = Math.Max(0f, S(ThemePalette.PanelRadiusDip) - 1.5f);
        Region prevClip = g.Clip;
        using GraphicsPath clipPath = RoundedRectangle(innerClip, clipRadius);
        using SolidBrush snowBrush = new(Color.White);
        using SolidBrush? frostRimBrush = _theme.IsLight ? new SolidBrush(Color.Transparent) : null;
        try
        {
            g.SetClip(clipPath, CombineMode.Intersect);

            float padX = SFloat(8f);
            float usableW = Math.Max(1f, panelRect.Width - padX * 2f);
            float usableH = Math.Max(1f, panelRect.Height);

            for (int i = 0; i < MaxSnowflakes; i++)
            {
                ref readonly Snowflake flake = ref _snowflakes[i];
                int alpha = Math.Clamp((int)Math.Round(flake.Alpha * panelAlpha), 0, MaxSnowAlpha);
                if (alpha <= 0) continue;

                float sizePx = flake.SizeDip * _scale;
                float driftPx = (float)Math.Sin(_snowElapsedSec * flake.DriftFreqRad + flake.DriftPhase)
                                * flake.DriftAmpDip * _scale;
                float cx = panelRect.X + padX + flake.NormalizedX * usableW + driftPx;
                float cy = panelRect.Y + flake.NormalizedY * usableH;

                // En modo claro (#F5F5F7), micro-contorno gris frío al <= 15 % para contraste sutil
                if (frostRimBrush != null)
                {
                    int rimAlpha = Math.Clamp((int)Math.Round(34 * panelAlpha * (flake.Alpha / (double)MaxSnowAlpha)), 0, 38);
                    if (rimAlpha > 0)
                    {
                        float rimPad = Math.Max(0.55f, 0.6f * _scale);
                        frostRimBrush.Color = Color.FromArgb(rimAlpha, 0x6E, 0x7B, 0x8F);
                        g.FillEllipse(frostRimBrush, cx - sizePx * 0.5f - rimPad, cy - sizePx * 0.5f - rimPad,
                            sizePx + rimPad * 2f, sizePx + rimPad * 2f);
                    }
                }

                snowBrush.Color = Color.FromArgb(alpha, 255, 255, 255);
                g.FillEllipse(snowBrush, cx - sizePx * 0.5f, cy - sizePx * 0.5f, sizePx, sizePx);
            }
        }
        finally
        {
            g.Clip = prevClip;
            prevClip.Dispose();
        }
    }

    private void DrawHeader(Graphics g, RectangleF panelRect, double panelAlpha)
    {
        PanelLayout m = Metrics();
        int controlY = (int)panelRect.Y + (m.HeaderH - m.Control) / 2;
        int leftX = (int)panelRect.X + m.Pad;
        int closeX = (int)panelRect.Right - m.Pad - m.Control;
        int toggleX = closeX - m.Gap - m.Control;

        Rectangle toggleRect = new(toggleX, controlY, m.Control, m.Control);
        Rectangle closeRect = new(closeX, controlY, m.Control, m.Control);

        // Logo de Xhanni Studios en reposo -> crossfade a lupa en hover -> píldora de búsqueda al abrir (250 ms).
        int maxSearchW = Math.Max(m.Control, toggleX - m.Gap * 2 - leftX);
        if (_searchExpandProgress > 0.01)
        {
            int w = (int)Math.Round(m.Control + (maxSearchW - m.Control) * _searchExpandProgress);
            DrawSearchBox(g, new Rectangle(leftX, controlY, w, m.Control), panelAlpha);
        }
        else
        {
            Rectangle logoRect = new(leftX, controlY, m.Control, m.Control);
            DrawLogoButton(g, logoRect, panelAlpha);
        }

        // Botón ojo (ocultar/mostrar iconos)
        float headerStroke = Math.Max(1.35f, 1.4f * _scale);
        DrawHeaderButtonBackground(g, toggleRect, _hover == HoverToggle, _pressed == HoverToggle, panelAlpha);
        Color toggleColor = _hover == HoverToggle ? _theme.TextPrimary : _theme.TextSecondary;
        using (var eyePen = new Pen(ApplyAlpha(toggleColor, panelAlpha), headerStroke)
        {
            LineJoin = LineJoin.Round,
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        })
        using (var pupilBrush = new SolidBrush(ApplyAlpha(toggleColor, panelAlpha)))
        {
            DrawEye(g, toggleRect, _config.Settings.DesktopIconsVisible, eyePen, pupilBrush);
        }

        // Botón cerrar
        DrawHeaderButtonBackground(g, closeRect, _hover == HoverClose, _pressed == HoverClose, panelAlpha);
        Color closeColor = _hover == HoverClose ? _theme.TextPrimary : _theme.TextSecondary;
        using (var crossPen = new Pen(ApplyAlpha(closeColor, panelAlpha), headerStroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        })
        {
            DrawCross(g, closeRect, crossPen);
        }
    }


    private void DrawLogoButton(Graphics g, Rectangle bounds, double panelAlpha)
    {
        if (_logoHoverProgress > 0.01 || _hover == HoverLogo || _pressed == HoverLogo)
        {
            double boost = _pressed == HoverLogo ? 1.5 : 1.0;
            double bgAlpha = Math.Max(_logoHoverProgress, (_hover == HoverLogo || _pressed == HoverLogo) ? 1.0 : 0.0) * panelAlpha * boost;
            using var hoverPath = RoundedRectangle(bounds, S(ThemePalette.ControlRadiusDip));
            using var hoverBrush = new SolidBrush(ApplyAlpha(_theme.HoverFill, bgAlpha));
            g.FillPath(hoverBrush, hoverPath);
        }

        // Logo vectorial de Xhanni Studios (~20 px) con crossfade suave a lupa (150 ms)
        double logoAlpha = (1.0 - _logoHoverProgress) * panelAlpha;
        if (logoAlpha > 0.01)
        {
            int logoPx = S(20);
            RectangleF dst = new(
                bounds.X + (bounds.Width - logoPx) / 2f,
                bounds.Y + (bounds.Height - logoPx) / 2f,
                logoPx,
                logoPx);
            DrawBrandLogo(g, dst, (float)logoAlpha);
        }

        double magnifierAlpha = _logoHoverProgress * panelAlpha;
        if (magnifierAlpha > 0.01)
        {
            DrawSearchGlyph(g, bounds, ApplyAlpha(_theme.TextPrimary, magnifierAlpha));
        }
    }

    private void DrawBrandLogo(Graphics g, RectangleF dst, float alpha)
    {
        // Marca de Xhanni Studios (Marca/svg/logo-servidor.svg) dibujada en vector y sin fondo cuadrado,
        // nítida a cualquier DPI y adaptada al modo claro, oscuro y alto contraste.
        // Coordenadas del SVG recortadas a la caja 80..432 (352 unidades).
        float k = dst.Width / 352f;
        PointF P(float x, float y) => new(dst.X + (x - 80f) * k, dst.Y + (y - 80f) * k);

        Color mint = _theme.IsHighContrast
            ? _theme.Accent
            : _theme.IsLight
                ? Color.FromArgb(0x1F, 0x9D, 0x74)
                : Color.FromArgb(0x8F, 0xE3, 0xC3);

        Color ringBase = _theme.IsHighContrast
            ? _theme.TextPrimary
            : Color.FromArgb(_theme.IsLight ? 150 : 140, mint);

        float r = 165f * k;
        PointF c = P(256f, 256f);
        using (var ring = new Pen(ApplyAlpha(ringBase, alpha), Math.Max(1f, Math.Max(1.05f * _scale, 5.61f * k))))
            g.DrawEllipse(ring, c.X - r, c.Y - r, r * 2f, r * 2f);

        using (var xPen = new Pen(ApplyAlpha(_theme.TextPrimary, alpha), Math.Max(1.8f * _scale, 46.2f * k))
               { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawLine(xPen, P(183.4f, 183.4f), P(328.6f, 328.6f));
            g.DrawLine(xPen, P(328.6f, 183.4f), P(183.4f, 328.6f));
        }

        float dr = Math.Max(1.5f * _scale, 24.75f * k);
        PointF d = P(372.6726f, 139.3274f);
        using (var dot = new SolidBrush(ApplyAlpha(mint, alpha)))
            g.FillEllipse(dot, d.X - dr, d.Y - dr, dr * 2f, dr * 2f);
    }

    private void DrawSearchBox(Graphics g, Rectangle bounds, double panelAlpha)
    {
        float radius = bounds.Height / 2f;
        using var path = RoundedRectangle(bounds, radius);
        using var fill = new SolidBrush(ApplyAlpha(_theme.SearchFill, panelAlpha));
        g.FillPath(fill, path);
        if (!_searchOpen && _hover == HoverLogo)
        {
            using var hoverBrush = new SolidBrush(ApplyAlpha(_theme.HoverFill, panelAlpha));
            g.FillPath(hoverBrush, path);
        }

        if (_searchOpen)
        {
            using var border = RoundedBorderPen(ApplyAlpha(_theme.Accent, panelAlpha), 1.5f);
            g.DrawPath(border, path);
        }

        // Lupa fija a la izquierda
        int iconArea = S(34);
        Rectangle glyphRect = new(bounds.X, bounds.Y, Math.Min(iconArea, bounds.Width), bounds.Height);
        DrawSearchGlyph(g, glyphRect, ApplyAlpha(_theme.TextSecondary, panelAlpha));

        if (_searchExpandProgress < 0.35 || bounds.Width < S(64)) return;

        double textAlpha = Math.Clamp((_searchExpandProgress - 0.35) / 0.65, 0.0, 1.0) * panelAlpha;
        RectangleF textRect = new(
            bounds.X + iconArea,
            bounds.Y,
            Math.Max(0, bounds.Width - iconArea - S(8)),
            bounds.Height);

        using Font font = ThemeService.CreateFont(SFloat(ThemePalette.SearchFontSizePx));
        using var fmt = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };

        bool hasText = _searchQuery.Length > 0;
        string display = hasText ? _searchQuery : "Buscar en el escritorio";
        Color color = hasText ? _theme.TextPrimary : _theme.TextSecondary;
        using var textBrush = new SolidBrush(ApplyAlpha(color, textAlpha));
        g.DrawString(display, font, textBrush, textRect, fmt);

        // Caret parpadeante
        if (_searchOpen && _caretVisible && textAlpha > 0.5)
        {
            float textW = hasText
                ? MeasureStringWidth(g, _searchQuery, font)
                : 0f;
            float caretX = Math.Min(textRect.Right - S(2), textRect.X + textW + (hasText ? 1f : 0f));
            float caretPad = S(6);
            using var caretPen = new Pen(ApplyAlpha(_theme.Accent, textAlpha), Math.Max(1.2f, 1.4f * _scale));
            g.DrawLine(caretPen, caretX, bounds.Y + caretPad, caretX, bounds.Bottom - caretPad);
        }
    }

    private void DrawHeaderButtonBackground(Graphics g, Rectangle bounds, bool hovered, bool pressed, double panelAlpha)
    {
        if (!hovered && !pressed) return;
        using var path = RoundedRectangle(bounds, S(ThemePalette.ControlRadiusDip));
        double boost = pressed ? 1.5 : 1.0;
        using var brush = new SolidBrush(ApplyAlpha(_theme.HoverFill, panelAlpha * boost));
        g.FillPath(brush, path);
    }

    private void DrawGrid(Graphics g, RectangleF panelRect, double panelAlpha, bool previewMode)
    {
        if (_items.Count == 0)
        {
            string emptyMsg = _searchOpen && _searchQuery.Length > 0
                ? $"Sin resultados para «{_searchQuery}»"
                : "No hay elementos en el escritorio";

            PanelLayout m = Metrics();
            RectangleF emptyRect = new(
                panelRect.X + m.Pad,
                panelRect.Y + m.GridTop,
                panelRect.Width - m.Pad * 2,
                Math.Max(S(40), panelRect.Height - m.GridTop - m.BottomPad));

            using Font font = ThemeService.CreateFont(SFloat(ThemePalette.SearchFontSizePx));
            using var brush = new SolidBrush(ApplyAlpha(_theme.TextSecondary, panelAlpha));
            using var fmt = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter
            };
            g.DrawString(emptyMsg, font, brush, emptyRect, fmt);
            return;
        }

        PanelLayout layout = Metrics();
        int iconSize = layout.IconSize;
        long elapsedOpenMs = _transition == PanelTransition.Opening
            ? Environment.TickCount64 - _transitionStartMs
            : 10000;

        using Font labelFont = ThemeService.CreateFont(SFloat(ThemePalette.ItemFontSizePx));
        using var labelFormat = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Near,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.LineLimit
        };

        int visibleIndex = 0;
        foreach (HotRegion region in _regions)
        {
            if (region.Kind != RegionKind.Item) continue;
            Rectangle cell = region.Bounds;
            int idx = region.Index;
            if (idx < 0 || idx >= _items.Count) continue;

            // Entrada escalonada de iconos: 15 ms cada uno, máximo 150 ms
            double itemAlpha = panelAlpha;
            float itemOffsetY = 0f;
            if (!previewMode && _transition == PanelTransition.Opening && AnimationsEnabled)
            {
                double delay = Motion.StaggerDelayMs(visibleIndex);
                double t = Math.Clamp((elapsedOpenMs - delay) / 140.0, 0.0, 1.0);
                double eased = Motion.EaseStandard(t);
                itemAlpha = panelAlpha * eased;
                itemOffsetY = (float)((1.0 - eased) * S(6));
            }
            visibleIndex++;

            bool isHovered = _hover == HoverItemBase + idx;
            bool isPressed = _pressed == HoverItemBase + idx;
            bool isFocused = _focusedIndex == idx;

            double hoverAnim = _itemHoverProgress.TryGetValue(idx, out double hp)
                ? Motion.EaseStandard(hp)
                : (isHovered ? 1.0 : 0.0);

            if (hoverAnim > 0.01)
            {
                using var hoverPath = RoundedRectangle(cell, S(12));
                using var hoverFill = new SolidBrush(ApplyAlpha(_theme.HoverFill, itemAlpha * hoverAnim));
                g.FillPath(hoverFill, hoverPath);
            }

            // Foco de teclado visible: anillo de 2 px del color de acento
            if (isFocused)
            {
                RectangleF focusRect = new(cell.X + 1f, cell.Y + 1f, cell.Width - 2f, cell.Height - 2f);
                using var focusPath = RoundedRectangle(focusRect, S(12));
                using var focusPen = RoundedBorderPen(ApplyAlpha(_theme.Accent, itemAlpha), Math.Max(2f, 2f * _scale));
                g.DrawPath(focusPen, focusPath);
            }

            // Escala de icono: 1,04x en hover (120 ms), 0,96x al presionar
            float iconScale = isPressed ? 0.96f : (float)(1.0 + 0.04 * hoverAnim);
            float drawIconSize = iconSize * iconScale;

            float iconCenterX = cell.X + cell.Width / 2f;
            float iconCenterY = cell.Y + S(10) + iconSize / 2f + itemOffsetY;
            RectangleF iconRect = new(
                iconCenterX - drawIconSize / 2f,
                iconCenterY - drawIconSize / 2f,
                drawIconSize,
                drawIconSize);

            MenuItemModel item = _items[idx];
            Bitmap? icon = _icons.Get(item.Path, iconSize);
            if (icon != null)
            {
                DrawBitmapWithAlpha(g, icon, iconRect, (float)itemAlpha);
            }
            else
            {
                DrawFallbackIcon(g, iconRect, item, itemAlpha);
            }

            // Nombre debajo del icono: hasta 2 líneas, 12 px, centradas y con puntos suspensivos
            RectangleF labelRect = new(
                cell.X + S(4),
                cell.Y + S(10) + iconSize + S(6) + itemOffsetY,
                cell.Width - S(8),
                S(34));
            using var labelBrush = new SolidBrush(ApplyAlpha(_theme.TextPrimary, itemAlpha));
            g.DrawString(item.Name, labelFont, labelBrush, labelRect, labelFormat);
        }
    }

    private void RecomputeLayout(Size canvasSize, RectangleF panelRect)
    {
        _regions.Clear();

        PanelLayout m = Metrics();
        int controlY = (int)panelRect.Y + (m.HeaderH - m.Control) / 2;
        int leftX = (int)panelRect.X + m.Pad;
        int closeX = (int)panelRect.Right - m.Pad - m.Control;
        int toggleX = closeX - m.Gap - m.Control;

        if (_searchOpen)
        {
            int searchW = Math.Max(m.Control, toggleX - m.Gap * 2 - leftX);
            _regions.Add(new HotRegion
            {
                Bounds = new Rectangle(leftX, controlY, searchW, m.Control),
                Kind = RegionKind.SearchField
            });
        }
        else
        {
            _regions.Add(new HotRegion
            {
                Bounds = new Rectangle(leftX, controlY, m.Control, m.Control),
                Kind = RegionKind.LogoSearch
            });
        }

        _regions.Add(new HotRegion
        {
            Bounds = new Rectangle(toggleX, controlY, m.Control, m.Control),
            Kind = RegionKind.ToggleDesktop
        });
        _regions.Add(new HotRegion
        {
            Bounds = new Rectangle(closeX, controlY, m.Control, m.Control),
            Kind = RegionKind.Close
        });

        _columns = Math.Max(1, _columns);
        _rows = m.RowsFor(_items.Count, _columns);
        _visibleRows = m.VisibleRowsFor((int)panelRect.Height);
        _maxScrollRows = Math.Max(0, _rows - _visibleRows);
        _scrollRows = Math.Clamp(_scrollRows, 0, _maxScrollRows);

        _gridWidth = m.GridWidth(_columns);
        _gridTop = (int)panelRect.Y + m.GridTop;
        _gridBottom = _gridTop + m.GridHeight(_visibleRows);

        int contentWidth = Math.Max(0, (int)panelRect.Width - m.Pad * 2);
        int occupied = _gridWidth + (_maxScrollRows > 0 ? m.ScrollReserve : 0);
        _gridLeft = (int)panelRect.X + m.Pad + Math.Max(0, (contentWidth - occupied) / 2);

        for (int row = _scrollRows; row < Math.Min(_rows, _scrollRows + _visibleRows); row++)
        {
            int y = _gridTop + (row - _scrollRows) * (m.CellH + m.Gap);
            for (int column = 0; column < _columns; column++)
            {
                int index = row * _columns + column;
                if (index >= _items.Count) break;

                int x = _gridLeft + column * (m.CellW + m.Gap);
                _regions.Add(new HotRegion
                {
                    Bounds = new Rectangle(x, y, m.CellW, m.CellH),
                    Kind = RegionKind.Item,
                    Index = index
                });
            }
        }
    }


    private void DrawSearchGlyph(Graphics g, Rectangle bounds, Color color)
    {
        string? iconFont = ThemeService.IconFontFamilyName;
        if (!string.IsNullOrEmpty(iconFont))
        {
            using var font = new Font(iconFont, SFloat(16f), FontStyle.Regular, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(color);
            using var fmt = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString("\uE721", font, brush, bounds, fmt);
            return;
        }

        // Respaldo vectorial nítido (lupa de 16 px)
        float cx = bounds.X + bounds.Width / 2f - S(1);
        float cy = bounds.Y + bounds.Height / 2f - S(1);
        float r = SFloat(5.5f);
        using var pen = new Pen(color, Math.Max(1.35f, 1.4f * _scale))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawEllipse(pen, cx - r, cy - r, r * 2f, r * 2f);
        g.DrawLine(pen, cx + r * 0.72f, cy + r * 0.72f, cx + r * 1.45f, cy + r * 1.45f);
    }

    private void DrawEye(Graphics g, Rectangle bounds, bool visible, Pen pen, Brush pupil)
    {
        float w = S(16);
        float h = S(10);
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

    private void DrawFallbackIcon(Graphics g, RectangleF iconRect, MenuItemModel item, double alpha)
    {
        Color tint = item.Type == ItemType.Folder
            ? Color.FromArgb(255, 240, 185, 65)
            : _theme.Accent;

        using var shape = RoundedRectangle(iconRect, S(10));
        using var fill = new SolidBrush(ApplyAlpha(Color.FromArgb(52, tint), alpha));
        using var stroke = RoundedBorderPen(ApplyAlpha(Color.FromArgb(140, tint), alpha), 1f);
        g.FillPath(fill, shape);
        g.DrawPath(stroke, shape);

        string glyph = string.IsNullOrWhiteSpace(item.Name)
            ? "?"
            : item.Name.Trim()[0].ToString().ToUpperInvariant();
        using Font font = ThemeService.CreateFont(SFloat(18f), FontStyle.Bold);
        using var textBrush = new SolidBrush(ApplyAlpha(_theme.TextPrimary, alpha));
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(glyph, font, textBrush, iconRect, fmt);
    }

    private void DrawScrollbar(Graphics g, double panelAlpha)
    {
        int trackHeight = Math.Max(0, _gridBottom - _gridTop);
        if (trackHeight <= 0 || _maxScrollRows <= 0) return;

        int thumbHeight = Math.Clamp(trackHeight * _visibleRows / Math.Max(1, _rows), S(20), trackHeight);
        int thumbY = _gridTop + (trackHeight - thumbHeight) * _scrollRows / _maxScrollRows;
        int x = _gridLeft + _gridWidth + S(4);

        using var track = new SolidBrush(ApplyAlpha(_theme.ScrollbarTrack, panelAlpha));
        using var thumb = new SolidBrush(ApplyAlpha(_theme.ScrollbarThumb, panelAlpha));
        using GraphicsPath trackPath = RoundedRectangle(new RectangleF(x, _gridTop, S(3), trackHeight), S(1));
        using GraphicsPath thumbPath = RoundedRectangle(new RectangleF(x, thumbY, S(3), thumbHeight), S(1));
        g.FillPath(track, trackPath);
        g.FillPath(thumb, thumbPath);
    }

    private static void DrawBitmapWithAlpha(Graphics g, Bitmap bmp, RectangleF dst, float alpha)
    {
        alpha = Math.Clamp(alpha, 0f, 1f);
        if (alpha >= 0.999f)
        {
            g.DrawImage(bmp, dst);
            return;
        }

        var cm = new ColorMatrix { Matrix33 = alpha };
        using var attrs = new ImageAttributes();
        attrs.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
        PointF[] pts =
        {
            new(dst.Left, dst.Top),
            new(dst.Right, dst.Top),
            new(dst.Left, dst.Bottom)
        };
        g.DrawImage(bmp, pts, new RectangleF(0, 0, bmp.Width, bmp.Height), GraphicsUnit.Pixel, attrs);
    }

    private static float MeasureStringWidth(Graphics g, string text, Font font)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        using var fmt = StringFormat.GenericTypographic;
        fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
        return g.MeasureString(text, font, 10000, fmt).Width;
    }


    private static Color ApplyAlpha(Color color, double factor)
        => Color.FromArgb(ClampAlpha((int)Math.Round(color.A * Math.Clamp(factor, 0.0, 2.0))), color.R, color.G, color.B);

    private int S(int dip) => (int)Math.Round(dip * _scale);
    private float SFloat(float dip) => dip * _scale;
}
