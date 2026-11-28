using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using XhanniHaze.Model;
using XhanniHaze.Services;
using XhanniHaze.UI;

namespace XhanniHaze.Tests;

public sealed class SettingsMapperTests
{
    [Theory]
    [InlineData(PanelSizePreset.Small, 440, 340)]
    [InlineData(PanelSizePreset.Medium, 520, 420)]
    [InlineData(PanelSizePreset.Large, 640, 540)]
    public void PanelSize_MapsBidirectionallyToWidthAndMaxHeight(PanelSizePreset preset, int expectedW, int expectedH)
    {
        var settings = new SettingsModel();

        SettingsMapper.ApplyPanelSize(settings, preset);

        Assert.Equal(expectedW, settings.MenuWidthPx);
        Assert.Equal(expectedH, settings.MenuMaxHeightPx);
        Assert.Equal(preset, SettingsMapper.GetPanelSize(settings));
    }

    [Theory]
    [InlineData(0, 1500)]
    [InlineData(1, 2500)]
    [InlineData(2, 5000)]
    public void BubbleHideDelay_MapsBidirectionallyToMilliseconds(int index, int expectedMs)
    {
        var settings = new SettingsModel();

        SettingsMapper.ApplyBubbleHideDelayIndex(settings, index);

        Assert.Equal(expectedMs, settings.HideTabAfterMs);
        Assert.Equal(index, SettingsMapper.GetBubbleHideDelayIndex(settings));
    }

    [Fact]
    public void HideDesktopIconsOnStart_InvertsDesktopIconsVisible()
    {
        var settings = new SettingsModel { DesktopIconsVisible = false };
        Assert.True(SettingsMapper.GetHideDesktopIconsOnStart(settings));

        SettingsMapper.ApplyHideDesktopIconsOnStart(settings, hideIcons: false);
        Assert.True(settings.DesktopIconsVisible);
        Assert.False(SettingsMapper.GetHideDesktopIconsOnStart(settings));

        SettingsMapper.ApplyHideDesktopIconsOnStart(settings, hideIcons: true);
        Assert.False(settings.DesktopIconsVisible);
        Assert.True(SettingsMapper.GetHideDesktopIconsOnStart(settings));
    }

    [Fact]
    public void HideTrayOnFullscreen_MapsDirectly()
    {
        var settings = new SettingsModel { HideTrayOnFullscreen = true };
        Assert.True(SettingsMapper.GetHideTrayOnFullscreen(settings));

        SettingsMapper.ApplyHideTrayOnFullscreen(settings, false);
        Assert.False(settings.HideTrayOnFullscreen);
        Assert.False(SettingsMapper.GetHideTrayOnFullscreen(settings));
    }

    [Fact]
    public void StartupMode_ResolvesSwitchAndPreferredMethod()
    {
        Assert.False(SettingsMapper.IsStartupEnabled(StartupMode.None));
        Assert.True(SettingsMapper.IsStartupEnabled(StartupMode.Registry));
        Assert.True(SettingsMapper.IsStartupEnabled(StartupMode.Task));

        Assert.Equal(StartupMode.None, SettingsMapper.ResolveStartupMode(false, StartupMode.Task));
        Assert.Equal(StartupMode.Registry, SettingsMapper.ResolveStartupMode(true, StartupMode.Registry));
        Assert.Equal(StartupMode.Task, SettingsMapper.ResolveStartupMode(true, StartupMode.Task));
        Assert.Equal(StartupMode.Registry, SettingsMapper.ResolveStartupMode(true, StartupMode.None));
    }

    [Theory]
    [InlineData("Ctrl,Shift", "Space", "Ctrl + Shift + Espacio")]
    [InlineData("Alt+Ctrl", "Return", "Ctrl + Alt + Intro")]
    [InlineData("Shift", "D5", "Shift + 5")]
    [InlineData("Ctrl", "F9", "Ctrl + F9")]
    public void FormatHotkey_FormatsModifiersAndSpanishKeyNames(string modifiers, string key, string expected)
    {
        Assert.Equal(expected, SettingsMapper.FormatHotkey(modifiers, key));
    }

    [Fact]
    public void TryBuildHotkey_RequiresModifierAndNonModifierKey()
    {
        // Sin modificador -> inválido
        Assert.False(SettingsMapper.TryBuildHotkey(Keys.Space, out _, out _, out string? err1));
        Assert.False(string.IsNullOrWhiteSpace(err1));

        // Solo tecla modificadora -> inválido
        Assert.False(SettingsMapper.TryBuildHotkey(Keys.Control | Keys.ControlKey, out _, out _, out string? err2));
        Assert.False(string.IsNullOrWhiteSpace(err2));

        // Combinación válida
        Assert.True(SettingsMapper.TryBuildHotkey(Keys.Control | Keys.Shift | Keys.Space, out string mods, out string keyName, out string? err3));
        Assert.Null(err3);
        Assert.Equal("Ctrl,Shift", mods);
        Assert.Equal("Space", keyName);
        Assert.Equal("Ctrl + Shift + Espacio", SettingsMapper.FormatHotkey(mods, keyName));
    }

    [Fact]
    public void SettingsWindow_And_MenuPanel_RenderPreviewsInLightAndDark()
    {
        ThemePalette dark = ThemeService.CreatePalette(false, true, false, true);
        ThemePalette light = ThemeService.CreatePalette(true, true, false, true);

        string tempPath = Path.Combine(Path.GetTempPath(), $"xh_settings_preview_{Guid.NewGuid():N}.json");
        try
        {
            using var config = new ConfigService(tempPath, enableWatcher: false);
            using var win = new SettingsWindow(
                config,
                dark,
                onConfigMutated: () => { },
                onStartupModeChanged: _ => (true, "OK"),
                onTryRegisterHotkey: (_, _) => true,
                onOpenConfigFile: () => { });

            using Bitmap darkBmp = win.RenderPreview(dark);
            using Bitmap lightBmp = win.RenderPreview(light);
            Assert.True(darkBmp.Width >= 400 && darkBmp.Height >= 350);
            Assert.True(lightBmp.Width >= 400 && lightBmp.Height >= 350);

            using var panel = new MenuPanel();
            var items = new List<MenuItemModel>
            {
                new() { Type = ItemType.Exe, Name = "Xhanni Control", Path = @"C:\Windows\notepad.exe" },
                new() { Type = ItemType.Exe, Name = "Visual Studio Code", Path = @"C:\Windows\notepad.exe" },
                new() { Type = ItemType.Folder, Name = "Proyectos de Trabajo 2026", Path = @"C:\Windows" },
                new() { Type = ItemType.Exe, Name = "Notas Rápidas", Path = @"C:\Windows\notepad.exe" },
                new() { Type = ItemType.Exe, Name = "Google Chrome", Path = @"C:\Windows\notepad.exe" },
                new() { Type = ItemType.Folder, Name = "Documentos Importantes", Path = @"C:\Windows" }
            };
            using Bitmap panelBmp = panel.RenderPreview(dark, items, hoverIndex: 0);
            Assert.True(panelBmp.Width >= 300 && panelBmp.Height >= 200);

            string? exportDir = Environment.GetEnvironmentVariable("XHANNIHAZE_EXPORT_PREVIEWS");
            if (!string.IsNullOrWhiteSpace(exportDir))
            {
                Directory.CreateDirectory(exportDir);
                darkBmp.Save(Path.Combine(exportDir, "ord005-ajustes-oscuro.png"), ImageFormat.Png);
                lightBmp.Save(Path.Combine(exportDir, "ord005-ajustes-claro.png"), ImageFormat.Png);
                panelBmp.Save(Path.Combine(exportDir, "ord005-panel-2lineas.png"), ImageFormat.Png);
            }
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }
}
