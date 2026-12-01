using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Xml.Linq;
using XhanniHaze.Model;
using XhanniHaze.Services;
using XhanniHaze.UI;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze.Tests;

public sealed class SeasonalDecorAndVersionSyncTests
{
    private static readonly BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly BindingFlags AllDeclared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static List<MenuItemModel> CreateSampleItems() => new()
    {
        new MenuItemModel { Type = ItemType.Exe, Name = "Bloc de notas", Path = @"C:\Windows\notepad.exe" },
        new MenuItemModel { Type = ItemType.Folder, Name = "Proyectos", Path = @"C:\Windows" },
        new MenuItemModel { Type = ItemType.Exe, Name = "Calculadora", Path = @"C:\Windows\System32\calc.exe" }
    };

    private static int CountDifferentPixels(Bitmap a, Bitmap b)
    {
        Assert.Equal(a.Width, b.Width);
        Assert.Equal(a.Height, b.Height);

        int diff = 0;
        for (int y = 0; y < a.Height; y++)
        {
            for (int x = 0; x < a.Width; x++)
            {
                if (a.GetPixel(x, y).ToArgb() != b.GetPixel(x, y).ToArgb())
                    diff++;
            }
        }
        return diff;
    }

    private static string LocateMainCsprojPath()
    {
        DirectoryInfo? dir = new(System.AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "src", "XhanniHaze", "XhanniHaze.csproj");
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException(
            $"No se encontró src/XhanniHaze/XhanniHaze.csproj subiendo desde '{System.AppContext.BaseDirectory}'.");
    }

    // =========================================================================
    // 1. Sincronización obligatoria de versión con XhanniHaze.csproj (APR-011)
    // =========================================================================

    [Fact]
    public void VersionConstants_And_AssemblyMetadata_StaySynchronizedWithCsproj()
    {
        string csprojPath = LocateMainCsprojPath();
        XDocument doc = XDocument.Load(csprojPath);
        string? csprojVersion = doc
            .Descendants()
            .FirstOrDefault(e => e.Name.LocalName == "Version")?
            .Value
            .Trim();

        Assert.False(string.IsNullOrWhiteSpace(csprojVersion));
        Assert.Equal("1.1.0", csprojVersion);

        // Si alguna vez se sube <Version> en el .csproj sin actualizar UpdateChecker, esta prueba falla
        Assert.Equal(UpdateChecker.CurrentAppVersion, csprojVersion);
        Assert.Equal(UpdateChecker.UserAgentValue, $"XhanniHaze/{csprojVersion}");

        Assembly appAssembly = typeof(AppConfig).Assembly;
        Version? asmVersion = appAssembly.GetName().Version;
        Assert.NotNull(asmVersion);
        Assert.Equal(csprojVersion, $"{asmVersion!.Major}.{asmVersion.Minor}.{asmVersion.Build}");

        string? infoVersion = appAssembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        Assert.False(string.IsNullOrWhiteSpace(infoVersion));
        string infoCore = infoVersion!.Split('+')[0];
        Assert.Equal(csprojVersion, infoCore);
    }

    // =========================================================================
    // 2. Lógica pura de fechas (SeasonalTheme.ResolveMode — ORD-003 / navidad-2026.md)
    // =========================================================================

    [Theory]
    // Antes de temporada: 27/11 apagada
    [InlineData(2026, 11, 27, SeasonalMode.None)]
    [InlineData(2026, 11, 1, SeasonalMode.None)]
    // Navidad: 28/11 al 30/12 (ambos incluidos)
    [InlineData(2026, 11, 28, SeasonalMode.Christmas)]
    [InlineData(2026, 11, 30, SeasonalMode.Christmas)]
    [InlineData(2026, 12, 1, SeasonalMode.Christmas)]
    [InlineData(2026, 12, 15, SeasonalMode.Christmas)]
    [InlineData(2026, 12, 25, SeasonalMode.Christmas)]
    [InlineData(2026, 12, 30, SeasonalMode.Christmas)]
    // Año Nuevo: 31/12 al 02/01 (ambos incluidos)
    [InlineData(2026, 12, 31, SeasonalMode.NewYear)]
    [InlineData(2027, 1, 1, SeasonalMode.NewYear)]
    [InlineData(2027, 1, 2, SeasonalMode.NewYear)]
    [InlineData(2026, 1, 1, SeasonalMode.NewYear)]
    [InlineData(2026, 1, 2, SeasonalMode.NewYear)]
    // Fin de temporada y meses fuera de temporada: desde el 03/01 apagada
    [InlineData(2027, 1, 3, SeasonalMode.None)]
    [InlineData(2027, 1, 4, SeasonalMode.None)]
    [InlineData(2027, 2, 14, SeasonalMode.None)]
    [InlineData(2027, 6, 21, SeasonalMode.None)]
    [InlineData(2027, 10, 31, SeasonalMode.None)]
    public void ResolveMode_ResolvesExactSeasonalCalendarBoundaries(
        int year,
        int month,
        int day,
        SeasonalMode expected)
    {
        var date = new DateOnly(year, month, day);
        Assert.Equal(expected, SeasonalTheme.ResolveMode(date, seasonalDecorEnabled: true, highContrast: false));
    }

    [Theory]
    [InlineData(2026, 11, 28)]
    [InlineData(2026, 12, 25)]
    [InlineData(2026, 12, 31)]
    [InlineData(2027, 1, 1)]
    [InlineData(2027, 1, 2)]
    public void ResolveMode_ReturnsNone_WhenSeasonalDecorDisabledOrHighContrastActive(int year, int month, int day)
    {
        var date = new DateOnly(year, month, day);

        Assert.Equal(SeasonalMode.None, SeasonalTheme.ResolveMode(date, seasonalDecorEnabled: false, highContrast: false));
        Assert.Equal(SeasonalMode.None, SeasonalTheme.ResolveMode(date, seasonalDecorEnabled: true, highContrast: true));
        Assert.Equal(SeasonalMode.None, SeasonalTheme.ResolveMode(date, seasonalDecorEnabled: false, highContrast: true));
    }

    // =========================================================================
    // 3. Paleta, parpadeo, nieve y mapeo de configuración
    // =========================================================================

    [Fact]
    public void GetLightColor_AlternatesGoldWithMintInChristmas_And_GoldWithChampagneInNewYear()
    {
        Color expectedGold = Color.FromArgb(0xE8, 0xB0, 0x4B);
        Color expectedMint = Color.FromArgb(0x8F, 0xE3, 0xC3);
        Color expectedChampagne = Color.FromArgb(0xFF, 0xF6, 0xDF);

        Assert.Equal(expectedGold, SeasonalTheme.WarmGold);
        Assert.Equal(expectedMint, SeasonalTheme.BrandMint);
        Assert.Equal(expectedChampagne, SeasonalTheme.NewYearChampagne);
        Assert.InRange(SeasonalTheme.BubbleLightCount, 5, 7);

        for (int i = 0; i < SeasonalTheme.BubbleLightCount; i++)
        {
            Color xmas = SeasonalTheme.GetLightColor(SeasonalMode.Christmas, i);
            Color newYear = SeasonalTheme.GetLightColor(SeasonalMode.NewYear, i);

            if (i % 2 == 0)
            {
                Assert.Equal(expectedGold, xmas);
                Assert.Equal(expectedGold, newYear);
            }
            else
            {
                Assert.Equal(expectedMint, xmas);
                Assert.Equal(expectedChampagne, newYear);
            }
        }
    }

    [Fact]
    public void ComputeLightOpacity_IsConstantWhenAnimationsDisabled_And_TwinklesOutOfPhaseInValidRange()
    {
        // Con animaciones desactivadas, siempre es fijo (LightStaticOpacity)
        for (int idx = 0; idx < SeasonalTheme.BubbleLightCount; idx++)
        {
            for (double t = 0.0; t <= 5.0; t += 0.37)
            {
                Assert.Equal(
                    SeasonalTheme.LightStaticOpacity,
                    SeasonalTheme.ComputeLightOpacity(idx, t, animationsEnabled: false));
            }
        }

        // Con animaciones activadas, oscila en [0.35, 1.0] y está desfasado entre índices distintos
        double minObserved = double.MaxValue;
        double maxObserved = double.MinValue;

        for (double t = 0.0; t <= SeasonalTheme.LightTwinklePeriodSeconds * 2; t += 0.05)
        {
            for (int idx = 0; idx < SeasonalTheme.BubbleLightCount; idx++)
            {
                double op = SeasonalTheme.ComputeLightOpacity(idx, t, animationsEnabled: true);
                Assert.InRange(op, 0.35, 1.0);
                if (op < minObserved) minObserved = op;
                if (op > maxObserved) maxObserved = op;
            }
        }

        Assert.True(minObserved < 0.37, $"El parpadeo debería acercarse a 0.35 (mínimo observado={minObserved:F3}).");
        Assert.True(maxObserved > 0.98, $"El parpadeo debería acercarse a 1.0 (máximo observado={maxObserved:F3}).");

        // Desfase entre luces contiguas en un mismo instante
        double op0 = SeasonalTheme.ComputeLightOpacity(0, elapsedSeconds: 0.85, animationsEnabled: true);
        double op1 = SeasonalTheme.ComputeLightOpacity(1, elapsedSeconds: 0.85, animationsEnabled: true);
        double op2 = SeasonalTheme.ComputeLightOpacity(2, elapsedSeconds: 0.85, animationsEnabled: true);
        Assert.True(Math.Abs(op0 - op1) > 0.05);
        Assert.True(Math.Abs(op1 - op2) > 0.05);
    }

    [Theory]
    [InlineData(SeasonalMode.Christmas, true, false, true)]
    [InlineData(SeasonalMode.Christmas, false, false, false)]
    [InlineData(SeasonalMode.Christmas, true, true, false)]
    [InlineData(SeasonalMode.Christmas, false, true, false)]
    [InlineData(SeasonalMode.NewYear, true, false, false)]
    [InlineData(SeasonalMode.NewYear, false, false, false)]
    [InlineData(SeasonalMode.NewYear, true, true, false)]
    [InlineData(SeasonalMode.None, true, false, false)]
    [InlineData(SeasonalMode.None, false, false, false)]
    [InlineData(SeasonalMode.None, true, true, false)]
    public void ShouldRenderSnow_TrueOnlyForChristmasWithAnimationsAndWithoutHighContrast(
        SeasonalMode mode,
        bool animationsEnabled,
        bool highContrast,
        bool expected)
    {
        Assert.Equal(expected, SeasonalTheme.ShouldRenderSnow(mode, animationsEnabled, highContrast));
    }

    [Fact]
    public void MenuPanel_SnowCaps_And_SettingsModelAndMapper_ConformToSpecification()
    {
        Assert.InRange(MenuPanel.MaxSnowflakes, 1, 20);
        Assert.InRange(MenuPanel.MaxSnowAlpha, 1, 89); // <= 35 % de 255

        var settings = new SettingsModel();
        Assert.True(settings.SeasonalDecor);
        Assert.True(SettingsMapper.GetSeasonalDecor(settings));

        SettingsMapper.ApplySeasonalDecor(settings, seasonalDecor: false);
        Assert.False(settings.SeasonalDecor);
        Assert.False(SettingsMapper.GetSeasonalDecor(settings));

        SettingsMapper.ApplySeasonalDecor(settings, seasonalDecor: true);
        Assert.True(settings.SeasonalDecor);
        Assert.True(SettingsMapper.GetSeasonalDecor(settings));

        // Persistencia en JSON (config.json) y compatibilidad hacia atrás con configs 1.0.0 sin la clave
        var cfg = new AppConfig { Settings = new SettingsModel { SeasonalDecor = false } };
        string json = ConfigService.Serialize(cfg);
        Assert.Contains("seasonalDecor", json, StringComparison.OrdinalIgnoreCase);

        AppConfig? parsedFalse = ConfigService.Parse(json);
        Assert.NotNull(parsedFalse);
        Assert.False(parsedFalse!.Settings.SeasonalDecor);

        AppConfig? parsedLegacy = ConfigService.Parse("""{ "settings": { "checkUpdates": true } }""");
        Assert.NotNull(parsedLegacy);
        Assert.True(parsedLegacy!.Settings.SeasonalDecor);
    }

    // =========================================================================
    // 4. RenderPreview con y sin decoración (EdgeTab y MenuPanel)
    // =========================================================================

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EdgeTab_RenderPreview_ChristmasAndNewYear_DifferFromNoneInDarkAndLight(bool useLightTheme)
    {
        ThemePalette theme = ThemeService.CreatePalette(
            useLightTheme: useLightTheme,
            enableTransparency: true,
            highContrast: false,
            animationsEnabled: true);

        using var tab = new EdgeTab();
        tab.Configure(160, 16, 0.72, 2500, scale: 1f);

        using Bitmap noneBmp = tab.RenderPreview(theme, seasonalMode: SeasonalMode.None);
        using Bitmap xmasBmp = tab.RenderPreview(theme, seasonalMode: SeasonalMode.Christmas);
        using Bitmap nyBmp = tab.RenderPreview(theme, seasonalMode: SeasonalMode.NewYear);

        Assert.True(CountDifferentPixels(noneBmp, xmasBmp) > 20);
        Assert.True(CountDifferentPixels(noneBmp, nyBmp) > 20);
        Assert.True(CountDifferentPixels(xmasBmp, nyBmp) > 5);

        // Con animaciones desactivadas, las luces siguen visibles pero estáticas (difieren de None)
        ThemePalette staticTheme = ThemeService.CreatePalette(
            useLightTheme: useLightTheme,
            enableTransparency: true,
            highContrast: false,
            animationsEnabled: false);
        using Bitmap staticNone = tab.RenderPreview(staticTheme, seasonalMode: SeasonalMode.None);
        using Bitmap staticXmas = tab.RenderPreview(staticTheme, seasonalMode: SeasonalMode.Christmas);
        Assert.True(CountDifferentPixels(staticNone, staticXmas) > 20);
    }

    [Fact]
    public void EdgeTab_RenderPreview_HighContrast_SuppressesAllSeasonalLights()
    {
        ThemePalette highContrast = ThemeService.CreatePalette(
            useLightTheme: false,
            enableTransparency: false,
            highContrast: true,
            animationsEnabled: true);

        using var tab = new EdgeTab();
        tab.Configure(160, 16, 0.72, 2500, scale: 1f);

        using Bitmap noneBmp = tab.RenderPreview(highContrast, seasonalMode: SeasonalMode.None);
        using Bitmap xmasBmp = tab.RenderPreview(highContrast, seasonalMode: SeasonalMode.Christmas);
        using Bitmap nyBmp = tab.RenderPreview(highContrast, seasonalMode: SeasonalMode.NewYear);

        Assert.Equal(0, CountDifferentPixels(noneBmp, xmasBmp));
        Assert.Equal(0, CountDifferentPixels(noneBmp, nyBmp));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MenuPanel_RenderPreview_DrawsSnowOnlyInChristmasWithAnimations_And_SuppressesOtherwise(bool useLightTheme)
    {
        List<MenuItemModel> items = CreateSampleItems();
        using var panel = new MenuPanel();

        // 1. Con animaciones activadas en claro/oscuro: Navidad dibuja nieve y Año Nuevo no dibuja nieve
        ThemePalette animatedTheme = ThemeService.CreatePalette(
            useLightTheme: useLightTheme,
            enableTransparency: true,
            highContrast: false,
            animationsEnabled: true);

        using Bitmap noneBmp = panel.RenderPreview(animatedTheme, items, seasonalMode: SeasonalMode.None);
        using Bitmap xmasBmp = panel.RenderPreview(animatedTheme, items, seasonalMode: SeasonalMode.Christmas);
        using Bitmap nyBmp = panel.RenderPreview(animatedTheme, items, seasonalMode: SeasonalMode.NewYear);

        Assert.True(CountDifferentPixels(noneBmp, xmasBmp) > 15,
            $"En tema {(useLightTheme ? "claro" : "oscuro")}, Navidad con animaciones debe dibujar copos visibles.");
        Assert.Equal(0, CountDifferentPixels(noneBmp, nyBmp));

        // 2. Con animaciones desactivadas: sin nieve (0 píxeles distintos frente a None)
        ThemePalette noAnimTheme = ThemeService.CreatePalette(
            useLightTheme: useLightTheme,
            enableTransparency: true,
            highContrast: false,
            animationsEnabled: false);

        using Bitmap noAnimNone = panel.RenderPreview(noAnimTheme, items, seasonalMode: SeasonalMode.None);
        using Bitmap noAnimXmas = panel.RenderPreview(noAnimTheme, items, seasonalMode: SeasonalMode.Christmas);
        Assert.Equal(0, CountDifferentPixels(noAnimNone, noAnimXmas));

        // 3. En Alto Contraste: sin nieve (0 píxeles distintos frente a None)
        ThemePalette hcTheme = ThemeService.CreatePalette(
            useLightTheme: useLightTheme,
            enableTransparency: false,
            highContrast: true,
            animationsEnabled: true);

        using Bitmap hcNone = panel.RenderPreview(hcTheme, items, seasonalMode: SeasonalMode.None);
        using Bitmap hcXmas = panel.RenderPreview(hcTheme, items, seasonalMode: SeasonalMode.Christmas);
        Assert.Equal(0, CountDifferentPixels(hcNone, hcXmas));
    }

    // =========================================================================
    // 5. Rendimiento (ORD-003) y 0 timers / 0 % CPU en estado oculto
    // =========================================================================

    [Fact]
    public void HiddenEdgeTab_And_HiddenMenuPanel_WithSeasonalDecorEnabled_KeepZeroActiveTimers()
    {
        ThemePalette animatedDark = ThemeService.CreatePalette(
            useLightTheme: false,
            enableTransparency: true,
            highContrast: false,
            animationsEnabled: true);

        using var tab = new EdgeTab();
        tab.ApplyTheme(animatedDark);
        tab.SetSeasonalDecor(false);
        tab.SetSeasonalDecor(true);
        Assert.False(tab.Visible);
        Assert.False(tab.IsAnimating);

        var tabAnimTimer = (Timer)typeof(LayeredForm).GetField("_animationTimer", NonPublicInstance)!.GetValue(tab)!;
        var hideTimer = (Timer)typeof(EdgeTab).GetField("_hideTimer", NonPublicInstance)!.GetValue(tab)!;
        var leaveTimer = (Timer)typeof(EdgeTab).GetField("_leaveTimer", NonPublicInstance)!.GetValue(tab)!;
        Assert.False(tabAnimTimer.Enabled);
        Assert.False(hideTimer.Enabled);
        Assert.False(leaveTimer.Enabled);

        using var panel = new MenuPanel();
        panel.ApplyTheme(animatedDark);
        panel.SetSeasonalDecor(false);
        panel.SetSeasonalDecor(true);
        panel.Configure(ConfigDefaults.Create(), scale: 1f, opacity: 0.96);
        Assert.False(panel.Visible);
        Assert.False(panel.IsAnimating);

        var panelAnimTimer = (Timer)typeof(LayeredForm).GetField("_animationTimer", NonPublicInstance)!.GetValue(panel)!;
        var caretTimer = (Timer)typeof(MenuPanel).GetField("_caretTimer", NonPublicInstance)!.GetValue(panel)!;
        Assert.False(panelAnimTimer.Enabled);
        Assert.False(caretTimer.Enabled);
    }

    [Fact]
    public void MenuPanel_SnowArchitecture_UsesNoExtraTimer_CapsIdleAt30Fps_And_NeverInvalidatesChromeCache()
    {
        // 1. MenuPanel NO debe definir ningún segundo temporizador para la nieve (solo _caretTimer para búsqueda)
        FieldInfo[] panelFields = typeof(MenuPanel).GetFields(AllDeclared);
        FieldInfo[] winFormsTimers = panelFields.Where(f => typeof(Timer).IsAssignableFrom(f.FieldType)).ToArray();
        FieldInfo singleTimer = Assert.Single(winFormsTimers);
        Assert.Equal("_caretTimer", singleTimer.Name);

        Assert.DoesNotContain(panelFields, f =>
            typeof(System.Threading.Timer).IsAssignableFrom(f.FieldType) ||
            typeof(System.Timers.Timer).IsAssignableFrom(f.FieldType) ||
            typeof(PeriodicTimer).IsAssignableFrom(f.FieldType));

        // 2. Tope de <= 30 fps (>= 33 ms) cuando el panel o la burbuja están quietos
        int snowIdleMs = (int)typeof(MenuPanel).GetField("SnowIdleIntervalMs", AllDeclared)!.GetRawConstantValue()!;
        Assert.True(snowIdleMs >= 33, $"SnowIdleIntervalMs debe ser >= 33 ms (actual={snowIdleMs}).");

        int lightsIdleMs = (int)typeof(EdgeTab).GetField("LightsIdleIntervalMs", AllDeclared)!.GetRawConstantValue()!;
        Assert.True(lightsIdleMs >= 33, $"LightsIdleIntervalMs debe ser >= 33 ms (actual={lightsIdleMs}).");

        // 3. El avance y dibujo de la nieve JAMÁS invalida ni recrea _chromeCache
        ThemePalette animatedDark = ThemeService.CreatePalette(
            useLightTheme: false,
            enableTransparency: true,
            highContrast: false,
            animationsEnabled: true);

        using var panel = new MenuPanel();
        panel.ApplyTheme(animatedDark);

        typeof(MenuPanel).GetField("_previewSeasonalMode", NonPublicInstance)!.SetValue(panel, SeasonalMode.Christmas);
        typeof(MenuPanel).GetField("_panelProgress", NonPublicInstance)!.SetValue(panel, 1.0);
        MethodInfo drawCore = typeof(MenuPanel).GetMethod("DrawCore", NonPublicInstance)!;
        MethodInfo stepSnow = typeof(MenuPanel).GetMethod("StepSnowflakes", NonPublicInstance)!;
        FieldInfo chromeCacheField = typeof(MenuPanel).GetField("_chromeCache", NonPublicInstance)!;
        FieldInfo chromeKeyField = typeof(MenuPanel).GetField("_chromeKey", NonPublicInstance)!;

        Size canvasSize = new(panel.Width, panel.Height);
        using var surface = new Bitmap(canvasSize.Width, canvasSize.Height, PixelFormat.Format32bppPArgb);
        using Graphics g = Graphics.FromImage(surface);

        // Primer frame: construye _chromeCache
        drawCore.Invoke(panel, new object[] { g, canvasSize, true, false });
        var initialCache = (Bitmap?)chromeCacheField.GetValue(panel);
        var initialKey = (string?)chromeKeyField.GetValue(panel);
        Assert.NotNull(initialCache);
        Assert.False(string.IsNullOrEmpty(initialKey));

        // Avanzar múltiples pasos de nieve y volver a dibujar: _chromeCache debe ser exactamente la misma instancia
        for (int frame = 0; frame < 5; frame++)
        {
            stepSnow.Invoke(panel, new object[] { 0.25 });
            drawCore.Invoke(panel, new object[] { g, canvasSize, true, false });

            var currentCache = (Bitmap?)chromeCacheField.GetValue(panel);
            var currentKey = (string?)chromeKeyField.GetValue(panel);
            Assert.Same(initialCache, currentCache);
            Assert.Equal(initialKey, currentKey);
        }
    }
}
