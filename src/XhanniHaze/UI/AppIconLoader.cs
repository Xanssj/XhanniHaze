using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using XhanniHaze.Native;

namespace XhanniHaze.UI;

/// <summary>
/// Carga el ícono oficial incrustado <c>XhanniHaze.Assets.XhanniHaze.ico</c> al tamaño
/// adecuado para la bandeja o las ventanas, con respaldo vectorial seguro y sin fugas GDI.
/// </summary>
internal static class AppIconLoader
{
    public const string EmbeddedResourceName = "XhanniHaze.Assets.XhanniHaze.ico";

    public static Icon LoadSmallIcon()
        => LoadIcon(SystemInformation.SmallIconSize);

    public static Icon LoadWindowIcon()
    {
        try
        {
            using Stream? stream = typeof(AppIconLoader).Assembly.GetManifestResourceStream(EmbeddedResourceName);
            if (stream != null)
                return new Icon(stream);
        }
        catch
        {
            // Usa respaldo vectorial si el stream fallara.
        }

        return CreateFallbackIcon(SystemInformation.IconSize.Width);
    }

    public static Icon LoadIcon(Size desiredSize)
    {
        int w = Math.Max(16, desiredSize.Width);
        int h = Math.Max(16, desiredSize.Height);
        try
        {
            using Stream? stream = typeof(AppIconLoader).Assembly.GetManifestResourceStream(EmbeddedResourceName);
            if (stream != null)
                return new Icon(stream, new Size(w, h));
        }
        catch
        {
            // Usa respaldo vectorial si el stream fallara.
        }

        return CreateFallbackIcon(Math.Max(w, h));
    }

    private static Icon CreateFallbackIcon(int size)
    {
        int px = Math.Clamp(size, 16, 256);
        using var bmp = new Bitmap(px, px, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float k = px / 368f;
            PointF P(float x, float y) => new((x - 72f) * k, (y - 72f) * k);

            Color mint = Color.FromArgb(255, 0x8F, 0xE3, 0xC3);
            Color white = Color.FromArgb(255, 0xF5, 0xF5, 0xF7);
            Color dark = Color.FromArgb(140, 0x0B, 0x10, 0x13);

            float r = 165f * k;
            PointF c = P(256f, 256f);
            float ringW = Math.Max(1.2f, 6.2f * k);
            using (var ringBg = new Pen(dark, ringW + 1.2f))
                g.DrawEllipse(ringBg, c.X - r, c.Y - r, r * 2f, r * 2f);
            using (var ringPen = new Pen(Color.FromArgb(215, mint), ringW))
                g.DrawEllipse(ringPen, c.X - r, c.Y - r, r * 2f, r * 2f);

            float xW = Math.Max(2.0f, 46.2f * k);
            using (var xBg = new Pen(dark, xW + 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(xBg, P(183.4f, 183.4f), P(328.6f, 328.6f));
                g.DrawLine(xBg, P(328.6f, 183.4f), P(183.4f, 328.6f));
            }
            using (var xPen = new Pen(white, xW) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(xPen, P(183.4f, 183.4f), P(328.6f, 328.6f));
                g.DrawLine(xPen, P(328.6f, 183.4f), P(183.4f, 328.6f));
            }

            float dr = Math.Max(1.6f, 24.75f * k);
            PointF d = P(372.6726f, 139.3274f);
            using (var dotBrush = new SolidBrush(mint))
                g.FillEllipse(dotBrush, d.X - dr, d.Y - dr, dr * 2f, dr * 2f);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using Icon borrowed = Icon.FromHandle(hIcon);
            return (Icon)borrowed.Clone();
        }
        finally
        {
            Win32.DestroyIcon(hIcon);
        }
    }
}
