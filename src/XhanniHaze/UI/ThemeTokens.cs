using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using XhanniHaze.Native;

namespace XhanniHaze.UI;

internal enum ThemeMode
{
    Dark,
    Light,
    HighContrast
}

/// <summary>
/// Paleta inmutable derivada de las preferencias de Windows (claro, oscuro, alto contraste,
/// transparencia y animaciones). Garantiza contraste WCAG AA (>= 4,5:1) para textos.
/// </summary>
internal sealed record ThemePalette
{
    public const int PanelRadiusDip = 20;
    public const int ControlRadiusDip = 10;
    public const float ItemFontSizePx = 12f;
    public const float SearchFontSizePx = 13f;

    public required ThemeMode Mode { get; init; }
    public required bool TransparencyEnabled { get; init; }
    public required bool AnimationsEnabled { get; init; }

    public required Color Background { get; init; }
    public required Color BackgroundOpaque { get; init; }
    public required Color TextPrimary { get; init; }
    public required Color TextSecondary { get; init; }
    public required Color Accent { get; init; }
    public required Color Border { get; init; }
    public required Color HoverFill { get; init; }
    public required Color SearchFill { get; init; }
    public required Color ScrollbarTrack { get; init; }
    public required Color ScrollbarThumb { get; init; }
    public required Color ShadowColor { get; init; }

    public required Color TrayBackground { get; init; }
    public required Color TrayBorder { get; init; }
    public required Color TrayHover { get; init; }
    public required Color TraySeparator { get; init; }
    public required Color TrayText { get; init; }
    public required Color TrayCheckBack { get; init; }

    public bool IsHighContrast => Mode == ThemeMode.HighContrast;
    public bool IsLight => Mode == ThemeMode.Light;
    public bool UseBlur => TransparencyEnabled && !IsHighContrast;
}

/// <summary>
/// Tokens de diseño y servicio que sigue en vivo el tema y accesibilidad de Windows.
/// </summary>
internal sealed class ThemeService : IDisposable
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private static readonly Lazy<string> ResolvedFontFamily = new(DetectFontFamily);
    private static readonly Lazy<string?> ResolvedIconFontFamily = new(DetectIconFontFamily);

    private ThemePalette _current;
    private bool _disposed;

    public event Action<ThemePalette>? ThemeChanged;

    public ThemePalette Current => _current;

    public static string FontFamilyName => ResolvedFontFamily.Value;
    public static string? IconFontFamilyName => ResolvedIconFontFamily.Value;

    public ThemeService()
    {
        _current = ReadFromSystem();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public static ThemePalette ReadFromSystem()
    {
        bool useLight = ReadRegistryDword(PersonalizeKey, "AppsUseLightTheme", defaultValue: 0) != 0;
        bool transparency = ReadRegistryDword(PersonalizeKey, "EnableTransparency", defaultValue: 1) != 0;
        bool highContrast = SystemInformation.HighContrast;
        bool animations = ReadClientAreaAnimations();

        return CreatePalette(useLight, transparency, highContrast, animations);
    }

    /// <summary>Construye una paleta determinista a partir de las banderas del sistema.</summary>
    internal static ThemePalette CreatePalette(bool useLightTheme, bool enableTransparency,
        bool highContrast, bool animationsEnabled)
    {
        if (highContrast)
        {
            return new ThemePalette
            {
                Mode = ThemeMode.HighContrast,
                TransparencyEnabled = false,
                AnimationsEnabled = animationsEnabled,
                Background = SystemColors.Window,
                BackgroundOpaque = SystemColors.Window,
                TextPrimary = SystemColors.WindowText,
                TextSecondary = SystemColors.GrayText,
                Accent = SystemColors.Highlight,
                Border = SystemColors.WindowFrame,
                HoverFill = Color.FromArgb(64, SystemColors.Highlight.R, SystemColors.Highlight.G, SystemColors.Highlight.B),
                SearchFill = SystemColors.Window,
                ScrollbarTrack = SystemColors.Control,
                ScrollbarThumb = SystemColors.WindowText,
                ShadowColor = Color.Transparent,
                TrayBackground = SystemColors.Window,
                TrayBorder = SystemColors.WindowFrame,
                TrayHover = SystemColors.Highlight,
                TraySeparator = SystemColors.WindowFrame,
                TrayText = SystemColors.WindowText,
                TrayCheckBack = SystemColors.Highlight
            };
        }

        int bgAlpha = enableTransparency ? 184 : 255; // 72 % = 183.6 -> 184

        if (useLightTheme)
        {
            // Claro: fondo #F5F5F7 al 72%, texto primario #1D1D1F,
            // texto secundario #1D1D1F al 63% (alpha 161 -> #6C6C6E sobre #F5F5F7, contraste ~4.8:1 >= 4.5:1),
            // acento #0071E3, borde negro al 8% (alpha 20).
            Color opaqueBg = Color.FromArgb(255, 0xF5, 0xF5, 0xF7);
            return new ThemePalette
            {
                Mode = ThemeMode.Light,
                TransparencyEnabled = enableTransparency,
                AnimationsEnabled = animationsEnabled,
                Background = Color.FromArgb(bgAlpha, 0xF5, 0xF5, 0xF7),
                BackgroundOpaque = opaqueBg,
                TextPrimary = Color.FromArgb(255, 0x1D, 0x1D, 0x1F),
                TextSecondary = Color.FromArgb(161, 0x1D, 0x1D, 0x1F),
                Accent = Color.FromArgb(255, 0x00, 0x66, 0xCC), // #0071E3 da 4,4:1 sobre #F5F5F7; #0066CC pasa 4,5:1
                Border = Color.FromArgb(20, 0, 0, 0),
                HoverFill = Color.FromArgb(13, 0, 0, 0),
                SearchFill = Color.FromArgb(15, 0, 0, 0),
                ScrollbarTrack = Color.FromArgb(16, 0, 0, 0),
                ScrollbarThumb = Color.FromArgb(90, 0x1D, 0x1D, 0x1F),
                ShadowColor = Color.FromArgb(40, 0, 0, 0),
                TrayBackground = Color.FromArgb(255, 0xF5, 0xF5, 0xF7),
                TrayBorder = Color.FromArgb(255, 0xD2, 0xD2, 0xD7),
                TrayHover = Color.FromArgb(255, 0xE5, 0xE5, 0xEA),
                TraySeparator = Color.FromArgb(255, 0xDC, 0xDC, 0xE0),
                TrayText = Color.FromArgb(255, 0x1D, 0x1D, 0x1F),
                TrayCheckBack = Color.FromArgb(255, 0xE1, 0xEE, 0xFC)
            };
        }

        // Oscuro: fondo #1C1C1E al 72%, texto primario #F5F5F7,
        // texto secundario #F5F5F7 al 60% (alpha 153 -> #9E9EA0 sobre #1C1C1E, contraste ~6.36:1 >= 4.5:1),
        // acento #2997FF, borde blanco al 10% (alpha 26).
        Color darkOpaqueBg = Color.FromArgb(255, 0x1C, 0x1C, 0x1E);
        return new ThemePalette
        {
            Mode = ThemeMode.Dark,
            TransparencyEnabled = enableTransparency,
            AnimationsEnabled = animationsEnabled,
            Background = Color.FromArgb(bgAlpha, 0x1C, 0x1C, 0x1E),
            BackgroundOpaque = darkOpaqueBg,
            TextPrimary = Color.FromArgb(255, 0xF5, 0xF5, 0xF7),
            TextSecondary = Color.FromArgb(153, 0xF5, 0xF5, 0xF7),
            Accent = Color.FromArgb(255, 0x29, 0x97, 0xFF),
            Border = Color.FromArgb(26, 255, 255, 255),
            HoverFill = Color.FromArgb(20, 255, 255, 255),
            SearchFill = Color.FromArgb(20, 255, 255, 255),
            ScrollbarTrack = Color.FromArgb(24, 255, 255, 255),
            ScrollbarThumb = Color.FromArgb(110, 0xF5, 0xF5, 0xF7),
            ShadowColor = Color.FromArgb(88, 0, 0, 0),
            TrayBackground = Color.FromArgb(255, 0x1C, 0x1C, 0x1E),
            TrayBorder = Color.FromArgb(255, 0x38, 0x38, 0x3A),
            TrayHover = Color.FromArgb(255, 0x2C, 0x2C, 0x2E),
            TraySeparator = Color.FromArgb(255, 0x32, 0x32, 0x36),
            TrayText = Color.FromArgb(255, 0xF5, 0xF5, 0xF7),
            TrayCheckBack = Color.FromArgb(255, 0x1E, 0x3A, 0x5F)
        };
    }

    /// <summary>Calcula la relación de contraste WCAG 2.1 entre primer plano (con alfa) y fondo opaco.</summary>
    internal static double ContrastRatio(Color foreground, Color opaqueBackground)
    {
        double a = foreground.A / 255.0;
        int r = (int)Math.Round(foreground.R * a + opaqueBackground.R * (1.0 - a));
        int g = (int)Math.Round(foreground.G * a + opaqueBackground.G * (1.0 - a));
        int b = (int)Math.Round(foreground.B * a + opaqueBackground.B * (1.0 - a));

        double l1 = RelativeLuminance(Color.FromArgb(255, r, g, b));
        double l2 = RelativeLuminance(opaqueBackground);
        double lighter = Math.Max(l1, l2);
        double darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    public static Font CreateFont(float sizePx, FontStyle style = FontStyle.Regular)
        => new(FontFamilyName, sizePx, style, GraphicsUnit.Pixel);

    public void Refresh()
    {
        if (_disposed) return;
        ThemePalette next = ReadFromSystem();
        if (next == _current) return;
        _current = next;
        ThemeChanged?.Invoke(_current);
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (_disposed) return;
        if (e.Category is UserPreferenceCategory.General
            or UserPreferenceCategory.Color
            or UserPreferenceCategory.VisualStyle
            or UserPreferenceCategory.Accessibility
            or UserPreferenceCategory.Window)
        {
            Refresh();
        }
    }

    private static int ReadRegistryDword(string subKey, string valueName, int defaultValue)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(subKey, writable: false);
            object? raw = key?.GetValue(valueName);
            if (raw is int i) return i;
            if (raw != null && int.TryParse(raw.ToString(), out int parsed)) return parsed;
        }
        catch
        {
            // Si el registro no es accesible, usar el valor por defecto seguro.
        }
        return defaultValue;
    }

    private static bool ReadClientAreaAnimations()
    {
        try
        {
            if (Win32.SystemParametersInfo(Win32.SPI_GETCLIENTAREAANIMATION, 0, out bool enabled, 0))
                return enabled;
        }
        catch
        {
            // Fallback seguro.
        }
        return true;
    }

    private static string DetectFontFamily()
    {
        try
        {
            using var installed = new InstalledFontCollection();
            var names = new HashSet<string>(installed.Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
            if (names.Contains("Segoe UI Variable Text")) return "Segoe UI Variable Text";
            if (names.Contains("Segoe UI Variable")) return "Segoe UI Variable";
        }
        catch
        {
            // Fallback a Segoe UI.
        }
        return "Segoe UI";
    }

    private static string? DetectIconFontFamily()
    {
        try
        {
            using var installed = new InstalledFontCollection();
            var names = new HashSet<string>(installed.Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
            if (names.Contains("Segoe Fluent Icons")) return "Segoe Fluent Icons";
            if (names.Contains("Segoe MDL2 Assets")) return "Segoe MDL2 Assets";
        }
        catch
        {
            // Fallback a dibujo vectorial.
        }
        return null;
    }

    private static double RelativeLuminance(Color c)
    {
        static double Channel(byte v)
        {
            double s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        GC.SuppressFinalize(this);
    }
}
