using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using XhanniHaze.Native;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze.UI;

/// <summary>
/// Mascota-agente minimalista de Xhanni Studios (estilo Apple / Astro Bot / EVE),
/// 100 % vectorial GDI+, centrada en el borde superior del monitor con seguimiento
/// ocular en hover y pulso iridiscente estilo Siri al presionar.
/// </summary>
internal sealed class EdgeTab : LayeredForm
{
    private const int LeaveGraceMs = 120;
    private const int MascotWidthDip = 56;
    private const int MascotHeightDip = 42;
    private const int PadXDip = 18;
    private const int PadTopDip = 10;
    private const int PadBottomDip = 18;
    private const float PeekOffsetDip = 18f;
    private const float MaxEyeLookDip = 2.8f;
    private const float EyeLookSpanDip = 84f;

    private static readonly Color BrandMint = Color.FromArgb(255, 0x8F, 0xE3, 0xC3);
    private static readonly Color BrandMintBright = Color.FromArgb(255, 0xD8, 0xFF, 0xF0);
    private static readonly Color BrandMintDeep = Color.FromArgb(255, 0x5E, 0xC9, 0xA2);
    private static readonly Color BrandBlue = Color.FromArgb(255, 0x29, 0x97, 0xFF);
    private static readonly Color VisorTopColor = Color.FromArgb(255, 0x16, 0x19, 0x22);
    private static readonly Color VisorBottomColor = Color.FromArgb(255, 0x0B, 0x0D, 0x12);

    private readonly Timer _hideTimer = new();
    private readonly Timer _leaveTimer = new() { Interval = LeaveGraceMs };
    private ThemePalette _theme = ThemeService.ReadFromSystem();
    private float _opacity = 0.72f;
    private float _scale = 1f;
    private int _capsuleWidth = MascotWidthDip;
    private int _capsuleHeight = MascotHeightDip;

    private double _hoverProgress;
    private double _hoverFrom;
    private double _hoverTarget;
    private long _hoverStartMs;
    private bool _hoverAnimating;

    private double _peekProgress = 1.0;
    private double _peekFrom = 1.0;
    private double _peekTarget = 1.0;
    private long _peekStartMs;
    private int _peekDurationMs = Motion.PanelOpenMs;
    private bool _peekAnimating;

    private double _lookX;
    private double _lookTargetX;
    private bool _lookAnimating;

    private bool _siriPulsing;
    private long _siriPulseStartMs;
    private double _siriPulseProgress;

    public event Action? Clicked;

    /// <summary>False mientras la aplicación está suspendida.</summary>
    public bool ReactionsEnabled { get; set; } = true;

    /// <summary>Altura visible de la mascota (sin márgenes de sombra/glow).</summary>
    public int CapsuleHeight => _capsuleHeight;

    /// <summary>Distancia desde el borde superior de la ventana hasta el borde inferior de la mascota.</summary>
    public int CapsuleBottomOffset => S(PadTopDip) + _capsuleHeight;

    /// <summary>Rectángulo interactivo en coordenadas de pantalla (incluye el borde superior hasta la mascota).</summary>
    public Rectangle HitBounds
    {
        get
        {
            int padX = S(PadXDip);
            int padTop = S(PadTopDip);
            int extra = S(4);
            return new Rectangle(
                Left + padX - extra,
                Top,
                _capsuleWidth + extra * 2,
                padTop + _capsuleHeight + extra);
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

    public void ApplyTheme(ThemePalette theme)
    {
        _theme = theme;
        AnimationsEnabled = theme.AnimationsEnabled;
        if (Visible) Redraw();
    }

    public void Configure(int tabWidth, int tabHeight, double opacity, int hideAfterMs, float scale = 1f)
    {
        // La silueta de la mascota mantiene sus proporciones vectoriales 56 × 42 DIP escaladas por DPI;
        // los parámetros de ancho/alto se conservan por compatibilidad con la configuración existente.
        _ = tabWidth;
        _ = tabHeight;
        _opacity = (float)Math.Clamp(opacity, 0.08, 1.0);
        _scale = Math.Clamp(scale, 0.75f, 3f);
        _capsuleWidth = S(MascotWidthDip);
        _capsuleHeight = S(MascotHeightDip);
        _hideTimer.Interval = Math.Clamp(hideAfterMs, 300, 60000);
        UpdateWindowSize();
        if (Visible) Redraw();
    }

    /// <summary>Se asoma centrada en el borde superior del monitor, sin desplazarse lateralmente.</summary>
    public void ShowAt(RECT monitor, int? cursorScreenX = null)
    {
        _siriPulsing = false;
        _siriPulseProgress = 0.0;

        int left = monitor.Left + (monitor.Right - monitor.Left - Width) / 2;
        Rectangle target = new(left, monitor.Top, Width, Height);
        bool reposition = Bounds != target;
        if (reposition) SetBoundsNoActivate(target.X, target.Y, target.Width, target.Height);

        bool animatePeek = AnimationsEnabled && !_theme.IsHighContrast;

        if (!Visible)
        {
            if (_theme.UseBlur) CaptureBackdrop(Bounds);
            if (animatePeek)
            {
                _peekProgress = 0.0;
                StartPeek(from: 0.0, to: 1.0, Motion.PanelOpenMs);
                RenderFrame();
                ShowWithFade(Motion.PanelOpenMs);
            }
            else
            {
                _peekProgress = 1.0;
                _peekTarget = 1.0;
                _peekAnimating = false;
                RenderFrame();
                ShowWithFade(0);
            }
        }
        else if (reposition)
        {
            HideNow();
            if (_theme.UseBlur) CaptureBackdrop(Bounds);
            if (animatePeek)
            {
                _peekProgress = 0.0;
                StartPeek(from: 0.0, to: 1.0, Motion.PanelOpenMs);
                RenderFrame();
                ShowWithFade(Motion.PanelOpenMs);
            }
            else
            {
                _peekProgress = 1.0;
                _peekTarget = 1.0;
                _peekAnimating = false;
                RenderFrame();
                ShowWithFade(0);
            }
        }
        else
        {
            if (animatePeek)
            {
                if (_peekTarget < 0.99 || _peekProgress < 0.99)
                    StartPeek(from: _peekProgress, to: 1.0, Motion.PanelOpenMs);
                FadeIn(Motion.PanelOpenMs);
            }
            else
            {
                _peekProgress = 1.0;
                _peekTarget = 1.0;
                _peekAnimating = false;
                FadeIn(0);
            }
        }

        SetHover(true);
        if (cursorScreenX.HasValue)
            SetLookTargetFromScreenX(cursorScreenX.Value);

        _leaveTimer.Stop();
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    /// <summary>
    /// Dispara el pulso iridiscente estilo Siri con guiño alegre y desvanece la mascota al abrir el panel.
    /// Si las animaciones están desactivadas o hay alto contraste, oculta al instante.
    /// </summary>
    public void TriggerSiriPulseAndHide()
    {
        _hideTimer.Stop();
        _leaveTimer.Stop();
        _hoverTarget = 0.0;
        _hoverAnimating = false;
        _peekAnimating = false;
        _peekProgress = 1.0;
        _peekTarget = 1.0;
        _lookAnimating = false;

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

    /// <summary>Oculta la mascota; en suspensión o sin animaciones se hace al instante.</summary>
    public void HideTab(bool immediate = false)
    {
        if (immediate || !AnimationsEnabled || _theme.IsHighContrast)
        {
            ResetAnimationState();
            HideNow();
            return;
        }

        BeginFadeOut();
    }

    /// <summary>Detiene toda animación y libera buffers GDI mientras la app está suspendida.</summary>
    public void ReleaseResources()
    {
        ResetAnimationState();
        ReleaseBuffer();
    }

    /// <summary>
    /// Renderiza de forma determinista la mascota en un Bitmap (sin premultiplicar)
    /// para QA visual y pruebas, sin requerir ventana HWND visible.
    /// </summary>
    internal Bitmap RenderPreview(ThemePalette theme, bool hover = false, double siriPulseProgress = 0.0, double lookX = 0.0)
    {
        ThemePalette prevTheme = _theme;
        double prevHover = _hoverProgress;
        double prevHoverTarget = _hoverTarget;
        bool prevHoverAnim = _hoverAnimating;
        double prevSiri = _siriPulseProgress;
        bool prevSiriPulsing = _siriPulsing;
        double prevPeek = _peekProgress;
        double prevPeekTarget = _peekTarget;
        bool prevPeekAnim = _peekAnimating;
        double prevLook = _lookX;
        double prevLookTarget = _lookTargetX;
        bool prevLookAnim = _lookAnimating;

        try
        {
            _theme = theme;
            _hoverProgress = hover ? 1.0 : 0.0;
            _hoverTarget = _hoverProgress;
            _hoverAnimating = false;
            _siriPulseProgress = Math.Clamp(siriPulseProgress, 0.0, 1.0);
            _siriPulsing = _siriPulseProgress > 0.001 && !theme.IsHighContrast;
            _peekProgress = 1.0;
            _peekTarget = 1.0;
            _peekAnimating = false;
            _lookX = Math.Clamp(lookX, -1.0, 1.0);
            _lookTargetX = _lookX;
            _lookAnimating = false;

            var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                ConfigureGraphics(g);
                g.Clear(Color.Transparent);
                DrawCore(g, new Size(Width, Height), allowBackdrop: false);
            }
            return bmp;
        }
        finally
        {
            _theme = prevTheme;
            _hoverProgress = prevHover;
            _hoverTarget = prevHoverTarget;
            _hoverAnimating = prevHoverAnim;
            _siriPulseProgress = prevSiri;
            _siriPulsing = prevSiriPulsing;
            _peekProgress = prevPeek;
            _peekTarget = prevPeekTarget;
            _peekAnimating = prevPeekAnim;
            _lookX = prevLook;
            _lookTargetX = prevLookTarget;
            _lookAnimating = prevLookAnim;
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) ResetAnimationState();
        base.OnVisibleChanged(e);
    }

    protected override void Draw(Graphics g, Size size)
        => DrawCore(g, size, allowBackdrop: true);

    private void DrawCore(Graphics g, Size size, bool allowBackdrop)
    {
        float peekOffsetY = _theme.IsHighContrast
            ? 0f
            : (float)((1.0 - Math.Clamp(_peekProgress, 0.0, 1.0)) * -SFloat(PeekOffsetDip));

        RectangleF baseRect = MascotBodyRect(size, peekOffsetY);

        double pulse = !_theme.IsHighContrast && _siriPulsing
            ? Math.Clamp(_siriPulseProgress, 0.0, 1.0)
            : 0.0;
        float pulseIntensity = pulse > 0.001 && pulse < 0.999
            ? (float)Math.Sin(pulse * Math.PI)
            : 0f;

        RectangleF bodyRect = baseRect;
        if (pulseIntensity > 0.001f)
        {
            // Bloom sutil 1.0 -> 1.06 -> 1.0 durante el pulso Siri
            float bloomScale = 1.0f + 0.06f * pulseIntensity;
            float w = baseRect.Width * bloomScale;
            float h = baseRect.Height * bloomScale;
            bodyRect = new RectangleF(
                baseRect.X + (baseRect.Width - w) / 2f,
                baseRect.Y + (baseRect.Height - h) / 2f,
                w,
                h);
        }

        float bodyRadius = bodyRect.Height * 0.40f;
        using GraphicsPath bodyPath = RoundedRectangle(bodyRect, bodyRadius);

        if (_theme.IsHighContrast)
        {
            DrawHighContrastMascot(g, bodyRect, bodyRadius, bodyPath);
            return;
        }

        // 1. Sombra exterior multicapa suave para contraste sobre fondos claros y oscuros
        DrawMascotShadow(g, bodyRect, bodyRadius);

        // 2. Halo exterior suave en hover (menta/azul) o halo iridiscente Siri al hacer clic
        if (pulseIntensity > 0.001f)
            DrawSiriOuterGlow(g, bodyRect, bodyRadius, (float)pulse, pulseIntensity);
        else if (_hoverProgress > 0.01)
            DrawHoverOuterGlow(g, bodyRect, bodyRadius, (float)_hoverProgress);

        // 3. Antenita / sello minimalista de Xhanni Studios sobre la corona
        DrawBrandAntenna(g, bodyRect, pulseIntensity);

        // 4. Cuerpo cerámico / Liquid Glass
        if (_theme.UseBlur)
        {
            if (allowBackdrop)
            {
                DrawGlass(g, bodyRect, bodyRadius, _theme.BackgroundOpaque, 240, _theme.Background.A);
            }
            else
            {
                int previewBaseAlpha = _theme.IsLight ? 218 : 206;
                using var previewBase = new SolidBrush(Color.FromArgb(previewBaseAlpha, _theme.BackgroundOpaque));
                g.FillPath(previewBase, bodyPath);
            }

            float hoverLift = (float)(_hoverProgress * 0.12);
            float tintScale = Math.Clamp(_opacity / 0.72f + hoverLift, 0.55f, 1.0f);
            int overlayAlpha = ClampAlpha((int)Math.Round(_theme.Background.A * tintScale * (allowBackdrop ? 0.78f : 0.42f)));
            using (var fill = new SolidBrush(Color.FromArgb(overlayAlpha, _theme.BackgroundOpaque)))
                g.FillPath(fill, bodyPath);

            DrawCeramicShading(g, bodyRect, bodyPath);
            DrawLiquidGlassSpecular(g, bodyRect, bodyPath);

            if (pulseIntensity > 0.001f)
                DrawSiriInnerSheen(g, bodyRect, bodyPath, (float)pulse, pulseIntensity);

            DrawLiquidGlassBorder(g, bodyRect, bodyRadius);
        }
        else
        {
            using var fill = new SolidBrush(_theme.BackgroundOpaque);
            g.FillPath(fill, bodyPath);

            DrawCeramicShading(g, bodyRect, bodyPath);
            DrawLiquidGlassSpecular(g, bodyRect, bodyPath);

            if (pulseIntensity > 0.001f)
                DrawSiriInnerSheen(g, bodyRect, bodyPath, (float)pulse, pulseIntensity);

            Color borderColor = _hoverProgress > 0.01
                ? BlendColor(_theme.Border, BrandMint, (float)(_hoverProgress * 0.55))
                : _theme.Border;
            using var border = RoundedBorderPen(borderColor, Math.Max(1f, _scale));
            g.DrawPath(border, bodyPath);
        }

        // 5. Borde iridiscente animado del pulso Siri
        if (pulseIntensity > 0.001f)
            DrawSiriBorder(g, bodyRect, bodyRadius, (float)pulse, pulseIntensity);

        // 6. Visor facial interno + ojos expresivos menta
        RectangleF visorRect = VisorRect(bodyRect);
        DrawVisor(g, visorRect, pulseIntensity);
        DrawEyes(g, visorRect, pulseIntensity);
    }

    private void DrawHighContrastMascot(Graphics g, RectangleF bodyRect, float bodyRadius, GraphicsPath bodyPath)
    {
        Color accentOrText = _hoverProgress > 0.5 ? _theme.Accent : _theme.TextPrimary;
        Color bodyBorderColor = _hoverProgress > 0.5 ? _theme.Accent : _theme.Border;

        // Antenita sólida en alto contraste
        float cx = bodyRect.X + bodyRect.Width / 2f;
        float stemTop = bodyRect.Top - SFloat(4.0f);
        float orbR = SFloat(2.2f);
        using (var stemPen = new Pen(accentOrText, Math.Max(1.5f, SFloat(1.6f))) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(stemPen, cx, bodyRect.Top + SFloat(0.5f), cx, stemTop);
        using (var orbBrush = new SolidBrush(accentOrText))
            g.FillEllipse(orbBrush, cx - orbR, stemTop - orbR, orbR * 2f, orbR * 2f);

        // Cuerpo sólido sin blur ni sombra
        using (var bg = new SolidBrush(_theme.BackgroundOpaque))
            g.FillPath(bg, bodyPath);
        using (var border = RoundedBorderPen(bodyBorderColor, Math.Max(1.5f, 1.5f * _scale)))
            g.DrawPath(border, bodyPath);

        // Visor interior en alto contraste
        RectangleF visorRect = VisorRect(bodyRect);
        float visorRadius = visorRect.Height * 0.46f;
        using (GraphicsPath visorPath = RoundedRectangle(visorRect, visorRadius))
        using (var visorBg = new SolidBrush(_theme.BackgroundOpaque))
        using (var visorPen = RoundedBorderPen(accentOrText, Math.Max(1.2f, 1.2f * _scale)))
        {
            g.FillPath(visorBg, visorPath);
            g.DrawPath(visorPen, visorPath);
        }

        // Ojos limpios y bien contrastados (óvalos en reposo, arcos felices en hover)
        DrawHighContrastEyes(g, visorRect, accentOrText);
    }

    private void DrawHighContrastEyes(Graphics g, RectangleF visorRect, Color eyeColor)
    {
        float spacing = visorRect.Width * 0.34f;
        float lookPx = (float)(Math.Clamp(_lookX, -1.0, 1.0) * SFloat(MaxEyeLookDip));
        float cy = visorRect.Y + visorRect.Height * 0.52f;
        float leftX = visorRect.X + visorRect.Width * 0.5f - spacing * 0.5f + lookPx;
        float rightX = visorRect.X + visorRect.Width * 0.5f + spacing * 0.5f + lookPx;

        if (_hoverProgress > 0.5)
        {
            float arcW = SFloat(7.0f);
            float arcH = SFloat(3.8f);
            using var pen = new Pen(eyeColor, Math.Max(2.2f, SFloat(2.6f)))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            DrawHappyArc(g, pen, leftX, cy, arcW, arcH);
            DrawHappyArc(g, pen, rightX, cy, arcW, arcH);
        }
        else
        {
            float eyeW = SFloat(5.6f);
            float eyeH = SFloat(8.8f);
            using var brush = new SolidBrush(eyeColor);
            FillRoundedEye(g, brush, leftX, cy, eyeW, eyeH);
            FillRoundedEye(g, brush, rightX, cy, eyeW, eyeH);
        }
    }

    private void DrawMascotShadow(Graphics g, RectangleF bodyRect, float radius)
    {
        int baseAlpha = _theme.IsLight ? 44 : 80;
        const int layers = 4;
        for (int i = layers; i >= 1; i--)
        {
            float t = i / (float)layers;
            float spreadX = i * 2.0f * _scale;
            float spreadY = i * 1.8f * _scale;
            float offsetY = (1.4f + i * 1.45f) * _scale;
            int alpha = ClampAlpha((int)Math.Round(baseAlpha * (1.0f - t * 0.72f) / layers * 1.35f));
            if (alpha <= 0) continue;

            RectangleF r = new(
                bodyRect.X - spreadX * 0.55f,
                bodyRect.Y + offsetY - spreadY * 0.25f,
                bodyRect.Width + spreadX * 1.1f,
                bodyRect.Height + spreadY * 0.8f);

            using GraphicsPath sp = RoundedRectangle(r, radius + spreadY * 0.45f);
            using SolidBrush sb = new(Color.FromArgb(alpha, 0, 0, 0));
            g.FillPath(sb, sp);
        }
    }

    private void DrawHoverOuterGlow(Graphics g, RectangleF bodyRect, float radius, float hover)
    {
        float[] widths = { 6.2f * _scale, 3.0f * _scale };
        int[] alphas = { _theme.IsLight ? 26 : 36, _theme.IsLight ? 48 : 66 };

        RectangleF gradRect = RectangleF.Inflate(bodyRect, 8f * _scale, 8f * _scale);
        if (gradRect.Width < 2f || gradRect.Height < 2f) return;

        for (int i = 0; i < widths.Length; i++)
        {
            int a = ClampAlpha((int)Math.Round(alphas[i] * hover));
            if (a <= 0) continue;

            using var brush = new LinearGradientBrush(
                new PointF(gradRect.Left, gradRect.Top),
                new PointF(gradRect.Right, gradRect.Bottom),
                Color.FromArgb(a, BrandMint.R, BrandMint.G, BrandMint.B),
                Color.FromArgb(a, BrandBlue.R, BrandBlue.G, BrandBlue.B));
            using var pen = new Pen(brush, widths[i]) { LineJoin = LineJoin.Round };
            RectangleF expand = RectangleF.Inflate(bodyRect, widths[i] * 0.20f, widths[i] * 0.20f);
            using GraphicsPath glowPath = RoundedRectangle(expand, radius + widths[i] * 0.20f);
            g.DrawPath(pen, glowPath);
        }
    }

    private void DrawBrandAntenna(Graphics g, RectangleF bodyRect, float pulseIntensity)
    {
        float cx = bodyRect.X + bodyRect.Width / 2f;
        float stemBaseY = bodyRect.Top + SFloat(0.6f);
        float orbCenterY = bodyRect.Top - SFloat(4.3f);
        float orbRadius = SFloat(2.25f) * (1.0f + 0.14f * pulseIntensity);

        float glowStrength = (float)Math.Clamp(0.45 + _hoverProgress * 0.35 + pulseIntensity * 0.55, 0.0, 1.0);

        // Tallo minimalista con acabado metálico/cerámico
        Color stemBottom = _theme.IsLight
            ? Color.FromArgb(185, 0xC2, 0xC6, 0xCE)
            : Color.FromArgb(185, 0x52, 0x56, 0x62);
        Color stemTop = Color.FromArgb(220, BrandMint.R, BrandMint.G, BrandMint.B);
        RectangleF stemBounds = new(cx - SFloat(1.5f), orbCenterY, SFloat(3.0f), Math.Max(1f, stemBaseY - orbCenterY));
        using (var stemBrush = new LinearGradientBrush(
            new PointF(cx, stemBounds.Top),
            new PointF(cx, stemBounds.Bottom),
            stemTop,
            stemBottom))
        using (var stemPen = new Pen(stemBrush, Math.Max(1.2f, SFloat(1.5f))) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawLine(stemPen, cx, stemBaseY, cx, orbCenterY + orbRadius * 0.4f);
        }

        // Glow suave alrededor del nodo luminoso
        float glowRadius = orbRadius * (2.3f + 0.7f * pulseIntensity);
        RectangleF glowRect = new(cx - glowRadius, orbCenterY - glowRadius, glowRadius * 2f, glowRadius * 2f);
        using (var glowPath = new GraphicsPath())
        {
            glowPath.AddEllipse(glowRect);
            using var glowBrush = new PathGradientBrush(glowPath)
            {
                CenterColor = Color.FromArgb(ClampAlpha((int)Math.Round(135 * glowStrength)), BrandMint.R, BrandMint.G, BrandMint.B),
                SurroundColors = new[] { Color.FromArgb(0, BrandBlue.R, BrandBlue.G, BrandBlue.B) }
            };
            g.FillEllipse(glowBrush, glowRect);
        }

        // Orbe luminoso de marca (#8FE3C3 -> #2997FF)
        RectangleF orbRect = new(cx - orbRadius, orbCenterY - orbRadius, orbRadius * 2f, orbRadius * 2f);
        using (var orbBrush = new LinearGradientBrush(
            new PointF(orbRect.Left, orbRect.Top),
            new PointF(orbRect.Right, orbRect.Bottom),
            pulseIntensity > 0.1f ? BrandMintBright : BrandMint,
            BrandBlue))
        {
            g.FillEllipse(orbBrush, orbRect);
        }

        // Micro-destello especular blanco en el orbe
        float dotR = orbRadius * 0.36f;
        using var dotBrush = new SolidBrush(Color.FromArgb(220, 255, 255, 255));
        g.FillEllipse(dotBrush, cx - orbRadius * 0.45f, orbCenterY - orbRadius * 0.50f, dotR * 2f, dotR * 2f);
    }

    private void DrawCeramicShading(Graphics g, RectangleF bodyRect, GraphicsPath bodyPath)
    {
        if (bodyRect.Width < 2f || bodyRect.Height < 2f) return;

        Color topShade = _theme.IsLight
            ? Color.FromArgb(72, 255, 255, 255)
            : Color.FromArgb(34, 255, 255, 255);
        Color bottomShade = _theme.IsLight
            ? Color.FromArgb(32, 0x88, 0x8E, 0x9C)
            : Color.FromArgb(46, 0, 0, 0);

        using var brush = new LinearGradientBrush(
            new PointF(bodyRect.X, bodyRect.Top),
            new PointF(bodyRect.X, bodyRect.Bottom),
            topShade,
            bottomShade);
        g.FillPath(brush, bodyPath);
    }

    private void DrawLiquidGlassSpecular(Graphics g, RectangleF bodyRect, GraphicsPath clipPath)
    {
        if (bodyRect.Width < 1f || bodyRect.Height < 1f) return;

        int topAlpha = _theme.IsLight
            ? ClampAlpha((int)Math.Round(155 + _hoverProgress * 40))
            : ClampAlpha((int)Math.Round(60 + _hoverProgress * 26));
        int midAlpha = _theme.IsLight
            ? ClampAlpha((int)Math.Round(36 + _hoverProgress * 16))
            : ClampAlpha((int)Math.Round(14 + _hoverProgress * 10));
        int botAlpha = _theme.IsLight ? 0 : ClampAlpha((int)Math.Round(10 + _hoverProgress * 8));

        using var brush = new LinearGradientBrush(
            new PointF(bodyRect.X, bodyRect.Top),
            new PointF(bodyRect.X, bodyRect.Bottom),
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
            Positions = new[] { 0.0f, 0.42f, 0.58f, 1.0f }
        };

        g.FillPath(brush, clipPath);
    }

    private void DrawLiquidGlassBorder(Graphics g, RectangleF bodyRect, float radius)
    {
        if (bodyRect.Width < 2f || bodyRect.Height < 2f) return;

        // Halo exterior ultrafino oscuro para definir la silueta sobre fondos muy claros
        using (GraphicsPath outerPath = RoundedRectangle(bodyRect, radius))
        using (var outerPen = new Pen(Color.FromArgb(_theme.IsLight ? 32 : 46, 0, 0, 0), 1f) { LineJoin = LineJoin.Round })
        {
            g.DrawPath(outerPen, outerPath);
        }

        // Borde interior luminoso de 1 px (más brillante arriba, suave abajo)
        RectangleF innerRect = RectangleF.Inflate(bodyRect, -0.5f, -0.5f);
        if (innerRect.Width < 1f || innerRect.Height < 1f) return;

        int topAlpha = _theme.IsLight
            ? ClampAlpha((int)Math.Round(220 + _hoverProgress * 28))
            : ClampAlpha((int)Math.Round(126 + _hoverProgress * 54));
        int botAlpha = _theme.IsLight
            ? ClampAlpha((int)Math.Round(52 + _hoverProgress * 20))
            : ClampAlpha((int)Math.Round(28 + _hoverProgress * 22));

        Color topColor = _hoverProgress > 0.01
            ? BlendColor(Color.FromArgb(topAlpha, 255, 255, 255), Color.FromArgb(topAlpha, BrandMint.R, BrandMint.G, BrandMint.B), (float)(_hoverProgress * 0.25))
            : Color.FromArgb(topAlpha, 255, 255, 255);
        Color botColor = Color.FromArgb(botAlpha, 255, 255, 255);

        using var borderBrush = new LinearGradientBrush(
            new PointF(innerRect.X, innerRect.Top),
            new PointF(innerRect.X, innerRect.Bottom),
            topColor,
            botColor);
        using var borderPen = new Pen(borderBrush, Math.Max(1f, _scale)) { LineJoin = LineJoin.Round };
        using GraphicsPath innerPath = RoundedRectangle(innerRect, Math.Max(0.5f, radius - 0.5f));
        g.DrawPath(borderPen, innerPath);
    }

    private void DrawVisor(Graphics g, RectangleF visorRect, float pulseIntensity)
    {
        float visorRadius = visorRect.Height * 0.46f;
        using GraphicsPath visorPath = RoundedRectangle(visorRect, visorRadius);

        // Fondo oscuro profundo tipo cristal OLED (#161922 -> #0B0D12)
        using (var visorBrush = new LinearGradientBrush(
            new PointF(visorRect.X, visorRect.Top),
            new PointF(visorRect.X, visorRect.Bottom),
            VisorTopColor,
            VisorBottomColor))
        {
            g.FillPath(visorBrush, visorPath);
        }

        // Luz ambiental menta muy sutil dentro del visor reflejada por los ojos
        int ambientAlpha = ClampAlpha((int)Math.Round(22 + _hoverProgress * 22 + pulseIntensity * 38));
        using (var ambientBrush = new PathGradientBrush(visorPath)
        {
            CenterPoint = new PointF(
                visorRect.X + visorRect.Width * 0.5f + (float)(_lookX * SFloat(MaxEyeLookDip) * 0.5f),
                visorRect.Y + visorRect.Height * 0.52f),
            CenterColor = Color.FromArgb(ambientAlpha, BrandMint.R, BrandMint.G, BrandMint.B),
            SurroundColors = new[] { Color.FromArgb(0, BrandMint.R, BrandMint.G, BrandMint.B) }
        })
        {
            g.FillPath(ambientBrush, visorPath);
        }

        // Reflejo de cristal diagonal/superior muy sutil dentro del visor
        GraphicsState saved = g.Save();
        try
        {
            g.SetClip(visorPath, CombineMode.Intersect);
            RectangleF sheenRect = new(
                visorRect.X - visorRect.Width * 0.1f,
                visorRect.Y - visorRect.Height * 0.2f,
                visorRect.Width * 1.2f,
                visorRect.Height * 0.72f);
            using var glassSheen = new LinearGradientBrush(
                new PointF(sheenRect.Left, sheenRect.Top),
                new PointF(sheenRect.Left + sheenRect.Width * 0.35f, sheenRect.Bottom),
                Color.FromArgb(34, 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255));
            g.FillRectangle(glassSheen, sheenRect);
        }
        finally
        {
            g.Restore(saved);
        }

        // Bisel interior fino del visor encastrado
        Color bezelTop = _theme.IsLight ? Color.FromArgb(65, 0, 0, 0) : Color.FromArgb(110, 0, 0, 0);
        Color bezelBot = _theme.IsLight ? Color.FromArgb(95, 255, 255, 255) : Color.FromArgb(46, 255, 255, 255);
        using (var bezelBrush = new LinearGradientBrush(
            new PointF(visorRect.X, visorRect.Top),
            new PointF(visorRect.X, visorRect.Bottom),
            bezelTop,
            bezelBot))
        using (var bezelPen = new Pen(bezelBrush, Math.Max(1f, _scale)) { LineJoin = LineJoin.Round })
        {
            g.DrawPath(bezelPen, visorPath);
        }
    }

    private void DrawEyes(Graphics g, RectangleF visorRect, float pulseIntensity)
    {
        float spacing = visorRect.Width * 0.345f;
        float lookPx = (float)(Math.Clamp(_lookX, -1.0, 1.0) * SFloat(MaxEyeLookDip));
        float cy = visorRect.Y + visorRect.Height * 0.52f;
        float leftX = visorRect.X + visorRect.Width * 0.5f - spacing * 0.5f + lookPx;
        float rightX = visorRect.X + visorRect.Width * 0.5f + spacing * 0.5f + lookPx;

        // Durante el pulso Siri: guiño / destello alegre súper luminoso
        if (pulseIntensity > 0.05f)
        {
            DrawSiriWinkEyes(g, leftX, rightX, cy, pulseIntensity);
            return;
        }

        float hover = (float)Math.Clamp(_hoverProgress, 0.0, 1.0);

        // Transición fluida entre ojos ovalados luminosos (reposo) y arcos sonrientes felices (hover)
        float ovalAlpha = Math.Clamp(1.0f - hover * 1.45f, 0f, 1f);
        float arcAlpha = Math.Clamp((hover - 0.15f) / 0.85f, 0f, 1f);

        if (ovalAlpha > 0.01f)
        {
            float squash = 1.0f - hover * 0.35f;
            float eyeW = SFloat(6.2f) * (1.0f + hover * 0.10f);
            float eyeH = SFloat(9.8f) * squash;
            float liftY = cy - hover * SFloat(0.9f);
            DrawGlowingOvalEye(g, leftX, liftY, eyeW, eyeH, ovalAlpha);
            DrawGlowingOvalEye(g, rightX, liftY, eyeW, eyeH, ovalAlpha);
        }

        if (arcAlpha > 0.01f)
        {
            float arcW = SFloat(7.6f) * (0.92f + 0.08f * arcAlpha);
            float arcH = SFloat(4.2f) * (0.75f + 0.25f * arcAlpha);
            DrawGlowingHappyEye(g, leftX, cy + SFloat(0.2f), arcW, arcH, arcAlpha, boost: 0.25f * hover);
            DrawGlowingHappyEye(g, rightX, cy + SFloat(0.2f), arcW, arcH, arcAlpha, boost: 0.25f * hover);
        }
    }

    private void DrawGlowingOvalEye(Graphics g, float cx, float cy, float w, float h, float visibility)
    {
        // Bloom suave menta alrededor del ojo
        float glowW = w * 2.15f;
        float glowH = h * 1.85f;
        RectangleF glowRect = new(cx - glowW / 2f, cy - glowH / 2f, glowW, glowH);
        using (var glowPath = new GraphicsPath())
        {
            glowPath.AddEllipse(glowRect);
            using var glowBrush = new PathGradientBrush(glowPath)
            {
                CenterColor = Color.FromArgb(ClampAlpha((int)Math.Round(115 * visibility)), BrandMint.R, BrandMint.G, BrandMint.B),
                SurroundColors = new[] { Color.FromArgb(0, BrandMint.R, BrandMint.G, BrandMint.B) }
            };
            g.FillEllipse(glowBrush, glowRect);
        }

        // Cuerpo principal del ojo en gradiente menta luminoso
        RectangleF eyeRect = new(cx - w / 2f, cy - h / 2f, w, h);
        using (GraphicsPath eyePath = RoundedRectangle(eyeRect, Math.Min(w, h) * 0.48f))
        using (var eyeBrush = new LinearGradientBrush(
            new PointF(eyeRect.X, eyeRect.Top),
            new PointF(eyeRect.X, eyeRect.Bottom),
            Color.FromArgb(ClampAlpha((int)Math.Round(255 * visibility)), BrandMintBright.R, BrandMintBright.G, BrandMintBright.B),
            Color.FromArgb(ClampAlpha((int)Math.Round(255 * visibility)), BrandMintDeep.R, BrandMintDeep.G, BrandMintDeep.B)))
        {
            eyeBrush.InterpolationColors = new ColorBlend
            {
                Colors = new[]
                {
                    Color.FromArgb(ClampAlpha((int)Math.Round(255 * visibility)), BrandMintBright.R, BrandMintBright.G, BrandMintBright.B),
                    Color.FromArgb(ClampAlpha((int)Math.Round(255 * visibility)), BrandMint.R, BrandMint.G, BrandMint.B),
                    Color.FromArgb(ClampAlpha((int)Math.Round(255 * visibility)), BrandMintDeep.R, BrandMintDeep.G, BrandMintDeep.B)
                },
                Positions = new[] { 0.0f, 0.55f, 1.0f }
            };
            g.FillPath(eyeBrush, eyePath);
        }

        // Micro-destello especular blanco (da vida instantánea al ojo)
        float glintW = w * 0.34f;
        float glintH = h * 0.25f;
        using var glintBrush = new SolidBrush(Color.FromArgb(ClampAlpha((int)Math.Round(225 * visibility)), 255, 255, 255));
        g.FillEllipse(glintBrush, cx - w * 0.26f, cy - h * 0.32f, glintW, glintH);
    }

    private void DrawGlowingHappyEye(Graphics g, float cx, float cy, float arcW, float arcH, float visibility, float boost)
    {
        // Bloom exterior suave menta
        float bloomWidth = SFloat(6.2f) + SFloat(1.6f) * boost;
        using (var outerGlow = new Pen(
            Color.FromArgb(ClampAlpha((int)Math.Round((72 + 48 * boost) * visibility)), BrandMint.R, BrandMint.G, BrandMint.B),
            bloomWidth)
        { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            DrawHappyArc(g, outerGlow, cx, cy, arcW, arcH);
        }

        // Trazo principal en menta luminosa
        using (var midPen = new Pen(
            Color.FromArgb(ClampAlpha((int)Math.Round(255 * visibility)), BrandMint.R, BrandMint.G, BrandMint.B),
            SFloat(3.0f))
        { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            DrawHappyArc(g, midPen, cx, cy, arcW, arcH);
        }

        // Núcleo interior brillante blanco-menta
        using (var corePen = new Pen(
            Color.FromArgb(ClampAlpha((int)Math.Round((215 + 40 * boost) * visibility)), BrandMintBright.R, BrandMintBright.G, BrandMintBright.B),
            SFloat(1.35f))
        { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            DrawHappyArc(g, corePen, cx, cy - SFloat(0.25f), arcW * 0.88f, arcH * 0.88f);
        }
    }

    private void DrawSiriWinkEyes(Graphics g, float leftX, float rightX, float cy, float pulseIntensity)
    {
        // Ojo izquierdo: arco feliz súper luminoso
        DrawGlowingHappyEye(g, leftX, cy + SFloat(0.2f), SFloat(8.0f), SFloat(4.5f), visibility: 1.0f, boost: 1.0f);

        // Ojo derecho: guiño alegre simpático con destello blanco/menta
        float winkW = SFloat(7.8f);
        float winkH = SFloat(1.6f) * (1.0f - 0.55f * pulseIntensity);

        using (var glowPen = new Pen(
            Color.FromArgb(ClampAlpha((int)Math.Round(135 * pulseIntensity + 40)), BrandMint.R, BrandMint.G, BrandMint.B),
            SFloat(6.8f))
        { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            DrawWinkArc(g, glowPen, rightX, cy + SFloat(0.6f), winkW, winkH);
        }

        using (var mainPen = new Pen(BrandMintBright, SFloat(2.9f))
        { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            DrawWinkArc(g, mainPen, rightX, cy + SFloat(0.6f), winkW, winkH);
        }

        using (var corePen = new Pen(Color.FromArgb(245, 255, 255, 255), SFloat(1.25f))
        { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            DrawWinkArc(g, corePen, rightX, cy + SFloat(0.5f), winkW * 0.84f, winkH * 0.84f);
        }
    }

    private static void DrawHappyArc(Graphics g, Pen pen, float cx, float cy, float w, float h)
    {
        float halfW = w * 0.5f;
        var p0 = new PointF(cx - halfW, cy + h * 0.35f);
        var c1 = new PointF(cx - halfW * 0.45f, cy - h * 0.78f);
        var c2 = new PointF(cx + halfW * 0.45f, cy - h * 0.78f);
        var p3 = new PointF(cx + halfW, cy + h * 0.35f);
        g.DrawBezier(pen, p0, c1, c2, p3);
    }

    private static void DrawWinkArc(Graphics g, Pen pen, float cx, float cy, float w, float h)
    {
        float halfW = w * 0.5f;
        var p0 = new PointF(cx - halfW, cy + h * 0.2f);
        var c1 = new PointF(cx - halfW * 0.35f, cy - h * 0.6f);
        var c2 = new PointF(cx + halfW * 0.35f, cy - h * 0.6f);
        var p3 = new PointF(cx + halfW, cy + h * 0.2f);
        g.DrawBezier(pen, p0, c1, c2, p3);
    }

    private static void FillRoundedEye(Graphics g, Brush brush, float cx, float cy, float w, float h)
    {
        RectangleF r = new(cx - w / 2f, cy - h / 2f, w, h);
        using GraphicsPath p = RoundedRectangle(r, Math.Min(w, h) * 0.48f);
        g.FillPath(brush, p);
    }

    private void DrawSiriOuterGlow(Graphics g, RectangleF bodyRect, float radius, float progress, float intensity)
    {
        float[] widths = { 9.5f * _scale, 5.8f * _scale, 2.8f * _scale };
        int[] alphas = { 34, 68, 128 };

        RectangleF gradRect = RectangleF.Inflate(bodyRect, 11f * _scale, 11f * _scale);
        if (gradRect.Width < 2f || gradRect.Height < 2f) return;

        float angle = -18f + progress * 320f;
        for (int i = 0; i < widths.Length; i++)
        {
            int layerAlpha = ClampAlpha((int)Math.Round(alphas[i] * intensity));
            if (layerAlpha <= 0) continue;

            using LinearGradientBrush brush = CreateSiriGradient(gradRect, angle, layerAlpha);
            using var pen = new Pen(brush, widths[i]) { LineJoin = LineJoin.Round };
            RectangleF expand = RectangleF.Inflate(bodyRect, widths[i] * 0.22f, widths[i] * 0.22f);
            using GraphicsPath glowPath = RoundedRectangle(expand, radius + widths[i] * 0.22f);
            g.DrawPath(pen, glowPath);
        }
    }

    private void DrawSiriInnerSheen(Graphics g, RectangleF bodyRect, GraphicsPath clipPath, float progress, float intensity)
    {
        if (bodyRect.Width < 2f || bodyRect.Height < 2f) return;

        float center = Math.Clamp(0.15f + progress * 0.70f, 0.1f, 0.9f);
        float left = Math.Max(0.0f, center - 0.28f);
        float right = Math.Min(1.0f, center + 0.28f);
        int peakAlpha = ClampAlpha((int)Math.Round((_theme.IsLight ? 120 : 94) * intensity));
        int mintAlpha = ClampAlpha((int)Math.Round(60 * intensity));

        using var sheen = new LinearGradientBrush(
            new PointF(bodyRect.Left, bodyRect.Top),
            new PointF(bodyRect.Right, bodyRect.Bottom),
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

    private void DrawSiriBorder(Graphics g, RectangleF bodyRect, float radius, float progress, float intensity)
    {
        if (bodyRect.Width < 2f || bodyRect.Height < 2f) return;

        int alpha = ClampAlpha((int)Math.Round(240 * intensity));
        if (alpha <= 0) return;

        float angle = -18f + progress * 320f;
        using LinearGradientBrush brush = CreateSiriGradient(bodyRect, angle, alpha);
        using var pen = new Pen(brush, Math.Max(1.7f, 1.85f * _scale)) { LineJoin = LineJoin.Round };
        using GraphicsPath borderPath = RoundedRectangle(bodyRect, radius);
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

    protected override void WndProc(ref Message m)
    {
        if (!ReactionsEnabled)
        {
            base.WndProc(ref m);
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_EDGE)
        {
            try
            {
                int x = m.WParam.ToInt32();
                int y = m.LParam.ToInt32();
                ShowAt(MonitorHelper.ForPoint(new Point(x, y)), x);
            }
            catch (Exception ex)
            {
                Services.DebugLog.Write("EdgeTab error: " + ex);
            }
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_LEAVE)
        {
            if (Visible && !_siriPulsing)
            {
                SetHover(false);
                SetLookTarget(0.0);
                _hideTimer.Stop();
                _leaveTimer.Stop();
                _leaveTimer.Start();
            }
            return;
        }

        if (m.Msg == (int)Win32.WM_APP_CLICK)
        {
            if (!_siriPulsing)
            {
                SetHover(false);
                Clicked?.Invoke();
            }
            return;
        }

        base.WndProc(ref m);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!ReactionsEnabled || _siriPulsing || !Visible) return;
        SetLookTargetFromScreenX(PointToScreen(e.Location).X);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!ReactionsEnabled || _siriPulsing) return;

        RectangleF localHit = RectangleF.Inflate(MascotBodyRect(ClientSize, 0f), S(4), S(4));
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
        if (!Visible || _siriPulsing) return;
        _hideTimer.Stop();
        _leaveTimer.Stop();
        SetHover(false);
        SetLookTarget(0.0);

        if (!AnimationsEnabled || _theme.IsHighContrast)
        {
            ResetAnimationState();
            HideNow();
            return;
        }

        StartPeek(from: _peekProgress, to: 0.0, Motion.PanelCloseMs);
        FadeOut(durationMs: Motion.PanelCloseMs);
    }

    private void ResetAnimationState()
    {
        _hideTimer.Stop();
        _leaveTimer.Stop();
        _hoverProgress = 0.0;
        _hoverTarget = 0.0;
        _hoverAnimating = false;
        _peekProgress = 1.0;
        _peekTarget = 1.0;
        _peekAnimating = false;
        _lookX = 0.0;
        _lookTargetX = 0.0;
        _lookAnimating = false;
        _siriPulsing = false;
        _siriPulseProgress = 0.0;
    }

    private void StartPeek(double from, double to, int durationMs)
    {
        _peekFrom = Math.Clamp(from, 0.0, 1.0);
        _peekTarget = Math.Clamp(to, 0.0, 1.0);
        _peekDurationMs = Math.Max(1, durationMs);
        _peekStartMs = Environment.TickCount64;
        _peekAnimating = Math.Abs(_peekTarget - _peekFrom) > 0.001;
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

    private void SetLookTargetFromScreenX(int cursorScreenX)
    {
        float centerX = Left + Width / 2f;
        float span = Math.Max(1f, SFloat(EyeLookSpanDip));
        double target = Math.Clamp((cursorScreenX - centerX) / span, -1.0, 1.0);
        SetLookTarget(target);
    }

    private void SetLookTarget(double normalizedX)
    {
        double target = Math.Clamp(normalizedX, -1.0, 1.0);
        if (Math.Abs(target - _lookTargetX) < 0.01) return;

        _lookTargetX = target;
        if (!AnimationsEnabled)
        {
            _lookX = target;
            _lookAnimating = false;
            if (Visible) Redraw();
            return;
        }

        _lookAnimating = true;
        RequestAnimation();
    }

    protected override bool OnAnimationFrame(double deltaMs)
    {
        bool animating = false;
        bool needsRender = false;
        long now = Environment.TickCount64;

        if (_peekAnimating)
        {
            double t = Math.Clamp((now - _peekStartMs) / (double)_peekDurationMs, 0.0, 1.0);
            double eased = Motion.EaseStandard(t);
            _peekProgress = _peekFrom + (_peekTarget - _peekFrom) * eased;
            needsRender = true;

            if (t >= 1.0)
            {
                _peekProgress = _peekTarget;
                _peekAnimating = false;
            }
            else
            {
                animating = true;
            }
        }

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
                animating = true;
            }
        }

        if (_lookAnimating)
        {
            double factor = 1.0 - Math.Exp(-Math.Max(1.0, deltaMs) / 55.0);
            _lookX += (_lookTargetX - _lookX) * factor;
            needsRender = true;

            if (Math.Abs(_lookTargetX - _lookX) < 0.008)
            {
                _lookX = _lookTargetX;
                _lookAnimating = false;
            }
            else
            {
                animating = true;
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

            animating = true;
        }

        if (needsRender && Visible) RenderFrame();
        return animating;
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

    private RectangleF MascotBodyRect(Size size, float offsetY)
    {
        float padX = S(PadXDip);
        float padTop = S(PadTopDip);
        float padBottom = S(PadBottomDip);
        float w = Math.Max(8f, size.Width - padX * 2f);
        float h = Math.Max(8f, size.Height - padTop - padBottom);
        return new RectangleF(padX, padTop + offsetY, w, h);
    }

    private static RectangleF VisorRect(RectangleF bodyRect)
    {
        float mx = bodyRect.Width * 0.135f;
        float mt = bodyRect.Height * 0.19f;
        float mb = bodyRect.Height * 0.175f;
        return new RectangleF(
            bodyRect.X + mx,
            bodyRect.Y + mt,
            Math.Max(4f, bodyRect.Width - mx * 2f),
            Math.Max(4f, bodyRect.Height - mt - mb));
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
