using System.Windows.Forms;

namespace XhanniHaze.Model;

public enum StartupMode
{
    Registry,
    Task,
    None
}

public enum ItemType
{
    Exe,
    Lnk,
    Folder,
    Url,
    Command,
    Separator
}

public sealed class AppConfig
{
    public SettingsModel Settings { get; set; } = new();
    public List<CategoryModel> Categories { get; set; } = new();
}

public sealed class SettingsModel
{
    public int EdgeHeightPx { get; set; } = 4;
    public int EdgeZoneWidthPx { get; set; } = 240;
    public int TabWidthPx { get; set; } = 160;
    public int TabHeightPx { get; set; } = 16;
    public double TabOpacity { get; set; } = 0.42;
    public double PanelOpacity { get; set; } = 0.96;
    public int HideTabAfterMs { get; set; } = 2500;
    public int MenuWidthPx { get; set; } = 520;
    public int MenuMaxHeightPx { get; set; } = 420;
    public bool DesktopIconsVisible { get; set; } = false;
    public bool HideTrayOnFullscreen { get; set; } = true;
    public bool FirstRunShown { get; set; } = false;
    public bool CheckUpdates { get; set; } = true;
    public bool SeasonalDecor { get; set; } = true;
    public StartupMode Startup { get; set; } = StartupMode.Registry;
    public HotkeyModel Hotkey { get; set; } = new();
    public FullscreenModel Fullscreen { get; set; } = new();
}

public sealed class HotkeyModel
{
    public string Modifiers { get; set; } = "Ctrl,Shift";
    public string Key { get; set; } = "Space";
}

public sealed class FullscreenModel
{
    public double MinCoverage { get; set; } = 0.98;
    public int TolerancePx { get; set; } = 2;
    public int CheckMs { get; set; } = 750;
}

public sealed class CategoryModel
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Nueva categoría";
    public string Icon { get; set; } = string.Empty;
    public string Color { get; set; } = "#7C5CFC";
    public List<MenuItemModel> Items { get; set; } = new();
}

public sealed class MenuItemModel
{
    public ItemType Type { get; set; } = ItemType.Exe;
    public string Name { get; set; } = "Nuevo elemento";
    public string Path { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public bool Expand { get; set; } = false;
}

public static class ConfigDefaults
{
    public static AppConfig Create() => new()
    {
        Settings = new SettingsModel(),
        Categories = new List<CategoryModel>
        {
            new()
            {
                Id = "utilidades",
                Name = "Utilidades",
                Icon = "U",
                Color = "#4CC9F0",
                Items = new List<MenuItemModel>
                {
                    new() { Type = ItemType.Exe, Name = "Explorador de archivos", Path = "explorer.exe", Icon = "E" },
                    new() { Type = ItemType.Exe, Name = "Bloc de notas", Path = "notepad.exe", Icon = "N" },
                    new() { Type = ItemType.Exe, Name = "Calculadora", Path = "calc.exe", Icon = "C" }
                }
            },
            new()
            {
                Id = "desarrollo",
                Name = "Desarrollo",
                Icon = "D",
                Color = "#7C5CFC",
                Items = new List<MenuItemModel>
                {
                    new() { Type = ItemType.Folder, Name = "Proyectos", Path = "%USERPROFILE%\\source", Expand = true, Icon = "P" }
                }
            },
            new()
            {
                Id = "juegos",
                Name = "Juegos",
                Icon = "J",
                Color = "#F72585",
                Items = new List<MenuItemModel>()
            }
        }
    };
}

public static class HotkeySpec
{
    public const uint Ctrl = 0x0002;
    public const uint Shift = 0x0004;
    public const uint Alt = 0x0001;
    public const uint Win = 0x0008;

    public static uint ParseModifiers(string? value)
    {
        uint result = 0;
        if (string.IsNullOrWhiteSpace(value)) return result;

        foreach (string token in value.Split(new[] { ',', '+', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            switch (token.Trim().ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    result |= Ctrl;
                    break;
                case "shift":
                    result |= Shift;
                    break;
                case "alt":
                    result |= Alt;
                    break;
                case "win":
                case "super":
                    result |= Win;
                    break;
            }
        }

        return result;
    }

    public static Keys ParseKey(string? value)
        => Enum.TryParse(value?.Trim(), true, out Keys key) ? key : Keys.Space;
}
