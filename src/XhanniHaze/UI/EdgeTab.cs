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
    private const float GlowPerMs = 0.01125f; // antes: 0.18 por frame de 16 ms

    private readonly Timer _hideTimer = new();
    private readonly Timer _leaveTimer = new() { Interval = LeaveGraceMs };
    private float _opacity = 0.42f;
    private float _glow;
    private float _glowTarget;

    public event Action? Clicked;

    /// <summary>False mientras la aplicación está suspendida.</summary>
    public bool ReactionsEnabled { get; set; } = true;

    public EdgeTab()
    {
        _hideTimer.Tick += (_, _) => BeginFadeOut();
        _leaveTimer.Tick += (_, _) => BeginFadeOut();
        Width = 160;
        Height = 16;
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
            CaptureBackdrop(Bounds);
            RenderFrame();
            ShowWithFade();
        }
        else if (reposition)
        {
            HideNow();
            CaptureBackdrop(Bounds);
            RenderFrame();
            ShowWithFade();
        }
        else
        {
            FadeIn();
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
        _glow = 0;
        _glowTarget = 0;
        if (immediate) HideNow();
        else FadeOut();
    }

    protected override void Draw(Graphics g, Size size)
    {
        // Radio = mitad de la altura: burbuja tipo cápsula con el mismo borde limpio.
        float radius = size.Height / 2f;
        using GraphicsPath path = RoundedRectangle(
            new RectangleF(0.5f, 0.5f, size.Width - 1f, size.Height - 1f), radius);

        // Tinte casi neutro: el cristal sigue siendo frío pero ya no se lee azulado.
        DrawGlass(g, size, radius, Color.FromArgb(140, 158, 176), 70, 10);

        int baseAlpha = (int)(_opacity * 255);
        int fillAlpha = (int)(baseAlpha * 0.70f);
        using LinearGradientBrush background = new(
            new RectangleF(0, 0, size.Width, size.Height),
            Color.FromArgb(fillAlpha, 24, 27, 32),
            Color.FromArgb(fillAlpha, 11, 13, 16),
            90f);
        g.FillPath(background, path);

        DrawGlow(g, path, baseAlpha);
        DrawMark(g, size, baseAlpha);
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
        FadeOut();
    }

    private void SetHover(bool hovering)
    {
        float target = !ReactionsEnabled || !hovering ? 0f : 1f;
        if (Math.Abs(target - _glowTarget) < 0.001f) return;

        _glowTarget = target;
        RequestAnimation();
    }

    protected override bool OnAnimationFrame(double deltaMs)
    {
        if (Math.Abs(_glow - _glowTarget) < 0.001f) return false;

        float step = (float)Math.Min(deltaMs, 100.0) * GlowPerMs;
        if (_glow < _glowTarget)
            _glow = Math.Min(_glowTarget, _glow + step);
        else
            _glow = Math.Max(_glowTarget, _glow - step);

        if (Visible) RenderFrame();

        return Math.Abs(_glow - _glowTarget) >= 0.001f;
    }

    private void DrawGlow(Graphics g, GraphicsPath path, int baseAlpha)
    {
        float boost = 0.70f + _glow * 0.75f;
        int outer = ClampAlpha((int)(8 * boost));
        int middle = ClampAlpha((int)(16 * boost));
        int inner = ClampAlpha((int)(Math.Max(24, baseAlpha * 0.18f) * boost));

        using Pen outerPen = RoundedBorderPen(Color.FromArgb(outer, 140, 165, 190), 5f);
        using Pen middlePen = RoundedBorderPen(Color.FromArgb(middle, 150, 175, 200), 3f);
        using Pen innerPen = RoundedBorderPen(Color.FromArgb(inner, 175, 195, 215), 1f);

        g.DrawPath(outerPen, path);
        g.DrawPath(middlePen, path);
        g.DrawPath(innerPen, path);
    }

    private void DrawMark(Graphics g, Size size, int baseAlpha)
    {
        int markAlpha = ClampAlpha((int)(baseAlpha * 0.55f + _glow * 30f));
        using Pen mark = new(Color.FromArgb(markAlpha, 185, 192, 202), 1f)
        {
            LineJoin = LineJoin.Round
        };
        int cy = size.Height / 2;
        float half = Math.Min(12f, size.Width / 5f);
        g.DrawLine(mark, size.Width / 2f - half, cy, size.Width / 2f + half, cy);
    }
}
