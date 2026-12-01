using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using XhanniHaze.Native;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze.UI;

/// <summary>
/// Ventana per-pixel alpha dibujada con GDI+ y UpdateLayeredWindow.
/// Sin controles hijos: un HWND por ventana, mínimos mensajes y RAM.
/// La capa externa es siempre transparente: no se usa regiones duras ni máscaras GDI.
/// </summary>
internal abstract class LayeredForm : Form
{
    private const int BlurDivisor = 8; // blur suave mediante downscale/upscale

    private readonly Timer _animationTimer = new() { Interval = 16 };

    private Bitmap? _buffer;
    private Bitmap? _backdrop;
    private Bitmap? _mask;
    private Size _maskSize;
    private float _maskRadius;

    private IntPtr _sourceDc;
    private IntPtr _sourceBitmap;
    private IntPtr _previousBitmap;

    private double _frameAlpha = 1.0;
    private double _fadeFrom = 1.0;
    private double _fadeTo = 1.0;
    private int _fadeDurationMs = Motion.PanelOpenMs;
    private long _fadeStartMs;
    private long _lastFrameMs;
    private bool _fading;
    private Action? _afterFade;

    protected LayeredForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        SetStyle(ControlStyles.Opaque, true);
        SetStyle(ControlStyles.OptimizedDoubleBuffer, false);
        _animationTimer.Tick += OnAnimationTick;
    }

    /// <summary>Si es true, la ventana puede recibir foco de teclado al mostrarse (p. ej. MenuPanel).</summary>
    protected virtual bool ActivateOnShow => false;

    /// <summary>Respeta SPI_GETCLIENTAREAANIMATION: si es false, todas las transiciones son instantáneas.</summary>
    protected bool AnimationsEnabled { get; set; } = true;

    /// <summary>Permite mantener vivo el reloj compartido sin ejecutar UpdateLayeredWindow en ticks intermedios.</summary>
    protected bool SkipPresentThisFrame { get; set; }

    /// <summary>Marca que el frame actual es únicamente ambiental pasivo, omitiendo DwmFlush para no retener el hilo UI.</summary>
    protected bool AmbientOnlyFrame { get; set; }

    /// <summary>Indica si el reloj de animación está activo.</summary>
    internal bool IsAnimating => _animationTimer.Enabled;

    protected override bool ShowWithoutActivation => !ActivateOnShow;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_TOPMOST;
            if (!ActivateOnShow)
                cp.ExStyle |= Win32.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        UpdateFrameInterval();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Win32.WM_DISPLAYCHANGE || m.Msg == Win32.WM_DPICHANGED)
            UpdateFrameInterval();
        base.WndProc(ref m);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible)
        {
            StopAnimation();
            _frameAlpha = 1.0;
            _fading = false;
            _afterFade = null;
        }
        base.OnVisibleChanged(e);
    }

    public void SetBoundsNoActivate(int x, int y, int width, int height)
    {
        SetBounds(x, y, width, height);
        Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0,
            Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
    }

    /// <summary>Libera bitmap, fondo, máscara y recursos GDI mientras la app está suspendida.</summary>
    public void ReleaseBuffer() => ReleaseGdiResources();

    public void Redraw()
    {
        RenderFrame();
        Present();
    }

    /// <summary>Dibuja el frame sin subirlo todavía (útil antes del primer Show).</summary>
    protected void RenderFrame()
    {
        if (IsDisposed || !IsHandleCreated) return;

        int width = Width;
        int height = Height;
        if (width <= 0 || height <= 0) return;

        IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
        try
        {
            EnsureSurface(screenDc, width, height);
            if (_buffer == null) return;

            // Se dibuja directo sobre la DIB premultiplicada que usa UpdateLayeredWindow:
            // sin copia GetHbitmap ni pasada de premultiplicado por frame.
            using Graphics g = Graphics.FromImage(_buffer);
            ConfigureGraphics(g);
            g.Clear(Color.Transparent);
            Draw(g, new Size(width, height));
            g.Flush(FlushIntention.Sync);
        }
        finally
        {
            Win32.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private void EnsureSurface(IntPtr screenDc, int width, int height)
    {
        if (_buffer != null && _buffer.Width == width && _buffer.Height == height && _sourceBitmap != IntPtr.Zero)
            return;

        if (_sourceDc == IntPtr.Zero)
            _sourceDc = Win32.CreateCompatibleDC(screenDc);
        if (_sourceDc == IntPtr.Zero) return;

        _buffer?.Dispose();
        _buffer = null;
        if (_sourceBitmap != IntPtr.Zero)
        {
            if (_previousBitmap != IntPtr.Zero) Win32.SelectObject(_sourceDc, _previousBitmap);
            Win32.DeleteObject(_sourceBitmap);
            _sourceBitmap = IntPtr.Zero;
            _previousBitmap = IntPtr.Zero;
        }

        var bmi = new BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = width,
            biHeight = -height, // de arriba hacia abajo, igual que GDI+
            biPlanes = 1,
            biBitCount = 32
        };
        _sourceBitmap = CreateDIBSection(screenDc, ref bmi, 0, out IntPtr bits, IntPtr.Zero, 0);
        if (_sourceBitmap == IntPtr.Zero || bits == IntPtr.Zero) return;

        _previousBitmap = Win32.SelectObject(_sourceDc, _sourceBitmap);
        _buffer = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, bits);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage,
        out IntPtr bits, IntPtr section, uint offset);

    protected static void ConfigureGraphics(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingMode = CompositingMode.SourceOver;
        g.CompositingQuality = CompositingQuality.AssumeLinear; // HighQuality (gamma) cuesta mucho por frame
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
    }

    /// <summary>Muestra la ventana con alpha 0 y la desvanece hacia su opacidad real.</summary>
    protected void ShowWithFade(int durationMs = Motion.PanelOpenMs)
    {
        StopAnimation();
        Show();
        if (ActivateOnShow) Activate();
        if (!AnimationsEnabled || durationMs <= 0)
        {
            _fading = false;
            _frameAlpha = 1.0;
            Present();
            return;
        }
        StartFade(0.0, 1.0, durationMs, null);
    }

    /// <summary>Reanima un fade en curso hacia la opacidad completa sin empezar desde cero.</summary>
    protected void FadeIn(int durationMs = Motion.PanelOpenMs)
    {
        if (!Visible)
        {
            ShowWithFade(durationMs);
            return;
        }
        if (!AnimationsEnabled || durationMs <= 0)
        {
            _fading = false;
            _frameAlpha = 1.0;
            Present();
            return;
        }
        StartFade(_frameAlpha, 1.0, durationMs, null);
    }

    /// <summary>Desvanece la ventana con el alpha actual y la oculta al terminar.</summary>
    protected void FadeOut(Action? onHidden = null, int durationMs = Motion.PanelCloseMs)
    {
        if (!Visible)
        {
            onHidden?.Invoke();
            return;
        }
        if (!AnimationsEnabled || durationMs <= 0)
        {
            HideNow();
            onHidden?.Invoke();
            return;
        }
        StartFade(_frameAlpha, 0.0, durationMs, onHidden);
    }

    /// <summary>Oculta sin animación: suspensión, pantalla completa o salida.</summary>
    protected void HideNow()
    {
        StopAnimation();
        _frameAlpha = 1.0;
        _fading = false;
        _afterFade = null;
        Hide();
    }

    /// <summary>Pide al reloj compartido que siga dibujando animaciones derivadas.</summary>
    protected void RequestAnimation()
    {
        if (!_animationTimer.Enabled) StartAnimation();
    }

    /// <summary>Establece la opacidad global de presentación (usado por animaciones personalizadas).</summary>
    protected void SetFrameAlpha(double alpha)
    {
        _frameAlpha = Math.Clamp(alpha, 0.0, 1.0);
    }

    /// <summary>Devuelve true mientras la clase derivada tenga animación pendiente.</summary>
    protected virtual bool OnAnimationFrame(double deltaMs) => false;

    private void StartFade(double from, double to, int durationMs, Action? after)
    {
        StopAnimation();
        _fadeFrom = from;
        _fadeTo = to;
        _fadeDurationMs = Math.Max(1, durationMs);
        _fadeStartMs = Environment.TickCount64;
        _frameAlpha = from;
        _fading = true;
        _afterFade = after;
        Present();
        StartAnimation();
    }

    private void StartAnimation()
    {
        _lastFrameMs = Environment.TickCount64;
        _animationTimer.Start();
    }

    protected void StopAnimation() => _animationTimer.Stop();

    private void UpdateFrameInterval()
    {
        if (!IsHandleCreated) return;
        int hz = MonitorHelper.RefreshHzForWindow(Handle);
        _animationTimer.Interval = Math.Max(1, (int)Math.Round(1000.0 / hz));
    }

    /// <summary>
    /// Captura el fondo de la ventana antes de mostrarla. Se reutiliza durante hover/scroll;
    /// nunca se captura la propia ventana.
    /// </summary>
    /// <summary>Cambia cada vez que se recaptura el fondo (para invalidar cachés derivadas).</summary>
    protected int BackdropVersion { get; private set; }

    protected void CaptureBackdrop(Rectangle bounds)
    {
        BackdropVersion++;
        _backdrop?.Dispose();
        _backdrop = null;
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        try
        {
            Bitmap full = new(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(full))
                    g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);

                int smallW = Math.Max(1, bounds.Width / BlurDivisor);
                int smallH = Math.Max(1, bounds.Height / BlurDivisor);
                using Bitmap small = new(smallW, smallH, PixelFormat.Format32bppArgb);
                using (Graphics sg = Graphics.FromImage(small))
                {
                    sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    sg.DrawImage(full, new Rectangle(0, 0, smallW, smallH));
                }

                using (Graphics fg = Graphics.FromImage(full))
                {
                    fg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    fg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    fg.DrawImage(small, new Rectangle(0, 0, bounds.Width, bounds.Height));
                }

                _backdrop = full;
            }
            catch
            {
                full.Dispose();
            }
        }
        catch
        {
            // Sin fondo cristalino se mantiene el acabado normal.
        }
    }

    /// <summary>Cristal suave recortado con la misma curva anti-aliased que la ventana.</summary>
    protected void DrawGlass(Graphics g, Size size, float radius, Color tint,
        int backdropAlpha, int tintAlpha)
        => DrawGlass(g, new RectangleF(0, 0, size.Width, size.Height), radius, tint, backdropAlpha, tintAlpha);

    /// <summary>Cristal suave recortado a un sub-rectángulo dentro de la ventana layered.</summary>
    protected void DrawGlass(Graphics g, RectangleF targetRect, float radius, Color tint,
        int backdropAlpha, int tintAlpha)
    {
        int w = (int)Math.Ceiling(targetRect.Width);
        int h = (int)Math.Ceiling(targetRect.Height);
        if (_backdrop == null || w <= 0 || h <= 0) return;

        EnsureMask(new Size(w, h), radius);
        if (_mask == null) return;

        using Bitmap glass = new(w, h, PixelFormat.Format32bppArgb);
        using (Graphics gg = Graphics.FromImage(glass))
        {
            gg.InterpolationMode = InterpolationMode.HighQualityBicubic;
            gg.PixelOffsetMode = PixelOffsetMode.HighQuality;
            RectangleF srcRect = new(
                Math.Clamp(targetRect.X, 0, Math.Max(0, _backdrop.Width - 1)),
                Math.Clamp(targetRect.Y, 0, Math.Max(0, _backdrop.Height - 1)),
                Math.Min(targetRect.Width, _backdrop.Width),
                Math.Min(targetRect.Height, _backdrop.Height));
            gg.DrawImage(_backdrop, new RectangleF(0, 0, w, h), srcRect, GraphicsUnit.Pixel);

            using SolidBrush tintBrush = new(Color.FromArgb(ClampAlpha(tintAlpha), tint.R, tint.G, tint.B));
            gg.FillRectangle(tintBrush, new Rectangle(0, 0, w, h));
        }

        ApplyAlphaMask(glass, _mask, ClampAlpha(backdropAlpha));
        g.DrawImage(glass, targetRect.X, targetRect.Y, w, h);
    }

    /// <summary>Dibuja una sombra suave estilo --shadow-float debajo de un panel redondeado.</summary>
    protected static void DrawSoftShadow(Graphics g, RectangleF panelRect, float radius, Color shadowColor, float scale)
    {
        if (shadowColor.A == 0) return;

        const int layers = 6;
        for (int i = layers; i >= 1; i--)
        {
            float t = i / (float)layers;
            float spread = i * 2.2f * scale;
            float offsetY = (2.0f + i * 1.4f) * scale;
            int alpha = ClampAlpha((int)Math.Round(shadowColor.A * (1.0f - t * 0.78f) / layers * 1.35f));
            if (alpha <= 0) continue;

            RectangleF r = new(
                panelRect.X - spread * 0.65f,
                panelRect.Y + offsetY - spread * 0.25f,
                panelRect.Width + spread * 1.3f,
                panelRect.Height + spread * 0.85f);

            using GraphicsPath path = RoundedRectangle(r, radius + spread * 0.5f);
            using SolidBrush brush = new(Color.FromArgb(alpha, shadowColor.R, shadowColor.G, shadowColor.B));
            g.FillPath(brush, path);
        }
    }

    /// <summary>Path redondeado sin picos: coordenadas float y arcos continuos.</summary>
    protected static GraphicsPath RoundedRectangle(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(r.Width, r.Height);
        radius = Math.Clamp(radius, 0f, d / 2f);
        if (radius <= 0.01f)
        {
            path.AddRectangle(r);
            return path;
        }
        float diameter = radius * 2f;
        path.AddArc(r.X, r.Y, diameter, diameter, 180f, 90f);
        path.AddArc(r.Right - diameter, r.Y, diameter, diameter, 270f, 90f);
        path.AddArc(r.Right - diameter, r.Bottom - diameter, diameter, diameter, 0f, 90f);
        path.AddArc(r.X, r.Bottom - diameter, diameter, diameter, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    /// <summary>Trazo redondeado hacia dentro: evita uniones en inglete con punta.</summary>
    protected static Pen RoundedBorderPen(Color color, float width = 1f)
        => new(color, width) { LineJoin = LineJoin.Round, Alignment = PenAlignment.Inset };

    protected static int ClampAlpha(int value) => Math.Clamp(value, 0, 255);

    protected abstract void Draw(Graphics g, Size size);

    protected override void OnPaint(PaintEventArgs e)
    {
        // La composición la hace UpdateLayeredWindow.
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animationTimer.Dispose();
            ReleaseGdiResources();
        }
        base.Dispose(disposing);
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        long now = Environment.TickCount64;
        double deltaMs = Math.Clamp(now - _lastFrameMs, 0, 100);
        _lastFrameMs = now;

        bool keepAlive = false;
        bool needsPresent = false;

        if (_fading)
        {
            if (!Visible || _sourceBitmap == IntPtr.Zero)
            {
                _fading = false;
                _afterFade = null;
            }
            else
            {
                double t = Math.Clamp((now - _fadeStartMs) / (double)_fadeDurationMs, 0.0, 1.0);
                double eased = Motion.EaseStandard(t);
                _frameAlpha = _fadeFrom + (_fadeTo - _fadeFrom) * eased;
                needsPresent = true;

                if (t < 1.0)
                {
                    keepAlive = true;
                }
                else
                {
                    _fading = false;
                    _frameAlpha = _fadeTo;
                    Action? completed = _afterFade;
                    _afterFade = null;
                    if (_fadeTo <= 0.0) Hide();
                    completed?.Invoke();
                }
            }
        }

        SkipPresentThisFrame = false;
        AmbientOnlyFrame = false;
        bool fadingThisTick = _fading;
        bool childAnimating = OnAnimationFrame(deltaMs);
        keepAlive |= childAnimating;
        if (childAnimating && !SkipPresentThisFrame)
            needsPresent = true;

        // Una sola presentación por frame; DwmFlush se reserva a transiciones interactivas.
        if (needsPresent && Visible && _sourceBitmap != IntPtr.Zero)
            Present(synchronize: (keepAlive && !AmbientOnlyFrame) || fadingThisTick);

        if (!keepAlive) StopAnimation();
    }

    protected void Present(bool synchronize = false)
    {
        if (IsDisposed || !IsHandleCreated || _sourceBitmap == IntPtr.Zero || _sourceDc == IntPtr.Zero)
            return;

        IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
        try
        {
            var destination = new POINT(Left, Top);
            var source = new POINT(0, 0);
            var size = new SIZE(Width, Height);
            var blend = new BLENDFUNCTION
            {
                BlendOp = Win32.AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = (byte)Math.Clamp(Math.Round(255 * _frameAlpha), 0, 255),
                AlphaFormat = Win32.AC_SRC_ALPHA
            };

            bool updated = Win32.UpdateLayeredWindow(Handle, screenDc, ref destination, ref size,
                _sourceDc, ref source, 0, ref blend, Win32.ULW_ALPHA);
            if (!updated)
                Services.DebugLog.Write($"UpdateLayeredWindow falló: err={Marshal.GetLastWin32Error()} hwnd={Handle} size={Width}x{Height}");
        }
        finally
        {
            Win32.ReleaseDC(IntPtr.Zero, screenDc);
        }

        if (synchronize) Win32.DwmFlush();
    }


    private void EnsureMask(Size size, float radius)
    {
        if (_mask != null && _maskSize == size && Math.Abs(_maskRadius - radius) < 0.01f)
            return;

        _mask?.Dispose();
        _mask = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
        _maskSize = size;
        _maskRadius = radius;

        using Graphics mg = Graphics.FromImage(_mask);
        mg.Clear(Color.Transparent);
        mg.SmoothingMode = SmoothingMode.AntiAlias;
        mg.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using GraphicsPath path = RoundedRectangle(
            new RectangleF(0.5f, 0.5f, size.Width - 1f, size.Height - 1f), radius);
        using SolidBrush brush = new(Color.White);
        mg.FillPath(brush, path);
    }

    private static unsafe void ApplyAlphaMask(Bitmap bitmap, Bitmap mask, int strength)
    {
        Rectangle rect = new(0, 0, bitmap.Width, bitmap.Height);
        BitmapData bd = bitmap.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        BitmapData md = mask.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            byte* rowB = (byte*)bd.Scan0;
            byte* rowM = (byte*)md.Scan0;
            int strideB = Math.Abs(bd.Stride);
            int strideM = Math.Abs(md.Stride);
            for (int y = 0; y < bitmap.Height; y++)
            {
                byte* pb = rowB + y * strideB;
                byte* pm = rowM + y * strideM;
                for (int x = 0; x < bitmap.Width; x++, pb += 4, pm += 4)
                {
                    int a = pb[3] * pm[3] / 255;
                    pb[3] = (byte)(a * strength / 255);
                }
            }
        }
        finally
        {
            bitmap.UnlockBits(bd);
            mask.UnlockBits(md);
        }
    }


    private void ReleaseGdiResources()
    {
        StopAnimation();
        _frameAlpha = 1.0;
        _fadeFrom = 1.0;
        _fadeTo = 1.0;
        _fadeStartMs = 0;
        _lastFrameMs = 0;
        _fading = false;
        _afterFade = null;
        _backdrop?.Dispose();
        _backdrop = null;
        _mask?.Dispose();
        _mask = null;
        _buffer?.Dispose();
        _buffer = null;

        if (_sourceDc != IntPtr.Zero)
        {
            if (_previousBitmap != IntPtr.Zero)
                Win32.SelectObject(_sourceDc, _previousBitmap);
            if (_sourceBitmap != IntPtr.Zero)
                Win32.DeleteObject(_sourceBitmap);
            Win32.DeleteDC(_sourceDc);
        }
        _sourceDc = IntPtr.Zero;
        _sourceBitmap = IntPtr.Zero;
        _previousBitmap = IntPtr.Zero;
    }
}
