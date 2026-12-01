using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using XhanniHaze.Native;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze.UI;

/// <summary>
/// Burbuja discreta de bienvenida estilo Liquid Glass mostrada una sola vez debajo de la barra
/// superior. No roba el foco (WS_EX_NOACTIVATE) y destruye su ventana y único temporizador al cerrarse.
/// </summary>
internal sealed class FirstRunCallout : LayeredForm
{
    public const int DefaultAutoCloseMs = 5500;

    private const int ShadowPadXDip = 14;
    private const int ShadowPadTopDip = 8;
    private const int ShadowPadBottomDip = 18;
    private const int InnerPadXDip = 14;
    private const int InnerPadYDip = 10;
    private const int LogoSizeDip = 18;
    private const int LogoTextGapDip = 10;
    private const int CalloutRadiusDip = 14;
    private const int MaxTextWidthDip = 440;

    private readonly Timer _autoCloseTimer = new() { Interval = DefaultAutoCloseMs };
    private ThemePalette _theme = ThemeService.ReadFromSystem();
    private float _scale = 1f;
    private string _message = string.Empty;
    private RectangleF _cardRect;
    private bool _closing;

    public event Action? DismissRequested;

    public FirstRunCallout()
    {
        AccessibleRole = AccessibleRole.ToolTip;
        Cursor = Cursors.Hand;
        AnimationsEnabled = _theme.AnimationsEnabled;
        _autoCloseTimer.Tick += OnAutoCloseTick;
    }

    public void ApplyTheme(ThemePalette theme)
    {
        _theme = theme;
        AnimationsEnabled = theme.AnimationsEnabled;
        if (Visible && !_closing) Redraw();
    }

    public void ShowNearTopBar(RECT monitor, int topBarBottomOffsetPx, string message, ThemePalette theme, float scale, int autoCloseMs = DefaultAutoCloseMs)
    {
        if (IsDisposed) return;

        _closing = false;
        _theme = theme;
        _scale = float.IsFinite(scale) ? Math.Clamp(scale, 0.75f, 3f) : 1f;
        _message = message ?? string.Empty;
        AccessibleName = _message;
        AnimationsEnabled = theme.AnimationsEnabled;

        MeasureWindowLayout(monitor);

        int monitorWidth = Math.Max(Width, monitor.Right - monitor.Left);
        int left = monitor.Left + (monitorWidth - Width) / 2;
        int top = monitor.Top + Math.Max(0, topBarBottomOffsetPx) + S(4) - S(ShadowPadTopDip);

        SetBoundsNoActivate(left, top, Width, Height);
        if (_theme.UseBlur) CaptureBackdrop(Bounds);
        RenderFrame();
        ShowWithFade(Motion.PanelOpenMs);

        _autoCloseTimer.Stop();
        _autoCloseTimer.Interval = Math.Clamp(autoCloseMs, 500, 30000);
        _autoCloseTimer.Start();
    }

    public void StopAutoCloseTimer() => _autoCloseTimer.Stop();

    internal Bitmap RenderPreview(ThemePalette theme, string message, float scale = 1f)
    {
        _theme = theme;
        _scale = Math.Clamp(scale, 0.75f, 3f);
        _message = message ?? string.Empty;
        AccessibleName = _message;
        AnimationsEnabled = theme.AnimationsEnabled;

        RECT fakeMonitor = new() { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };
        MeasureWindowLayout(fakeMonitor);

        var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            ConfigureGraphics(g);
            g.Clear(Color.Transparent);
            DrawCore(g, new Size(Width, Height), allowBackdrop: false);
        }
        return bmp;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Win32.WM_MOUSEACTIVATE)
        {
            m.Result = new IntPtr(Win32.MA_NOACTIVATE);
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        RequestImmediateClose();
    }

    protected override void Draw(Graphics g, Size size)
        => DrawCore(g, size, allowBackdrop: true);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _autoCloseTimer.Stop();
            _autoCloseTimer.Tick -= OnAutoCloseTick;
            _autoCloseTimer.Dispose();
        }
        base.Dispose(disposing);
    }

    private void OnAutoCloseTick(object? sender, EventArgs e)
    {
        _autoCloseTimer.Stop();
        if (_closing || IsDisposed) return;
        _closing = true;

        if (!AnimationsEnabled || !Visible)
        {
            HideNow();
            DismissRequested?.Invoke();
            return;
        }

        FadeOut(onHidden: () => DismissRequested?.Invoke(), durationMs: Motion.PanelCloseMs);
    }

    private void RequestImmediateClose()
    {
        if (_closing || IsDisposed) return;
        _closing = true;
        _autoCloseTimer.Stop();
        HideNow();

        if (IsHandleCreated && !IsDisposed)
            BeginInvoke(new Action(() => DismissRequested?.Invoke()));
        else
            DismissRequested?.Invoke();
    }

    private void MeasureWindowLayout(RECT monitor)
    {
        int padX = S(ShadowPadXDip);
        int padTop = S(ShadowPadTopDip);
        int padBottom = S(ShadowPadBottomDip);
        int innerX = S(InnerPadXDip);
        int innerY = S(InnerPadYDip);
        int logoPx = S(LogoSizeDip);
        int gapPx = S(LogoTextGapDip);

        int monitorAvailable = Math.Max(S(240), (monitor.Right - monitor.Left) - S(32));
        int maxTextWidth = Math.Min(S(MaxTextWidthDip), Math.Max(S(160), monitorAvailable - padX * 2 - innerX * 2 - logoPx - gapPx));

        SizeF textSize;
        using (Bitmap scratch = new(1, 1, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(scratch))
        using (Font font = ThemeService.CreateFont(SFloat(12.5f)))
        using (var fmt = CreateTextFormat())
        {
            ConfigureGraphics(g);
            textSize = g.MeasureString(_message, font, maxTextWidth, fmt);
        }

        int textW = Math.Max(S(120), (int)Math.Ceiling(textSize.Width) + S(4));
        int textH = Math.Max(logoPx, (int)Math.Ceiling(textSize.Height) + S(2));

        int cardW = innerX * 2 + logoPx + gapPx + textW;
        int cardH = innerY * 2 + textH;

        int winW = cardW + padX * 2;
        int winH = cardH + padTop + padBottom;
        _cardRect = new RectangleF(padX, padTop, cardW, cardH);

        if (Size != new Size(winW, winH))
        {
            Size = new Size(winW, winH);
            ReleaseBuffer();
        }
    }

    private void DrawCore(Graphics g, Size size, bool allowBackdrop)
    {
        RectangleF card = _cardRect.Width > 0 ? _cardRect : new RectangleF(S(ShadowPadXDip), S(ShadowPadTopDip),
            Math.Max(1, size.Width - S(ShadowPadXDip) * 2),
            Math.Max(1, size.Height - S(ShadowPadTopDip) - S(ShadowPadBottomDip)));

        float radius = S(CalloutRadiusDip);
        using GraphicsPath cardPath = RoundedRectangle(card, radius);

        if (_theme.IsHighContrast)
        {
            using var hcFill = new SolidBrush(_theme.BackgroundOpaque);
            using var hcBorder = RoundedBorderPen(_theme.Border, Math.Max(1.5f, 1.5f * _scale));
            g.FillPath(hcFill, cardPath);
            g.DrawPath(hcBorder, cardPath);
            DrawContent(g, card);
            return;
        }

        DrawSoftShadow(g, card, radius, _theme.ShadowColor, _scale);

        if (_theme.UseBlur)
        {
            if (allowBackdrop)
            {
                DrawGlass(g, card, radius, _theme.BackgroundOpaque, 240, _theme.Background.A);
            }
            else
            {
                int previewAlpha = _theme.IsLight ? 215 : 205;
                using var previewFill = new SolidBrush(Color.FromArgb(previewAlpha, _theme.BackgroundOpaque));
                g.FillPath(previewFill, cardPath);
            }

            using (var tintFill = new SolidBrush(Color.FromArgb(allowBackdrop ? _theme.Background.A : 120, _theme.BackgroundOpaque)))
                g.FillPath(tintFill, cardPath);

            // Sutil reflejo especular superior Liquid Glass
            int specAlpha = _theme.IsLight ? 110 : 40;
            using (var spec = new LinearGradientBrush(
                       new PointF(card.X, card.Top),
                       new PointF(card.X, card.Bottom),
                       Color.FromArgb(specAlpha, 255, 255, 255),
                       Color.FromArgb(0, 255, 255, 255)))
            {
                g.FillPath(spec, cardPath);
            }

            RectangleF inner = RectangleF.Inflate(card, -0.5f, -0.5f);
            if (inner.Width > 2f && inner.Height > 2f)
            {
                using var borderBrush = new LinearGradientBrush(
                    new PointF(inner.X, inner.Top),
                    new PointF(inner.X, inner.Bottom),
                    Color.FromArgb(_theme.IsLight ? 190 : 90, 255, 255, 255),
                    Color.FromArgb(_theme.IsLight ? 36 : 22, 255, 255, 255));
                using var borderPen = new Pen(borderBrush, 1f) { LineJoin = LineJoin.Round };
                using GraphicsPath innerPath = RoundedRectangle(inner, Math.Max(1f, radius - 0.5f));
                g.DrawPath(borderPen, innerPath);
            }

            using (var outerPen = RoundedBorderPen(_theme.Border, 1f))
                g.DrawPath(outerPen, cardPath);
        }
        else
        {
            using var solidFill = new SolidBrush(_theme.BackgroundOpaque);
            using var borderPen = RoundedBorderPen(_theme.Border, 1f);
            g.FillPath(solidFill, cardPath);
            g.DrawPath(borderPen, cardPath);
        }

        DrawContent(g, card);
    }

    private void DrawContent(Graphics g, RectangleF card)
    {
        int innerX = S(InnerPadXDip);
        int logoPx = S(LogoSizeDip);
        int gapPx = S(LogoTextGapDip);

        RectangleF logoRect = new(
            card.X + innerX,
            card.Y + (card.Height - logoPx) / 2f,
            logoPx,
            logoPx);
        DrawMiniBrandLogo(g, logoRect);

        float textLeft = logoRect.Right + gapPx;
        RectangleF textRect = new(
            textLeft,
            card.Y + S(2),
            Math.Max(1f, card.Right - innerX - textLeft),
            Math.Max(1f, card.Height - S(4)));

        using Font font = ThemeService.CreateFont(SFloat(12.5f));
        using var textBrush = new SolidBrush(_theme.TextPrimary);
        using var fmt = CreateTextFormat();
        g.DrawString(_message, font, textBrush, textRect, fmt);
    }

    private void DrawMiniBrandLogo(Graphics g, RectangleF dst)
    {
        float k = dst.Width / 352f;
        PointF P(float x, float y) => new(dst.X + (x - 80f) * k, dst.Y + (y - 80f) * k);

        Color mint = _theme.IsHighContrast
            ? _theme.Accent
            : _theme.IsLight
                ? Color.FromArgb(0x1F, 0x9D, 0x74)
                : Color.FromArgb(0x8F, 0xE3, 0xC3);

        Color ringColor = _theme.IsHighContrast
            ? _theme.TextPrimary
            : Color.FromArgb(_theme.IsLight ? 155 : 145, mint);

        float r = 165f * k;
        PointF c = P(256f, 256f);
        using (var ring = new Pen(ringColor, Math.Max(1f, 1.05f * _scale)))
            g.DrawEllipse(ring, c.X - r, c.Y - r, r * 2f, r * 2f);

        using (var xPen = new Pen(_theme.TextPrimary, Math.Max(1.7f * _scale, 46.2f * k))
               { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawLine(xPen, P(183.4f, 183.4f), P(328.6f, 328.6f));
            g.DrawLine(xPen, P(328.6f, 183.4f), P(183.4f, 328.6f));
        }

        float dr = Math.Max(1.4f * _scale, 24.75f * k);
        PointF d = P(372.6726f, 139.3274f);
        using (var dot = new SolidBrush(mint))
            g.FillEllipse(dot, d.X - dr, d.Y - dr, dr * 2f, dr * 2f);
    }

    private static StringFormat CreateTextFormat() => new()
    {
        Alignment = StringAlignment.Near,
        LineAlignment = StringAlignment.Center,
        Trimming = StringTrimming.EllipsisCharacter
    };

    private int S(int dip) => (int)Math.Round(dip * _scale);
    private float SFloat(float dip) => dip * _scale;
}
