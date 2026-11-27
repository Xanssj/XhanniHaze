using XhanniHaze.Model;
using XhanniHaze.Services;

namespace XhanniHaze.Tests;

public sealed class ConfigServiceTests : IDisposable
{
    private readonly string _tempDir;

    public ConfigServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "XhanniHaze.Tests", nameof(ConfigServiceTests), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void Constructor_WhenFileDoesNotExist_LoadsDefaultsAndCreatesConfigFile()
    {
        string configPath = Path.Combine(_tempDir, "config.json");

        using var service = new ConfigService(configPath, enableWatcher: false);

        Assert.True(File.Exists(configPath));
        Assert.Null(service.LastError);
        Assert.NotNull(service.Current);
        Assert.NotNull(service.Current.Settings);
        Assert.Equal(4, service.Current.Settings.EdgeHeightPx);
        Assert.Equal(240, service.Current.Settings.EdgeZoneWidthPx);
        Assert.Equal(160, service.Current.Settings.TabWidthPx);
        Assert.Equal(16, service.Current.Settings.TabHeightPx);
        Assert.False(service.Current.Settings.DesktopIconsVisible);
        Assert.Equal(StartupMode.Registry, service.Current.Settings.Startup);
        Assert.Equal("Ctrl,Shift", service.Current.Settings.Hotkey.Modifiers);
        Assert.Equal("Space", service.Current.Settings.Hotkey.Key);
        Assert.Equal(3, service.Current.Categories.Count);
    }

    [Fact]
    public void Constructor_WhenInitialFileHasInvalidJson_DoesNotThrowAndFallsBackToDefaults()
    {
        string configPath = Path.Combine(_tempDir, "broken.json");
        File.WriteAllText(configPath, "{ invalid json !!!");

        using var service = new ConfigService(configPath, enableWatcher: false);

        Assert.NotNull(service.Current);
        Assert.Equal(3, service.Current.Categories.Count);
        Assert.False(string.IsNullOrWhiteSpace(service.LastError));
    }

    [Fact]
    public void Reload_WhenJsonBecomesInvalid_PreservesLastValidConfigAndRecordsError()
    {
        string configPath = Path.Combine(_tempDir, "reload.json");
        AppConfig initial = ConfigDefaults.Create();
        initial.Settings.EdgeHeightPx = 9;
        initial.Settings.TabWidthPx = 210;
        File.WriteAllText(configPath, ConfigService.Serialize(initial));

        using var service = new ConfigService(configPath, enableWatcher: false);
        int changedCount = 0;
        service.Changed += () => changedCount++;

        Assert.Equal(9, service.Current.Settings.EdgeHeightPx);
        Assert.Equal(210, service.Current.Settings.TabWidthPx);
        Assert.Null(service.LastError);

        // Escribe JSON corrupto y recarga: no debe lanzar excepción ni perder la config válida.
        File.WriteAllText(configPath, "{ \"settings\": [ corrupto");
        service.Reload();

        Assert.Equal(9, service.Current.Settings.EdgeHeightPx);
        Assert.Equal(210, service.Current.Settings.TabWidthPx);
        Assert.False(string.IsNullOrWhiteSpace(service.LastError));
        Assert.Equal(0, changedCount);

        // Al restaurar un JSON válido, recarga correctamente y limpia LastError.
        initial.Settings.EdgeHeightPx = 12;
        File.WriteAllText(configPath, ConfigService.Serialize(initial));
        service.Reload();

        Assert.Equal(12, service.Current.Settings.EdgeHeightPx);
        Assert.Null(service.LastError);
        Assert.Equal(1, changedCount);
    }

    [Fact]
    public void Parse_WithNullNestedProperties_InitializesSafeDefaults()
    {
        AppConfig? parsed = ConfigService.Parse("""{ "settings": null, "categories": null }""");

        Assert.NotNull(parsed);
        Assert.NotNull(parsed.Settings);
        Assert.NotNull(parsed.Settings.Hotkey);
        Assert.NotNull(parsed.Settings.Fullscreen);
        Assert.NotNull(parsed.Categories);
    }

    [Fact]
    public void MigrateLegacyConfigIfNeeded_WhenTargetMissing_CopiesWithoutDeletingOrMovingOriginal()
    {
        string legacyPath = Path.Combine(_tempDir, "CleanDesk", "config.json");
        string targetPath = Path.Combine(_tempDir, "XhanniHaze", "config.json");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyPath)!);

        const string legacyContent = """{ "settings": { "edgeHeightPx": 7 } }""";
        File.WriteAllText(legacyPath, legacyContent);

        bool migrated = ConfigService.MigrateLegacyConfigIfNeeded(legacyPath, targetPath);

        Assert.True(migrated);
        Assert.True(File.Exists(targetPath));
        Assert.True(File.Exists(legacyPath));
        Assert.Equal(legacyContent, File.ReadAllText(targetPath));
        Assert.Equal(legacyContent, File.ReadAllText(legacyPath));
    }

    [Fact]
    public void MigrateLegacyConfigIfNeeded_WhenTargetAlreadyExists_DoesNotOverwriteTarget()
    {
        string legacyPath = Path.Combine(_tempDir, "CleanDesk", "config.json");
        string targetPath = Path.Combine(_tempDir, "XhanniHaze", "config.json");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);

        const string legacyContent = """{ "settings": { "edgeHeightPx": 7 } }""";
        const string existingTargetContent = """{ "settings": { "edgeHeightPx": 15 } }""";
        File.WriteAllText(legacyPath, legacyContent);
        File.WriteAllText(targetPath, existingTargetContent);

        bool migrated = ConfigService.MigrateLegacyConfigIfNeeded(legacyPath, targetPath);

        Assert.False(migrated);
        Assert.Equal(existingTargetContent, File.ReadAllText(targetPath));
        Assert.Equal(legacyContent, File.ReadAllText(legacyPath));
    }

    [Fact]
    public void MigrateLegacyConfigIfNeeded_WhenLegacyDoesNotExist_ReturnsFalseAndDoesNotCreateTarget()
    {
        string legacyPath = Path.Combine(_tempDir, "CleanDesk", "config.json");
        string targetPath = Path.Combine(_tempDir, "XhanniHaze", "config.json");

        bool migrated = ConfigService.MigrateLegacyConfigIfNeeded(legacyPath, targetPath);

        Assert.False(migrated);
        Assert.False(File.Exists(targetPath));
    }
}
