using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using XhanniHaze.Native;
using XhanniHaze.Services;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze.UI;

/// <summary>
/// Burbuja superior Liquid Glass centrada en el borde del monitor,
/// con pulso iridiscente estilo Siri al presionar.
/// </summary>
internal sealed class EdgeTab : LayeredForm
{
    private const int LeaveGraceMs = 120;
    private const int PadXDip = 14;
    private const int PadTopDip = 8;
    private const int PadBottomDip = 14;
    private const int LightsIdleIntervalMs = 36; // ~28 fps cuando solo parpadean las luces
    private const double PreviewLightsElapsedSeconds = 0.85;

    private readonly Timer _hideTimer = new();
    private readonly Timer _leaveTimer = new() { Interval = LeaveGraceMs };
    private readonly long _lightsEpochMs = Environment.TickCount64;
    private ThemePalette _theme = ThemeService.ReadFromSystem();
    private float _opacity = 0.72f;
    private float _scale = 1f;
    private int _capsuleWidth = 160;
    private int _capsuleHeight = 16;
    private bool _seasonalDecorEnabled = true;
    private SeasonalMode? _previewSeasonalMode;
    private long _lastLightsRenderMs;

    private double _hoverProgress;
    private double _hoverFrom;
    private double _hoverTarget;
    private long _hoverStartMs;
    private bool _hoverAnimating;

    private bool _siriPulsing;
    private long _siriPulseStartMs;
    private double _siriPulseProgress;

    private bool _dragTargetActive;
    private double _dragProximity;
    private bool _dragInDropZone;

    public event Action? Clicked;

    /// <summary>False mientras la aplicación está suspendida.</summary>
    public bool ReactionsEnabled { get; set; } = true;

    /// <summary>Altura visible de la cápsula (sin márgenes de sombra/glow).</summary>
    public int CapsuleHeight => _capsuleHeight;

    /// <summary>Distancia desde el borde superior de la ventana hasta el borde inferior de la cápsula.</summary>
    public int CapsuleBottomOffset => S(PadTopDip) + _capsuleHeight;

    /// <summary>Rectángulo interactivo en coordenadas de pantalla (incluye el borde superior hasta la cápsula).</summary>
    public Rectangle HitBounds
    {
        get
        {
            int padX = S(PadXDip);
            int padTop = S(PadTopDip);
            int extra = S(2);
            return new Rectangle(
                Left + padX - extra,
                Top,
                _capsuleWidth + extra * 2,
                padTop + _capsuleHeight + extra);
        }
    }

    /// <summary>Rectángulo de absorción de la cápsula Liquid Glass en coordenadas de pantalla.</summary>
    public Rectangle TargetDropBounds
    {
        get
        {
            int padX = S(PadXDip);
            int padTop = S(PadTopDip);
            return new Rectangle(
                Left + padX,
                Top + padTop,
                _capsuleWidth,
                _capsuleHeight);
        }
    }

    /// <summary>Centro de la cápsula Liquid Glass en coordenadas de pantalla.</summary>
    public Point TargetCenterScreen
    {
        get
        {
            Rectangle bounds = TargetDropBounds;
            return new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        }
    }

    public EdgeTab()
    {
        AccessibleName = "Abrir panel de Xhanni Haze";
        AccessibleRole = AccessibleRole.PushButton;
        _hideTimer.Tick += (_, _) => BeginFadeOut();
        _leaveTimer.Tick += (_, _) => BeginFadeOut();
        AnimationsEnabled = _theme.AnimationsEnabled;
        UpdateWindowSize();
    }

    private SeasonalMode EffectiveSeasonalMode
        => _theme.IsHighContrast
            ? SeasonalMode.None
            : (_previewSeasonalMode ?? SeasonalTheme.ResolveCurrent(_seasonalDecorEnabled, _theme.IsHighContrast));

    private bool ShouldAnimateLights
        => Visible && AnimationsEnabled && EffectiveSeasonalMode != SeasonalMode.None;

    public void ApplyTheme(ThemePalette theme)
    {
        _theme = theme;
        AnimationsEnabled = theme.AnimationsEnabled;
        if (!Visible) return;

        if (ShouldAnimateLights)
            RequestAnimation();
        Redraw();
    }

    public void SetSeasonalDecor(bool enabled)
    {
        if (_seasonalDecorEnabled == enabled) return;
        _seasonalDecorEnabled = enabled;
        if (!Visible) return;

        if (ShouldAnimateLights)
            RequestAnimation();
        Redraw();
    }

    public void Configure(int tabWidth, int tabHeight, double opacity, int hideAfterMs, float scale = 1f)
    {
        _capsuleWidth = Math.Max(40, tabWidth);
        _capsuleHeight = Math.Max(8, tabHeight);
        _opacity = (float)Math.Clamp(opacity, 0.08, 1.0);
        _scale = Math.Clamp(scale, 0.75f, 3f);
        _hideTimer.Interval = Math.Clamp(hideAfterMs, 300, 60000);
        UpdateWindowSize();
        if (Visible) Redraw();
    }

    /// <summary>Se coloca fija en el centro del monitor, sin seguir la X del cursor.</summary>
    public void ShowAt(RECT monitor)
    {
        _siriPulsing = false;
        _siriPulseProgress = 0.0;

        int left = monitor.Left + (monitor.Right - monitor.Left - Width) / 2;
        Rectangle target = new(left, monitor.Top, Width, Height);
        bool reposition = Bounds != target;
        if (reposition) SetBoundsNoActivate(target.X, target.Y, target.Width, target.Height);

        if (!Visible)
        {
            if (_theme.UseBlur) CaptureBackdrop(Bounds);
            RenderFrame();
            ShowWithFade(Motion.PanelOpenMs);
        }
        else if (reposition)
        {
            HideNow();
            if (_theme.UseBlur) CaptureBackdrop(Bounds);
            RenderFrame();
            ShowWithFade(Motion.PanelOpenMs);
        }
        else
        {
            FadeIn(Motion.PanelOpenMs);
        }

        SetHover(true);

        _leaveTimer.Stop();
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    /// <summary>
    /// Asoma la barra Liquid Glass en el borde superior del monitor del panel como objetivo de absorción
    /// durante el arrastre, desactivando los temporizadores de ocultación e interferencias del borde.
    /// </summary>
    public void BeginDragTarget(RECT monitor, float scale)
    {
        float clampedScale = float.IsFinite(scale) ? Math.Clamp(scale, 0.75f, 3f) : 1f;
        if (Math.Abs(clampedScale - _scale) > 0.001f)
        {
            _scale = clampedScale;
            UpdateWindowSize();
        }

        _hideTimer.Stop();
        _leaveTimer.Stop();
        _siriPulsing = false;
        _siriPulseProgress = 0.0;
        _dragTargetActive = true;
        _dragProximity = 0.0;
        _dragInDropZone = false;

        int left = monitor.Left + (monitor.Right - monitor.Left - Width) / 2;
        Rectangle target = new(left, monitor.Top, Width, Height);
        bool reposition = Bounds != target;
        if (reposition) SetBoundsNoActivate(target.X, target.Y, target.Width, target.Height);

        if (!Visible)
        {
            if (_theme.UseBlur) CaptureBackdrop(Bounds);
            RenderFrame();
            ShowWithFade(Motion.PanelOpenMs);
        }
        else if (reposition)
        {
            HideNow();
            if (_theme.UseBlur) CaptureBackdrop(Bounds);
            RenderFrame();
            ShowWithFade(Motion.PanelOpenMs);
        }
        else
        {
            FadeIn(Motion.PanelOpenMs);
        }
    }

    /// <summary>
    /// Actualiza la proximidad visual de arrastre: intensifica el reflejo Liquid Glass y
    /// enciende el halo iridiscente estilo Siri al entrar en la zona de absorción.
    /// </summary>
    public void UpdateDragProximity(double proximity, bool inDropZone)
    {
        if (!_dragTargetActive) return;

        double clamped = double.IsFinite(proximity) ? Math.Clamp(proximity, 0.0, 1.0) : 0.0;
        if (Math.Abs(clamped - _dragProximity) < 0.005 && inDropZone == _dragInDropZone) return;

        _dragProximity = clamped;
        _dragInDropZone = inDropZone;
        if (Visible) Redraw();
    }

    /// <summary>
    /// Finaliza el modo objetivo de arrastre: dispara el pulso Siri si el panel fue absorbido
    /// o oculta la barra limpiamente si se soltó fuera de la zona.
    /// </summary>
    public void EndDragTarget(bool absorbed)
    {
        if (!_dragTargetActive && !Visible) return;

        _dragTargetActive = false;
        _dragProximity = 0.0;
        _dragInDropZone = false;

        if (absorbed)
        {
            TriggerSiriPulseAndHide();
        }
        else
        {
            HideTab();
        }
    }

    /// <summary>
    /// Dispara el pulso iridiscente estilo Siri y desvanece la burbuja al abrir el panel.
    /// Si animaciones están desactivadas o hay alto contraste, oculta al instante.
    /// </summary>
    public void TriggerSiriPulseAndHide()
    {
        _hideTimer.Stop();
        _leaveTimer.Stop();
        _hoverTarget = 0.0;
        _hoverAnimating = false;

        if (!Visible || !AnimationsEnabled || _theme.IsHighContrast)
        {
            ResetAnimationState();
            HideNow();
            return;
        }

        _siriPulsing = true;
        _siriPulseProgress = 0.0;
        _siriPulseStartMs = Environment.TickCount64;
        SetFrameAlpha(1.0);
        RenderFrame();
        Present();
        RequestAnimation();
    }

    /// <summary>Oculta la burbuja; en suspensión se hace sin animación.</summary>
    public void HideTab(bool immediate = false)
    {
        ResetAnimationState();
        if (immediate) HideNow();
        else FadeOut(durationMs: Motion.PanelCloseMs);
    }

    /// <summary>Detiene toda animación y libera buffers GDI mientras la app está suspendida.</summary>
    public void ReleaseResources()
    {
        ResetAnimationState();
        ReleaseBuffer();
    }

    /// <summary>
    /// Renderiza de forma determinista la burbuja en un Bitmap (sin premultiplicar)
    /// para QA visual y pruebas, sin requerir ventana HWND visible.
    /// </summary>
    internal Bitmap RenderPreview(
        ThemePalette theme,
        bool hover = false,
        double siriPulseProgress = 0.0,
        SeasonalMode seasonalMode = SeasonalMode.None)
    {
        ThemePalette prevTheme = _theme;
        bool prevAnimEnabled = AnimationsEnabled;
        SeasonalMode? prevPreviewSeasonal = _previewSeasonalMode;
        double prevHover = _hoverProgress;
        double prevHoverTarget = _hoverTarget;
        bool prevHoverAnim = _hoverAnimating;
        double prevSiri = _siriPulseProgress;
        bool prevSiriPulsing = _siriPulsing;
        bool prevDragTarget = _dragTargetActive;
        double prevDragProx = _dragProximity;
        bool prevDragDrop = _dragInDropZone;

        try
        {
            _theme = theme;
            AnimationsEnabled = theme.AnimationsEnabled;
            _previewSeasonalMode = seasonalMode;
            _hoverProgress = hover ? 1.0 : 0.0;
            _hoverTarget = _hoverProgress;
            _hoverAnimating = false;
            _siriPulseProgress = Math.Clamp(siriPulseProgress, 0.0, 1.0);
            _siriPulsing = _siriPulseProgress > 0.001 && !theme.IsHighContrast;
            _dragTargetActive = false;
            _dragProximity = 0.0;
            _dragInDropZone = false;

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
            _hoverProgress = prevHover;
            _hoverTarget = prevHoverTarget;
            _hoverAnimating = prevHoverAnim;
            _siriPulseProgress = prevSiri;
            _siriPulsing = prevSiriPulsing;
            _dragTargetActive = prevDragTarget;
            _dragProximity = prevDragProx;
            _dragInDropZone = prevDragDrop;
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) ResetAnimationState();
        base.OnVisibleChanged(e);
    }

    protected override void Draw(Graphics g, Size size)
        => DrawCore(g, size, allowBackdrop: true, previewMode: false);

    private void DrawCore(Graphics g, Size size, bool allowBackdrop, bool previewMode)
    {
        RectangleF baseRect = CapsuleRect(size);
        double pulse = !_theme.IsHighContrast && _siriPulsing
            ? Math.Clamp(_siriPulseProgress, 0.0, 1.0)
            : 0.0;
        float pulseIntensity = pulse > 0.001 && pulse < 0.999
            ? (float)Math.Sin(pulse * Math.PI)
            : 0f;

        double dragBoost = _dragTargetActive && AnimationsEnabled && !_theme.IsHighContrast
            ? _dragProximity
            : 0.0;
        double highlight = Math.Clamp(Math.Max(_hoverProgress, dragBoost), 0.0, 1.0);
        bool dragHalo = _dragTargetActive && _dragInDropZone && AnimationsEnabled && !_theme.IsHighContrast;
        float haloIntensity = Math.Max(pulseIntensity, dragHalo ? 0.85f : 0f);
        float haloPhase = pulseIntensity > 0.001f ? (float)pulse : 0.35f;

        RectangleF capsuleRect = baseRect;
        if (pulseIntensity > 0.001f)
        {
            float bloomScale = 1.0f + 0.055f * pulseIntensity;
            float w = baseRect.Width * bloomScale;
            float h = baseRect.Height * bloomScale;
            capsuleRect = new RectangleF(
                baseRect.X + (baseRect.Width - w) / 2f,
                baseRect.Y + (baseRect.Height - h) / 2f,
                w,
                h);
        }

        float radius = capsuleRect.Height / 2f;
        using GraphicsPath path = RoundedRectangle(capsuleRect, radius);

        if (_theme.IsHighContrast)
        {
            bool hcActive = _hoverProgress > 0.5 || (_dragTargetActive && _dragInDropZone);
            using var bg = new SolidBrush(_theme.BackgroundOpaque);
            using var border = RoundedBorderPen(hcActive ? _theme.Accent : _theme.Border, Math.Max(1.5f, 1.5f * _scale));
            g.FillPath(bg, path);
            g.DrawPath(border, path);
            DrawIndicatorPill(g, capsuleRect, hcActive ? 1f : pulseIntensity);
            return;
        }

        // Sombra exterior suave para contraste tanto sobre fondos claros como oscuros
        DrawCapsuleShadow(g, capsuleRect, radius);

        // Glow exterior iridiscente Siri (sin recorte gracias a los márgenes)
        if (haloIntensity > 0.001f)
            DrawSiriOuterGlow(g, capsuleRect, radius, haloPhase, haloIntensity);

        if (_theme.UseBlur)
        {
            if (allowBackdrop)
            {
                DrawGlass(g, capsuleRect, radius, _theme.BackgroundOpaque, 238, _theme.Background.A);
            }
            else
            {
                // Base translúcida para RenderPreview sin captura de pantalla en vivo
                int previewBaseAlpha = _theme.IsLight ? 205 : 195;
                using var previewBase = new SolidBrush(Color.FromArgb(previewBaseAlpha, _theme.BackgroundOpaque));
                g.FillPath(previewBase, path);
            }

            // Tinte de cristal suavemente más presente en hover o proximidad de arrastre
            float hoverLift = (float)(highlight * 0.16);
            float tintScale = Math.Clamp(_opacity / 0.72f + hoverLift, 0.50f, 1.0f);
            int overlayAlpha = ClampAlpha((int)Math.Round(_theme.Background.A * tintScale * (allowBackdrop ? 0.82f : 0.45f)));
            using (var fill = new SolidBrush(Color.FromArgb(overlayAlpha, _theme.BackgroundOpaque)))
                g.FillPath(fill, path);

            // Reflejo especular vertical estilo Apple Liquid Glass (mitad superior luminosa)
            DrawLiquidGlassSpecular(g, capsuleRect, path, highlight);

            // Destello especular interno durante el pulso Siri o zona de absorción
            if (haloIntensity > 0.001f)
                DrawSiriInnerSheen(g, capsuleRect, path, haloPhase, haloIntensity);

            // Contorno exterior ultra sutil + borde interior luminoso de 1 px (más brillante arriba)
            DrawLiquidGlassBorder(g, capsuleRect, radius, highlight);
        }
        else
        {
            // Sin transparencia en Windows: fondo sólido limpio sin desenfoque
            using var fill = new SolidBrush(_theme.BackgroundOpaque);
            g.FillPath(fill, path);

            float accentMix = _dragTargetActive && _dragInDropZone
                ? 0.85f
                : (float)(highlight * 0.45);
            Color borderColor = accentMix > 0.01f
                ? BlendColor(_theme.Border, _theme.Accent, accentMix)
                : _theme.Border;
            using var border = RoundedBorderPen(borderColor, Math.Max(1f, _scale));
            g.DrawPath(border, path);
        }

        // Borde iridiscente animado del pulso Siri o zona de absorción
        if (haloIntensity > 0.001f)
        {
            DrawSiriBorder(g, capsuleRect, radius, haloPhase, haloIntensity);
        }
        else if (_dragTargetActive && _dragInDropZone && !AnimationsEnabled)
        {
            using var dropBorder = RoundedBorderPen(_theme.Accent, Math.Max(1.5f, 1.5f * _scale));
            g.DrawPath(dropBorder, path);
        }

        SeasonalMode seasonalMode = EffectiveSeasonalMode;
        if (seasonalMode != SeasonalMode.None)
        {
            DrawSeasonalLights(g, capsuleRect, path, seasonalMode, highlight, previewMode);
        }
        else
        {
            DrawIndicatorPill(g, capsuleRect, Math.Max(haloIntensity, (float)highlight));
        }
    }

    private void DrawCapsuleShadow(Graphics g, RectangleF capsuleRect, float radius)
    {
        int baseAlpha = _theme.IsLight ? 46 : 74;
        const int layers = 4;
        for (int i = layers; i >= 1; i--)
        {
            float t = i / (float)layers;
            float spreadX = i * 1.6f * _scale;
            float spreadY = i * 1.4f * _scale;
            float offsetY = (1.0f + i * 1.15f) * _scale;
            int alpha = ClampAlpha((int)Math.Round(baseAlpha * (1.0f - t * 0.72f) / layers * 1.35f));
            if (alpha <= 0) continue;

            RectangleF r = new(
                capsuleRect.X - spreadX * 0.55f,
                capsuleRect.Y + offsetY - spreadY * 0.25f,
                capsuleRect.Width + spreadX * 1.1f,
                capsuleRect.Height + spreadY * 0.75f);

            using GraphicsPath sp = RoundedRectangle(r, radius + spreadY * 0.45f);
            using SolidBrush sb = new(Color.FromArgb(alpha, 0, 0, 0));
            g.FillPath(sb, sp);
        }
    }

    private void DrawLiquidGlassSpecular(Graphics g, RectangleF capsuleRect, GraphicsPath clipPath, double highlight)
    {
        if (capsuleRect.Width < 1f || capsuleRect.Height < 1f) return;

        int topAlpha = _theme.IsLight
            ? ClampAlpha((int)Math.Round(150 + highlight * 55))
            : ClampAlpha((int)Math.Round(56 + highlight * 42));
        int midAlpha = _theme.IsLight
            ? ClampAlpha((int)Math.Round(34 + highlight * 22))
            : ClampAlpha((int)Math.Round(12 + highlight * 14));
        int botAlpha = _theme.IsLight ? 0 : ClampAlpha((int)Math.Round(8 + highlight * 12));

        using var brush = new LinearGradientBrush(
            new PointF(capsuleRect.X, capsuleRect.Top),
            new PointF(capsuleRect.X, capsuleRect.Bottom),
            Color.FromArgb(topAlpha, 255, 255, 255),
            Color.FromArgb(botAlpha, 255, 255, 255));
        brush.InterpolationColors = new ColorBlend
        {
            Colors = new[]
            {
                Color.FromArgb(topAlpha, 255, 255, 255),
                Color.FromArgb(midAlpha, 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255),
                Color.FromArgb(botAlpha, 255, 255, 255)
            },
            Positions = new[] { 0.0f, 0.46f, 0.62f, 1.0f }
        };

        g.FillPath(brush, clipPath);
    }

    private void DrawLiquidGlassBorder(Graphics g, RectangleF capsuleRect, float radius, double highlight)
    {
        if (capsuleRect.Width < 2f || capsuleRect.Height < 2f) return;

        // Halo exterior ultrafino oscuro para definir el borde sobre fondos muy claros
        using (GraphicsPath outerPath = RoundedRectangle(capsuleRect, radius))
        using (var outerPen = new Pen(Color.FromArgb(_theme.IsLight ? 28 : 42, 0, 0, 0), 1f) { LineJoin = LineJoin.Round })
        {
            g.DrawPath(outerPen, outerPath);
        }

        // Borde interior luminoso de 1 px (más brillante arriba, más suave abajo)
        RectangleF innerRect = RectangleF.Inflate(capsuleRect, -0.5f, -0.5f);
        if (innerRect.Width < 1f || innerRect.Height < 1f) return;

        int topAlpha = _theme.IsLight
            ? ClampAlpha((int)Math.Round(215 + highlight * 35))
            : ClampAlpha((int)Math.Round(120 + highlight * 70));
        int botAlpha = _theme.IsLight
            ? ClampAlpha((int)Math.Round(48 + highlight * 26))
            : ClampAlpha((int)Math.Round(26 + highlight * 28));

        Color topColor = Color.FromArgb(topAlpha, 255, 255, 255);
        Color botColor = _theme.IsLight
            ? Color.FromArgb(botAlpha, 255, 255, 255)
            : Color.FromArgb(botAlpha, 255, 255, 255);

        using var borderBrush = new LinearGradientBrush(
            new PointF(innerRect.X, innerRect.Top),
            new PointF(innerRect.X, innerRect.Bottom),
            topColor,
            botColor);
        using var borderPen = new Pen(borderBrush, Math.Max(1f, _scale)) { LineJoin = LineJoin.Round };
        using GraphicsPath innerPath = RoundedRectangle(innerRect, Math.Max(0.5f, innerRect.Height / 2f));
        g.DrawPath(borderPen, innerPath);
    }

    private void DrawSiriOuterGlow(Graphics g, RectangleF capsuleRect, float radius, float progress, float intensity)
    {
        float[] widths = { 8.5f * _scale, 5.2f * _scale, 2.6f * _scale };
        int[] alphas = { 30, 62, 118 };

        RectangleF gradRect = RectangleF.Inflate(capsuleRect, 10f * _scale, 10f * _scale);
        if (gradRect.Width < 2f || gradRect.Height < 2f) return;

        float angle = -18f + progress * 320f;
        for (int i = 0; i < widths.Length; i++)
        {
            int layerAlpha = ClampAlpha((int)Math.Round(alphas[i] * intensity));
            if (layerAlpha <= 0) continue;

            using LinearGradientBrush brush = CreateSiriGradient(gradRect, angle, layerAlpha);
            using var pen = new Pen(brush, widths[i]) { LineJoin = LineJoin.Round };
            RectangleF expand = RectangleF.Inflate(capsuleRect, widths[i] * 0.22f, widths[i] * 0.22f);
            using GraphicsPath glowPath = RoundedRectangle(expand, radius + widths[i] * 0.22f);
            g.DrawPath(pen, glowPath);
        }
    }

    private void DrawSiriInnerSheen(Graphics g, RectangleF capsuleRect, GraphicsPath clipPath, float progress, float intensity)
    {
        if (capsuleRect.Width < 2f || capsuleRect.Height < 2f) return;

        float center = Math.Clamp(0.15f + progress * 0.70f, 0.1f, 0.9f);
        float left = Math.Max(0.0f, center - 0.28f);
        float right = Math.Min(1.0f, center + 0.28f);
        int peakAlpha = ClampAlpha((int)Math.Round((_theme.IsLight ? 115 : 88) * intensity));
        int mintAlpha = ClampAlpha((int)Math.Round(55 * intensity));

        using var sheen = new LinearGradientBrush(
            new PointF(capsuleRect.Left, capsuleRect.Top),
            new PointF(capsuleRect.Right, capsuleRect.Bottom),
            Color.Transparent,
            Color.Transparent);
        sheen.InterpolationColors = new ColorBlend
        {
            Colors = new[]
            {
                Color.Transparent,
                Color.FromArgb(mintAlpha, 0x8F, 0xE3, 0xC3),
                Color.FromArgb(peakAlpha, 255, 255, 255),
                Color.FromArgb(mintAlpha, 0x9D, 0x7B, 0xFF),
                Color.Transparent
            },
            Positions = new[]
            {
                0.0f,
                Math.Max(0.01f, left),
                center,
                Math.Min(0.99f, right),
                1.0f
            }
        };

        g.FillPath(sheen, clipPath);
    }

    private void DrawSiriBorder(Graphics g, RectangleF capsuleRect, float radius, float progress, float intensity)
    {
        if (capsuleRect.Width < 2f || capsuleRect.Height < 2f) return;

        int alpha = ClampAlpha((int)Math.Round(235 * intensity));
        if (alpha <= 0) return;

        float angle = -18f + progress * 320f;
        using LinearGradientBrush brush = CreateSiriGradient(capsuleRect, angle, alpha);
        using var pen = new Pen(brush, Math.Max(1.6f, 1.75f * _scale)) { LineJoin = LineJoin.Round };
        using GraphicsPath borderPath = RoundedRectangle(capsuleRect, radius);
        g.DrawPath(pen, borderPath);
    }

    private static LinearGradientBrush CreateSiriGradient(RectangleF rect, float angleDeg, int alpha)
    {
        int a = ClampAlpha(alpha);
        Color blue = Color.FromArgb(a, 0x29, 0x97, 0xFF);
        Color mint = Color.FromArgb(a, 0x8F, 0xE3, 0xC3);
        Color violet = Color.FromArgb(a, 0x9D, 0x7B, 0xFF);
        Color glowWhite = Color.FromArgb(a, 0xF5, 0xFB, 0xFF);

        var brush = new LinearGradientBrush(rect, blue, blue, angleDeg, isAngleScaleable: false);
        brush.InterpolationColors = new ColorBlend
        {
            Colors = new[] { blue, mint, glowWhite, violet, blue },
            Positions = new[] { 0.0f, 0.28f, 0.50f, 0.74f, 1.0f }
        };
        return brush;
    }

    private void DrawIndicatorPill(Graphics g, RectangleF capsuleRect, float pulseIntensity)
    {
        float presence = (float)Math.Clamp(Math.Max(_hoverProgress, pulseIntensity), 0.0, 1.0);
        Color pillColor;
        if (_theme.IsHighContrast)
        {
            pillColor = _theme.TextPrimary;
        }
        else
        {
            Color rest = _theme.IsLight
                ? Color.FromArgb(135, 0x1D, 0x1D, 0x1F)
                : Color.FromArgb(145, 0xF5, 0xF5, 0xF7);
            Color active = _theme.IsLight
                ? Color.FromArgb(220, 0x1D, 0x1D, 0x1F)
                : Color.FromArgb(245, 255, 255, 255);
            pillColor = BlendColor(rest, active, presence);
        }

        float baseW = Math.Min(SFloat(30f), capsuleRect.Width * 0.22f);
        float pillW = baseW + SFloat(5f) * presence;
        float pillH = Math.Clamp(capsuleRect.Height * 0.21f, 2.5f * _scale, 4.0f * _scale);

        RectangleF pillRect = new(
            capsuleRect.X + (capsuleRect.Width - pillW) / 2f,
            capsuleRect.Y + (capsuleRect.Height - pillH) / 2f,
            pillW,
            pillH);

        using GraphicsPath pillPath = RoundedRectangle(pillRect, pillH / 2f);
        using var pillBrush = new SolidBrush(pillColor);
        g.FillPath(pillBrush, pillPath);
    }

    private void DrawSeasonalLights(
        Graphics g,
        RectangleF capsuleRect,
        GraphicsPath clipPath,
        SeasonalMode mode,
        double highlight,
        bool previewMode)
    {
        if (capsuleRect.Width < 16f || capsuleRect.Height < 4f) return;

        const int count = SeasonalTheme.BubbleLightCount;
        float margin = Math.Max(SFloat(18f), capsuleRect.Width * 0.16f);
        float span = Math.Max(0f, capsuleRect.Width - margin * 2f);
        float startX = capsuleRect.X + (capsuleRect.Width - span) * 0.5f;
        float cy = capsuleRect.Y + capsuleRect.Height * 0.5f;

        double elapsedSec = previewMode
            ? PreviewLightsElapsedSeconds
            : (Environment.TickCount64 - _lightsEpochMs) / 1000.0;

        GraphicsState saved = g.Save();
        try
        {
            g.SetClip(clipPath, CombineMode.Intersect);

            // Hilo ultrafino sutil que une la fila simétrica de luces dentro del cristal
            Color wireColor = _theme.IsLight
                ? Color.FromArgb(26, 0x1D, 0x1D, 0x1F)
                : Color.FromArgb(28, 255, 255, 255);
            using (var wirePen = new Pen(wireColor, Math.Max(0.85f, 0.9f * _scale))
                   { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(wirePen, startX, cy, startX + span, cy);
            }

            float haloRadius = SFloat(5.4f);
            float bulbDia = SFloat(3.1f);
            float bulbR = bulbDia * 0.5f;
            float specDia = Math.Max(0.9f, SFloat(1.05f));

            for (int i = 0; i < count; i++)
            {
                float lx = count > 1
                    ? startX + span * (i / (float)(count - 1))
                    : capsuleRect.X + capsuleRect.Width * 0.5f;

                Color bulbColor = SeasonalTheme.GetLightColor(mode, i);
                double twinkle = SeasonalTheme.ComputeLightOpacity(i, elapsedSec, AnimationsEnabled);
                double opacity = AnimationsEnabled
                    ? Math.Clamp(twinkle + highlight * 0.10, SeasonalTheme.LightMinOpacity, 1.0)
                    : SeasonalTheme.LightStaticOpacity;

                // Halo bokeh cálido/menta/champagne suave (~5.4 DIP)
                int haloAlpha = ClampAlpha((int)Math.Round((_theme.IsLight ? 90 : 112) * opacity));
                if (haloAlpha > 0 && haloRadius > 1f)
                {
                    using var haloPath = new GraphicsPath();
                    haloPath.AddEllipse(lx - haloRadius, cy - haloRadius, haloRadius * 2f, haloRadius * 2f);
                    using var pgb = new PathGradientBrush(haloPath)
                    {
                        CenterPoint = new PointF(lx, cy),
                        CenterColor = Color.FromArgb(haloAlpha, bulbColor),
                        SurroundColors = new[] { Color.FromArgb(0, bulbColor) }
                    };
                    g.FillPath(pgb, haloPath);
                }

                // En modo claro, micro-anillo de soporte sutil para recortar champagne y menta sobre vidrio #F5F5F7
                if (_theme.IsLight)
                {
                    float rimR = bulbR + Math.Max(0.65f, 0.7f * _scale);
                    int rimAlpha = ClampAlpha((int)Math.Round(46 * opacity));
                    using var rimBrush = new SolidBrush(Color.FromArgb(rimAlpha, 0x2C, 0x28, 0x20));
                    g.FillEllipse(rimBrush, lx - rimR, cy - rimR, rimR * 2f, rimR * 2f);
                }

                // Núcleo luminoso (~3 DIP)
                int bulbAlpha = ClampAlpha((int)Math.Round(255 * opacity));
                using (var bulbBrush = new SolidBrush(Color.FromArgb(bulbAlpha, bulbColor)))
                {
                    g.FillEllipse(bulbBrush, lx - bulbR, cy - bulbR, bulbDia, bulbDia);
                }

                // Punto especular nítido de cristal
                int specAlpha = ClampAlpha((int)Math.Round(105 * opacity));
                if (specAlpha > 0)
                {
                    using var specBrush = new SolidBrush(Color.FromArgb(specAlpha, 255, 255, 255));
                    g.FillEllipse(specBrush, lx - bulbR * 0.45f, cy - bulbR * 0.55f, specDia, specDia);
                }
            }
        }
        finally
        {
            g.Restore(saved);
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (!ReactionsEnabled)
        {
            base.WndProc(ref m);
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_EDGE)
        {
            if (_dragTargetActive) return;
            try
            {
                int x = m.WParam.ToInt32();
                int y = m.LParam.ToInt32();
                // Ya visible: seguir. Oculta: solo asomarse sobre el escritorio.
                if (!Visible && !Input.MouseEdgeHook.IsDesktopUnder(new Point(x, y))) return;
                ShowAt(MonitorHelper.ForPoint(new Point(x, y)));
            }
            catch (Exception ex)
            {
                Services.DebugLog.Write("EdgeTab error: " + ex);
            }
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_LEAVE)
        {
            if (_dragTargetActive) return;
            if (Visible && !_siriPulsing)
            {
                SetHover(false);
                _hideTimer.Stop();
                _leaveTimer.Stop();
                _leaveTimer.Start();
            }
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_CLICK)
        {
            if (_dragTargetActive) return;
            if (!_siriPulsing)
            {
                SetHover(false);
                Clicked?.Invoke();
            }
            return;
        }

        base.WndProc(ref m);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!ReactionsEnabled || _siriPulsing || _dragTargetActive) return;

        RectangleF localHit = RectangleF.Inflate(CapsuleRect(ClientSize), S(2), S(2));
        if (localHit.Contains(e.Location) || e.Location.Y <= localHit.Bottom)
        {
            SetHover(false);
            Clicked?.Invoke();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hideTimer.Dispose();
            _leaveTimer.Dispose();
        }
        base.Dispose(disposing);
    }

    private void BeginFadeOut()
    {
        if (!Visible || _siriPulsing || _dragTargetActive) return;
        _hideTimer.Stop();
        _leaveTimer.Stop();
        SetHover(false);
        FadeOut(durationMs: Motion.PanelCloseMs);
    }

    private void ResetAnimationState()
    {
        _hideTimer.Stop();
        _leaveTimer.Stop();
        _hoverProgress = 0.0;
        _hoverTarget = 0.0;
        _hoverAnimating = false;
        _siriPulsing = false;
        _siriPulseProgress = 0.0;
        _dragTargetActive = false;
        _dragProximity = 0.0;
        _dragInDropZone = false;
    }

    private void SetHover(bool hovering)
    {
        double target = !ReactionsEnabled || !hovering ? 0.0 : 1.0;
        if (Math.Abs(target - _hoverTarget) < 0.001) return;

        _hoverTarget = target;
        if (!AnimationsEnabled)
        {
            _hoverProgress = target;
            _hoverAnimating = false;
            if (Visible) Redraw();
            return;
        }

        _hoverFrom = _hoverProgress;
        _hoverStartMs = Environment.TickCount64;
        _hoverAnimating = true;
        RequestAnimation();
    }

    protected override bool OnAnimationFrame(double deltaMs)
    {
        bool interactiveAnimating = false;
        bool needsRender = false;
        long now = Environment.TickCount64;

        if (_hoverAnimating)
        {
            double t = Math.Clamp((now - _hoverStartMs) / (double)Motion.LogoHoverMs, 0.0, 1.0);
            double eased = Motion.EaseStandard(t);
            _hoverProgress = _hoverFrom + (_hoverTarget - _hoverFrom) * eased;
            needsRender = true;

            if (t >= 1.0)
            {
                _hoverProgress = _hoverTarget;
                _hoverAnimating = false;
            }
            else
            {
                interactiveAnimating = true;
            }
        }

        if (_siriPulsing)
        {
            double rawT = Math.Clamp((now - _siriPulseStartMs) / (double)Motion.SiriPulseMs, 0.0, 1.0);
            _siriPulseProgress = Motion.EaseStandard(rawT);
            needsRender = true;

            if (rawT > 0.65)
            {
                double fadeT = Math.Clamp((rawT - 0.65) / 0.35, 0.0, 1.0);
                SetFrameAlpha(1.0 - Motion.EaseStandard(fadeT));
            }
            else
            {
                SetFrameAlpha(1.0);
            }

            if (rawT >= 1.0)
            {
                _siriPulsing = false;
                _siriPulseProgress = 0.0;
                HideNow();
                return false;
            }

            interactiveAnimating = true;
        }

        bool lightsAnimating = ShouldAnimateLights && !_siriPulsing;
        if (lightsAnimating && !interactiveAnimating && !needsRender)
        {
            if (now - _lastLightsRenderMs >= LightsIdleIntervalMs)
            {
                _lastLightsRenderMs = now;
                AmbientOnlyFrame = true;
                if (Visible) RenderFrame();
                return true;
            }

            SkipPresentThisFrame = true;
            AmbientOnlyFrame = true;
            return true;
        }

        if (needsRender && Visible)
        {
            _lastLightsRenderMs = now;
            RenderFrame();
        }

        return interactiveAnimating || lightsAnimating;
    }

    private void UpdateWindowSize()
    {
        int totalW = _capsuleWidth + S(PadXDip) * 2;
        int totalH = _capsuleHeight + S(PadTopDip) + S(PadBottomDip);
        if (Width != totalW || Height != totalH)
        {
            Width = totalW;
            Height = totalH;
            ReleaseBuffer();
        }
    }

    private RectangleF CapsuleRect(Size size)
    {
        float padX = S(PadXDip);
        float padTop = S(PadTopDip);
        float padBottom = S(PadBottomDip);
        float w = Math.Max(8f, size.Width - padX * 2f);
        float h = Math.Max(6f, size.Height - padTop - padBottom);
        return new RectangleF(padX, padTop, w, h);
    }

    private int S(int dip) => (int)Math.Round(dip * _scale);
    private float SFloat(float dip) => dip * _scale;

    private static Color BlendColor(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            ClampAlpha((int)Math.Round(a.A + (b.A - a.A) * t)),
            ClampAlpha((int)Math.Round(a.R + (b.R - a.R) * t)),
            ClampAlpha((int)Math.Round(a.G + (b.G - a.G) * t)),
            ClampAlpha((int)Math.Round(a.B + (b.B - a.B) * t)));
    }
}
