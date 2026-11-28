using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using XhanniHaze.Model;
using XhanniHaze.UI;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze.Tests;

public sealed class EdgeTabAndLogoTests
{
    private static readonly BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly BindingFlags NonPublicStatic = BindingFlags.Static | BindingFlags.NonPublic;

    private static List<MenuItemModel> CreateSampleItems() => new()
    {
        new MenuItemModel { Type = ItemType.Exe, Name = "Bloc de notas", Path = @"C:\Desktop\Bloc de notas.lnk" },
        new MenuItemModel { Type = ItemType.Folder, Name = "Proyectos", Path = @"C:\Desktop\Proyectos" },
        new MenuItemModel { Type = ItemType.Exe, Name = "Calculadora", Path = @"C:\Desktop\Calculadora.lnk" }
    };

    private static ThemePalette CreateTheme(string mode) => mode switch
    {
        "dark" => ThemeService.CreatePalette(useLightTheme: false, enableTransparency: true, highContrast: false, animationsEnabled: true),
        "light" => ThemeService.CreatePalette(useLightTheme: true, enableTransparency: true, highContrast: false, animationsEnabled: true),
        "dark-opaque" => ThemeService.CreatePalette(useLightTheme: false, enableTransparency: false, highContrast: false, animationsEnabled: true),
        "light-opaque" => ThemeService.CreatePalette(useLightTheme: true, enableTransparency: false, highContrast: false, animationsEnabled: true),
        "high-contrast" => ThemeService.CreatePalette(useLightTheme: false, enableTransparency: false, highContrast: true, animationsEnabled: false),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null)
    };

    private static int CountNonEmptyPixels(Bitmap bmp, Rectangle? region = null)
    {
        Rectangle r = region ?? new Rectangle(0, 0, bmp.Width, bmp.Height);
        r.Intersect(new Rectangle(0, 0, bmp.Width, bmp.Height));

        int count = 0;
        for (int y = r.Top; y < r.Bottom; y++)
        {
            for (int x = r.Left; x < r.Right; x++)
            {
                if (bmp.GetPixel(x, y).A > 0) count++;
            }
        }
        return count;
    }

    private static int CountDifferentPixels(Bitmap a, Bitmap b, Rectangle? region = null)
    {
        Assert.Equal(a.Width, b.Width);
        Assert.Equal(a.Height, b.Height);

        Rectangle r = region ?? new Rectangle(0, 0, a.Width, a.Height);
        r.Intersect(new Rectangle(0, 0, a.Width, a.Height));

        int diff = 0;
        for (int y = r.Top; y < r.Bottom; y++)
        {
            for (int x = r.Left; x < r.Right; x++)
            {
                if (a.GetPixel(x, y).ToArgb() != b.GetPixel(x, y).ToArgb())
                    diff++;
            }
        }
        return diff;
    }

    private static int CountIridescentLuminousPixels(Bitmap bmp)
    {
        int count = 0;
        for (int y = 0; y < bmp.Height; y++)
        {
            for (int x = 0; x < bmp.Width; x++)
            {
                Color c = bmp.GetPixel(x, y);
                if (c.A < 30) continue;

                int max = Math.Max(c.R, Math.Max(c.G, c.B));
                int min = Math.Min(c.R, Math.Min(c.G, c.B));
                int chroma = max - min;
                int luminance = (c.R * 299 + c.G * 587 + c.B * 114) / 1000;

                // Tonos iridiscentes del pulso Siri (azul #2997FF, menta #8FE3C3, violeta #9D7BFF)
                if (chroma >= 35 && luminance >= 80 && (c.B > c.R || c.G > c.R))
                    count++;
            }
        }
        return count;
    }

    private static Rectangle GetVisorRegion(EdgeTab tab, Size bitmapSize)
    {
        MethodInfo bodyMethod = typeof(EdgeTab).GetMethod("MascotBodyRect", NonPublicInstance)!;
        MethodInfo visorMethod = typeof(EdgeTab).GetMethod("VisorRect", NonPublicStatic)!;
        var bodyRect = (RectangleF)bodyMethod.Invoke(tab, new object[] { bitmapSize, 0f })!;
        var visorRect = (RectangleF)visorMethod.Invoke(null, new object[] { bodyRect })!;
        return Rectangle.Round(visorRect);
    }

    [Fact]
    public void Motion_SiriPulseMs_IsWithinExpectedRange()
    {
        Assert.InRange(Motion.SiriPulseMs, 220, 280);
    }

    [Fact]
    public void EdgeTab_AccessibleName_MatchesExpectedLabel()
    {
        using var tab = new EdgeTab();
        Assert.Equal("Abrir panel de Xhanni Haze", tab.AccessibleName);
        Assert.Equal(AccessibleRole.PushButton, tab.AccessibleRole);
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public void EdgeTab_RenderPreview_EyeTracking_ChangesVisorPixelsBetweenLeftAndRight(string mode)
    {
        ThemePalette theme = CreateTheme(mode);
        using var tab = new EdgeTab();
        tab.Configure(160, 16, 0.72, 2000, scale: 1f);

        using Bitmap lookLeft = tab.RenderPreview(theme, hover: true, siriPulseProgress: 0.0, lookX: -1.0);
        using Bitmap lookRight = tab.RenderPreview(theme, hover: true, siriPulseProgress: 0.0, lookX: 1.0);

        Assert.Equal(lookLeft.Size, lookRight.Size);
        Assert.True(CountNonEmptyPixels(lookLeft) > 500);
        Assert.True(CountNonEmptyPixels(lookRight) > 500);

        Rectangle visorRegion = GetVisorRegion(tab, lookLeft.Size);
        Assert.True(visorRegion.Width > 0 && visorRegion.Height > 0);
        Assert.True(CountNonEmptyPixels(lookLeft, visorRegion) > 100);
        Assert.True(CountNonEmptyPixels(lookRight, visorRegion) > 100);

        int visorDiff = CountDifferentPixels(lookLeft, lookRight, visorRegion);
        Assert.True(visorDiff > 30,
            $"Seguimiento ocular en modo '{mode}' debe cambiar los píxeles del visor facial entre lookX=-1.0 y lookX=+1.0 (diff={visorDiff}).");
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    [InlineData("dark-opaque")]
    [InlineData("light-opaque")]
    [InlineData("high-contrast")]
    public void EdgeTab_RenderPreview_Rest_ProducesValidNonEmptyBitmap(string mode)
    {
        ThemePalette theme = CreateTheme(mode);
        using var tab = new EdgeTab();
        tab.Configure(160, 16, 0.72, 2000, scale: 1f);

        using Bitmap rest = tab.RenderPreview(theme, hover: false, siriPulseProgress: 0.0);

        Assert.True(rest.Width > 0 && rest.Height > 0);
        int nonEmpty = CountNonEmptyPixels(rest);
        Assert.True(nonEmpty > 500, $"Modo '{mode}' generó muy pocos píxeles visibles ({nonEmpty}).");
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    [InlineData("dark-opaque")]
    [InlineData("light-opaque")]
    [InlineData("high-contrast")]
    public void EdgeTab_RenderPreview_Hover_ProducesValidBitmapDifferentFromRest(string mode)
    {
        ThemePalette theme = CreateTheme(mode);
        using var tab = new EdgeTab();
        tab.Configure(160, 16, 0.72, 2000, scale: 1f);

        using Bitmap rest = tab.RenderPreview(theme, hover: false, siriPulseProgress: 0.0);
        using Bitmap hover = tab.RenderPreview(theme, hover: true, siriPulseProgress: 0.0);

        Assert.Equal(rest.Size, hover.Size);
        Assert.True(CountNonEmptyPixels(hover) > 500);

        int diff = CountDifferentPixels(rest, hover);
        Assert.True(diff > 0, $"Hover en modo '{mode}' debe diferir visualmente del estado en reposo.");
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public void EdgeTab_RenderPreview_SiriPulse_ProducesLuminousIridescentBitmapDifferentFromRest(string mode)
    {
        ThemePalette theme = CreateTheme(mode);
        using var tab = new EdgeTab();
        tab.Configure(160, 16, 0.72, 2000, scale: 1f);

        using Bitmap rest = tab.RenderPreview(theme, hover: false, siriPulseProgress: 0.0);
        using Bitmap pulse = tab.RenderPreview(theme, hover: false, siriPulseProgress: 0.45);

        Assert.Equal(rest.Size, pulse.Size);
        Assert.True(CountNonEmptyPixels(pulse) > 500);

        int diff = CountDifferentPixels(rest, pulse);
        Assert.True(diff > 100, $"Pulso Siri en modo '{mode}' debe diferir claramente del reposo (diff={diff}).");

        int restIridescent = CountIridescentLuminousPixels(rest);
        int pulseIridescent = CountIridescentLuminousPixels(pulse);
        Assert.True(pulseIridescent > restIridescent + 50,
            $"Pulso Siri en modo '{mode}' debe aportar tonos luminosos/iridiscentes (reposo={restIridescent}, pulso={pulseIridescent}).");
    }

    [Fact]
    public void EdgeTab_RenderPreview_HighContrast_RendersWithoutBlurOrSiriPulse()
    {
        ThemePalette highContrast = CreateTheme("high-contrast");
        Assert.True(highContrast.IsHighContrast);
        Assert.False(highContrast.UseBlur);

        using var tab = new EdgeTab();
        tab.Configure(160, 16, 0.72, 2000, scale: 1f);

        using Bitmap rest = tab.RenderPreview(highContrast, hover: false, siriPulseProgress: 0.0);
        using Bitmap withPulseArg = tab.RenderPreview(highContrast, hover: false, siriPulseProgress: 0.45);

        Assert.True(CountNonEmptyPixels(rest) > 500);
        Assert.Equal(0, CountDifferentPixels(rest, withPulseArg));
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    [InlineData("high-contrast")]
    public void MenuPanel_RenderPreview_LogoAtRestAndMagnifierOnHover_DifferInTopLeftButton(string mode)
    {
        ThemePalette theme = CreateTheme(mode);
        List<MenuItemModel> items = CreateSampleItems();

        using var panel = new MenuPanel();
        using Bitmap restBmp = panel.RenderPreview(theme, items, hoverLogo: false);
        using Bitmap hoverBmp = panel.RenderPreview(theme, items, hoverLogo: true);

        Assert.True(restBmp.Width > 0 && restBmp.Height > 0);
        Assert.Equal(restBmp.Size, hoverBmp.Size);
        Assert.True(CountNonEmptyPixels(restBmp) > 5000);
        Assert.True(CountNonEmptyPixels(hoverBmp) > 5000);

        IReadOnlyList<AccessibleElement> elements = panel.GetAccessibleElements();
        AccessibleElement logoButton = Assert.Single(elements, e => e.Name == "Buscar (Ctrl+F)" && e.Role == "button");
        Rectangle buttonRegion = logoButton.Bounds;

        Assert.True(buttonRegion.Width > 0 && buttonRegion.Height > 0);
        int restPixelsInButton = CountNonEmptyPixels(restBmp, buttonRegion);
        int hoverPixelsInButton = CountNonEmptyPixels(hoverBmp, buttonRegion);
        Assert.True(restPixelsInButton > 0);
        Assert.True(hoverPixelsInButton > 0);

        int diffInButton = CountDifferentPixels(restBmp, hoverBmp, buttonRegion);
        Assert.True(diffInButton > 30,
            $"En modo '{mode}', el botón superior izquierdo debe cambiar entre el logo vectorial y la lupa en hover (diff={diffInButton}).");
    }

    [Fact]
    public void EdgeTab_HiddenOrSuspended_StopsTimersAndAnimations()
    {
        ThemePalette noAnim = ThemeService.CreatePalette(false, true, false, animationsEnabled: false);
        using var tab = new EdgeTab();
        tab.ApplyTheme(noAnim);

        tab.TriggerSiriPulseAndHide();
        Assert.False(tab.IsAnimating);

        tab.HideTab(immediate: true);
        tab.ReleaseResources();
        Assert.False(tab.IsAnimating);

        var hideTimer = (Timer)typeof(EdgeTab).GetField("_hideTimer", NonPublicInstance)!.GetValue(tab)!;
        var leaveTimer = (Timer)typeof(EdgeTab).GetField("_leaveTimer", NonPublicInstance)!.GetValue(tab)!;
        Assert.False(hideTimer.Enabled);
        Assert.False(leaveTimer.Enabled);
    }

    [Fact]
    public void MenuPanel_HiddenOrSuspended_StopsCaretTimerAndAnimations()
    {
        ThemePalette noAnim = ThemeService.CreatePalette(false, true, false, animationsEnabled: false);
        using var panel = new MenuPanel();
        panel.ApplyTheme(noAnim);

        panel.HideMenu(immediate: true);
        panel.ReleaseResources();

        Assert.False(panel.IsAnimating);
        var caretTimer = (Timer)typeof(MenuPanel).GetField("_caretTimer", NonPublicInstance)!.GetValue(panel)!;
        Assert.False(caretTimer.Enabled);
    }
}
