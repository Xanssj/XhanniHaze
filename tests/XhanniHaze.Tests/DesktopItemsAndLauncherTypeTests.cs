using XhanniHaze.Model;
using XhanniHaze.Services;

namespace XhanniHaze.Tests;

public sealed class DesktopItemsAndLauncherTypeTests : IDisposable
{
    private readonly string _tempDir;

    public DesktopItemsAndLauncherTypeTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "XhanniHaze.Tests", nameof(DesktopItemsAndLauncherTypeTests), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            foreach (string file in Directory.EnumerateFiles(_tempDir, "*", SearchOption.AllDirectories))
                File.SetAttributes(file, FileAttributes.Normal);

            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Theory]
    [InlineData(@"C:\Apps\miapp.exe", ItemType.Exe)]
    [InlineData(@"C:\Desktop\Acceso.lnk", ItemType.Lnk)]
    [InlineData(@"C:\Desktop\Enlace.LNK", ItemType.Lnk)]
    [InlineData(@"C:\Desktop\Sitio.url", ItemType.Url)]
    [InlineData(@"C:\Desktop\Sitio.URL", ItemType.Url)]
    [InlineData(@"C:\Desktop\script.bat", ItemType.Command)]
    [InlineData(@"C:\Desktop\script.BAT", ItemType.Command)]
    [InlineData(@"C:\Desktop\script.cmd", ItemType.Command)]
    [InlineData(@"C:\Desktop\script.CMD", ItemType.Command)]
    [InlineData(@"C:\Desktop\script.ps1", ItemType.Command)]
    [InlineData(@"C:\Desktop\script.PS1", ItemType.Command)]
    [InlineData(@"C:\Desktop\notas.txt", ItemType.Exe)]
    [InlineData(@"C:\Desktop\manual.pdf", ItemType.Exe)]
    [InlineData(@"C:\Desktop\imagen.png", ItemType.Exe)]
    public void FromFile_ClassifiesFileExtensionsCorrectly(string path, ItemType expectedType)
    {
        MenuItemModel item = Launcher.FromFile(path);

        Assert.Equal(expectedType, item.Type);
        Assert.Equal(path, item.Path);
        Assert.False(item.Expand);
        Assert.Equal(Path.GetFileNameWithoutExtension(path), item.Name);
    }

    [Fact]
    public void FromFile_WhenPathIsExistingDirectory_ClassifiesAsFolder()
    {
        string folderPath = Path.Combine(_tempDir, "Mis Proyectos & Notas");
        Directory.CreateDirectory(folderPath);

        MenuItemModel item = Launcher.FromFile(folderPath);

        Assert.Equal(ItemType.Folder, item.Type);
        Assert.Equal("Mis Proyectos & Notas", item.Name);
        Assert.Equal(folderPath, item.Path);
        Assert.True(item.Expand);
        Assert.Equal("D", item.Icon);
    }

    [Fact]
    public void ScanFolders_SkipsDesktopIniHiddenAndSystemFiles_AndReturnsVisibleItemsSorted()
    {
        string desktopIni = Path.Combine(_tempDir, "desktop.ini");
        string hiddenFile = Path.Combine(_tempDir, "secreto.txt");
        string systemFile = Path.Combine(_tempDir, "sistema.txt");
        string hiddenDir = Path.Combine(_tempDir, "CarpetaOculta");
        string visibleDir = Path.Combine(_tempDir, "Carpeta Visible");
        string visibleDoc = Path.Combine(_tempDir, "Documento.pdf");
        string visibleScript = Path.Combine(_tempDir, "Arreglo.ps1");

        File.WriteAllText(desktopIni, "[.ShellClassInfo]");
        File.WriteAllText(hiddenFile, "oculto");
        File.SetAttributes(hiddenFile, FileAttributes.Hidden);
        File.WriteAllText(systemFile, "sistema");
        File.SetAttributes(systemFile, FileAttributes.System);

        Directory.CreateDirectory(hiddenDir);
        File.SetAttributes(hiddenDir, FileAttributes.Directory | FileAttributes.Hidden);

        Directory.CreateDirectory(visibleDir);
        File.WriteAllText(visibleDoc, "pdf");
        File.WriteAllText(visibleScript, "Write-Host 'ok'");

        List<MenuItemModel> items = DesktopItems.ScanFolders(new[] { _tempDir });

        Assert.Equal(3, items.Count);
        Assert.DoesNotContain(items, i => i.Name.Equals("desktop", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(items, i => i.Name.Equals("secreto", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(items, i => i.Name.Equals("sistema", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(items, i => i.Name.Equals("CarpetaOculta", StringComparison.OrdinalIgnoreCase));

        Assert.Collection(items,
            first =>
            {
                Assert.Equal("Arreglo", first.Name);
                Assert.Equal(ItemType.Command, first.Type);
            },
            second =>
            {
                Assert.Equal("Carpeta Visible", second.Name);
                Assert.Equal(ItemType.Folder, second.Type);
            },
            third =>
            {
                Assert.Equal("Documento", third.Name);
                Assert.Equal(ItemType.Exe, third.Type);
            });
    }

    [Fact]
    public void ScanFolders_IgnoresNonExistentFoldersAndDeduplicatesRepeatedPaths()
    {
        string filePath = Path.Combine(_tempDir, "unico.txt");
        File.WriteAllText(filePath, "contenido");
        string missingFolder = Path.Combine(_tempDir, "NoExiste");

        List<MenuItemModel> items = DesktopItems.ScanFolders(new[] { _tempDir, _tempDir, missingFolder, string.Empty });

        MenuItemModel single = Assert.Single(items);
        Assert.Equal("unico", single.Name);
        Assert.Equal(ItemType.Exe, single.Type);
    }
}
