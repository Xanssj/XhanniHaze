using System.Drawing;

namespace XhanniHaze.Services;

public enum SeasonalMode
{
    None = 0,
    Christmas = 1,
    NewYear = 2
}

/// <summary>
/// Lógica pura y sin estado para resolver la temporada festiva según la fecha local,
/// la preferencia del usuario y las reglas de accesibilidad de Xhanni Studios.
/// </summary>
public static class SeasonalTheme
{
    /// <summary>Dorado cálido festivo (#E8B04B).</summary>
    public static readonly Color WarmGold = Color.FromArgb(0xE8, 0xB0, 0x4B);

    /// <summary>Menta oficial de marca Xhanni Studios (#8FE3C3).</summary>
    public static readonly Color BrandMint = Color.FromArgb(0x8F, 0xE3, 0xC3);

    /// <summary>Champagne suave de Año Nuevo (#FFF6DF).</summary>
    public static readonly Color NewYearChampagne = Color.FromArgb(0xFF, 0xF6, 0xDF);

    /// <summary>Cantidad de luces en la guirnalda de la burbuja superior.</summary>
    public const int BubbleLightCount = 7;

    /// <summary>Periodo de parpadeo lento de las luces (en segundos).</summary>
    public const double LightTwinklePeriodSeconds = 3.4;

    /// <summary>Opacidad mínima del ciclo de parpadeo de las luces.</summary>
    public const double LightMinOpacity = 0.35;

    /// <summary>Opacidad máxima del ciclo de parpadeo de las luces.</summary>
    public const double LightMaxOpacity = 1.0;

    /// <summary>Opacidad estática de las luces cuando las animaciones de Windows están desactivadas.</summary>
    public const double LightStaticOpacity = 0.88;

    /// <summary>
    /// Resuelve el modo estacional para una fecha local dada:
    /// - Navidad: del 28 de noviembre al 30 de diciembre (ambos incluidos).
    /// - Año Nuevo: del 31 de diciembre al 2 de enero (ambos incluidos).
    /// - Normal (None): del 3 de enero al 27 de noviembre, o cuando la decoración está apagada o hay alto contraste.
    /// </summary>
    public static SeasonalMode ResolveMode(
        DateOnly localDate,
        bool seasonalDecorEnabled = true,
        bool highContrast = false)
    {
        if (!seasonalDecorEnabled || highContrast)
            return SeasonalMode.None;

        int month = localDate.Month;
        int day = localDate.Day;

        if ((month == 11 && day >= 28) || (month == 12 && day <= 30))
            return SeasonalMode.Christmas;

        if ((month == 12 && day == 31) || (month == 1 && day <= 2))
            return SeasonalMode.NewYear;

        return SeasonalMode.None;
    }

    /// <summary>Resuelve el modo estacional actual usando la fecha local del sistema.</summary>
    public static SeasonalMode ResolveCurrent(bool seasonalDecorEnabled, bool highContrast)
        => ResolveMode(DateOnly.FromDateTime(DateTime.Now), seasonalDecorEnabled, highContrast);

    /// <summary>
    /// Devuelve el color de una luz según su índice (0..N-1) y el modo estacional:
    /// índices pares en dorado cálido (#E8B04B); impares en menta (#8FE3C3) durante Navidad
    /// o champagne (#FFF6DF) durante Año Nuevo.
    /// </summary>
    public static Color GetLightColor(SeasonalMode mode, int index)
    {
        if ((index & 1) == 0)
            return WarmGold;

        return mode == SeasonalMode.NewYear ? NewYearChampagne : BrandMint;
    }

    /// <summary>
    /// Calcula la opacidad [0.35, 1.0] de una luz con parpadeo sinusoidal suave y fase desfasada por índice.
    /// Si las animaciones están apagadas, devuelve opacidad fija (0.88).
    /// </summary>
    public static double ComputeLightOpacity(int index, double elapsedSeconds, bool animationsEnabled)
    {
        if (!animationsEnabled)
            return LightStaticOpacity;

        const double mid = (LightMinOpacity + LightMaxOpacity) * 0.5;
        const double amp = (LightMaxOpacity - LightMinOpacity) * 0.5;
        double phase = (elapsedSeconds / LightTwinklePeriodSeconds) * (2.0 * Math.PI) + index * 1.05;
        return Math.Clamp(mid + amp * Math.Sin(phase), LightMinOpacity, LightMaxOpacity);
    }

    /// <summary>
    /// Indica si corresponde mostrar nieve ligera en el panel (únicamente en Navidad,
    /// con animaciones de área cliente activadas y sin alto contraste).
    /// </summary>
    public static bool ShouldRenderSnow(SeasonalMode mode, bool animationsEnabled, bool highContrast)
        => mode == SeasonalMode.Christmas && animationsEnabled && !highContrast;
}
