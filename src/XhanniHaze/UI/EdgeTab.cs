using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using XhanniHaze.Native;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze.UI;

/// <summary>Burbuja translúcida centrada en el borde superior del monitor.</summary>
internal sealed class EdgeTab : LayeredForm
{
    private const int LeaveGraceMs = 120;

    private readonly Timer _hideTimer = new();
    private readonly Timer _leaveTimer = new() { Interval = LeaveGraceMs };
    private ThemePalette _theme = ThemeService.ReadFromSystem();
    private float _opacity = 0.72f;
    private double _hoverProgress;
    private double _hoverFrom;
    private double _hoverTarget;
    private long _hoverStartMs;
    private bool _hoverAnimating;

    public event Action? Clicked;

    /// <summary>False mientras la aplicación está suspendida.</summary>
    public bool ReactionsEnabled { get; set; } = true;

    public EdgeTab()
    {
        AccessibleName = "Abrir panel de Xhanni Haze";
        AccessibleRole = AccessibleRole.PushButton;
        _hideTimer.Tick += (_, _) => BeginFadeOut();
        _leaveTimer.Tick += (_, _) => BeginFadeOut();
        Width = 160;
        Height = 16;
        AnimationsEnabled = _theme.AnimationsEnabled;
    }

    public void ApplyTheme(ThemePalette theme)
    {
        _theme = theme;
        AnimationsEnabled = theme.AnimationsEnabled;
        if (Visible) Redraw();
    }

    public void Configure(int tabWidth, int tabHeight, double opacity, int hideAfterMs)
    {
        _opacity = (float)Math.Clamp(opacity, 0.08, 1.0);
        _hideTimer.Interval = Math.Clamp(hideAfterMs, 300, 60000);
        if (Width != tabWidth || Height != tabHeight)
        {
            Width = tabWidth;
            Height = tabHeight;
            ReleaseBuffer();
        }
        if (Visible) Redraw();
    }

    /// <summary>Se coloca fija en el centro del monitor, sin seguir la X del cursor.</summary>
    public void ShowAt(RECT monitor)
    {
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

    /// <summary>Oculta la burbuja; en suspensión se hace sin animación.</summary>
    public void HideTab(bool immediate = false)
    {
        _hideTimer.Stop();
        _leaveTimer.Stop();
        _hoverProgress = 0;
        _hoverTarget = 0;
        _hoverAnimating = false;
        if (immediate) HideNow();
        else FadeOut(durationMs: Motion.PanelCloseMs);
    }

    protected override void Draw(Graphics g, Size size)
    {
        // Radio = mitad de la altura: burbuja tipo cápsula con el mismo borde limpio.
        float radius = size.Height / 2f;
        RectangleF rect = new(0.5f, 0.5f, size.Width - 1f, size.Height - 1f);
        using GraphicsPath path = RoundedRectangle(rect, radius);

        if (_theme.IsHighContrast)
        {
            using var bg = new SolidBrush(_theme.BackgroundOpaque);
            using var border = RoundedBorderPen(_hoverProgress > 0.5 ? _theme.Accent : _theme.Border, 1.5f);
            g.FillPath(bg, path);
            g.DrawPath(border, path);
        }
        else if (_theme.UseBlur)
        {
            // Acrílico suave con tinte del tema al 72 %
            DrawGlass(g, size, radius, _theme.BackgroundOpaque, 235, _theme.Background.A);
            int overlayAlpha = ClampAlpha((int)Math.Round(_theme.Background.A * Math.Clamp(_opacity / 0.72f, 0.55f, 1.0f)));
            using var fill = new SolidBrush(Color.FromArgb(overlayAlpha, _theme.BackgroundOpaque));
            g.FillPath(fill, path);

            Color borderColor = _hoverProgress > 0.01
                ? BlendColor(_theme.Border, _theme.Accent, (float)(_hoverProgress * 0.45))
                : _theme.Border;
            using var border = RoundedBorderPen(borderColor, 1f);
            g.DrawPath(border, path);
        }
        else
        {
            // Sin transparencia: fondo sólido sin desenfoque
            using var fill = new SolidBrush(_theme.BackgroundOpaque);
            using var border = RoundedBorderPen(_theme.Border, 1f);
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        DrawMark(g, size);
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
            if (Visible)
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
            SetHover(false);
            Clicked?.Invoke();
            return;
        }

        base.WndProc(ref m);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (ReactionsEnabled)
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
        if (!Visible) return;
        _hideTimer.Stop();
        _leaveTimer.Stop();
        SetHover(false);
        FadeOut(durationMs: Motion.PanelCloseMs);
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
        if (!_hoverAnimating) return false;

        double t = Math.Clamp((Environment.TickCount64 - _hoverStartMs) / (double)Motion.LogoHoverMs, 0.0, 1.0);
        double eased = Motion.EaseStandard(t);
        _hoverProgress = _hoverFrom + (_hoverTarget - _hoverFrom) * eased;

        if (Visible) RenderFrame();

        if (t >= 1.0)
        {
            _hoverProgress = _hoverTarget;
            _hoverAnimating = false;
            return false;
        }

        return true;
    }

    private void DrawMark(Graphics g, Size size)
    {
        Color markColor = _theme.IsHighContrast
            ? _theme.TextPrimary
            : BlendColor(_theme.TextSecondary, _theme.TextPrimary, (float)_hoverProgress);

        using Pen mark = new(markColor, Math.Max(1.25f, size.Height / 12f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        float cy = size.Height / 2f;
        float half = Math.Min(14f, size.Width / 5f);
        g.DrawLine(mark, size.Width / 2f - half, cy, size.Width / 2f + half, cy);
    }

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
