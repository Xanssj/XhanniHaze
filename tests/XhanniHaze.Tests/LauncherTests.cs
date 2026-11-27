using System.Diagnostics;
using XhanniHaze.Model;
using XhanniHaze.Services;

namespace XhanniHaze.Tests;

public sealed class LauncherTests
{
    private const string ParentDir = @"C:\Users\Test User\Desktop";

    [Theory]
    [InlineData(@"C:\Users\Test User\Desktop\hola & calc.bat")]
    [InlineData(@"C:\Users\Test User\Desktop\hola & calc.cmd")]
    [InlineData(@"C:\Users\Test User\Desktop\hola & calc.BAT")]
    [InlineData(@"C:\Users\Test User\Desktop\hola & calc.CMD")]
    public void BuildStartInfo_ForBatAndCmdWithSpacesAndAmpersand_UsesShellExecuteWithoutCmd(string scriptPath)
    {
        ProcessStartInfo psi = Launcher.BuildStartInfo(scriptPath);

        Assert.True(psi.UseShellExecute);
        Assert.Equal(scriptPath, psi.FileName);
        Assert.Equal(string.Empty, psi.Arguments);
        Assert.Empty(psi.ArgumentList);
        Assert.Equal(ParentDir, psi.WorkingDirectory);
        Assert.DoesNotContain("cmd.exe", psi.FileName, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/c", psi.Arguments, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(@"C:\Users\Test User\Desktop\hola & calc.ps1")]
    [InlineData(@"C:\Users\Test User\Desktop\hola & calc.PS1")]
    public void BuildStartInfo_ForPs1WithSpacesAndAmpersand_UsesPowerShellWithLiteralArgumentList(string scriptPath)
    {
        ProcessStartInfo psi = Launcher.BuildStartInfo(scriptPath);

        Assert.Equal("powershell.exe", psi.FileName);
        Assert.False(psi.UseShellExecute);
        Assert.Equal(string.Empty, psi.Arguments);
        Assert.Equal(ParentDir, psi.WorkingDirectory);
        Assert.Equal(
            new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", scriptPath },
            psi.ArgumentList);
    }

    [Theory]
    [InlineData(@"C:\Users\Test User\Desktop\mi app & tool.exe")]
    [InlineData(@"C:\Users\Test User\Desktop\notas & plan.txt")]
    [InlineData(@"C:\Users\Test User\Desktop\informe & resumen.pdf")]
    [InlineData(@"C:\Users\Test User\Desktop\acceso & rapido.lnk")]
    [InlineData(@"C:\Users\Test User\Desktop\enlace & web.url")]
    public void BuildStartInfo_ForRegularFilesWithSpacesAndAmpersand_UsesShellExecuteDirectly(string filePath)
    {
        ProcessStartInfo psi = Launcher.BuildStartInfo(filePath);

        Assert.True(psi.UseShellExecute);
        Assert.Equal(filePath, psi.FileName);
        Assert.Equal(string.Empty, psi.Arguments);
        Assert.Empty(psi.ArgumentList);
        Assert.Equal(ParentDir, psi.WorkingDirectory);
        Assert.DoesNotContain("cmd.exe", psi.FileName, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildStartInfo_ForFolderMenuItemWithSpacesAndAmpersand_UsesShellExecuteDirectly()
    {
        const string folderPath = @"C:\Users\Test User\Desktop\Carpeta & Proyectos";
        var item = new MenuItemModel
        {
            Type = ItemType.Folder,
            Name = "Carpeta & Proyectos",
            Path = folderPath
        };

        ProcessStartInfo? psi = Launcher.BuildStartInfo(item);

        Assert.NotNull(psi);
        Assert.True(psi.UseShellExecute);
        Assert.Equal(folderPath, psi.FileName);
        Assert.Equal(string.Empty, psi.Arguments);
        Assert.DoesNotContain("cmd.exe", psi.FileName, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildStartInfo_ForCommandMenuItem_DelegatesToSafeScriptHandling()
    {
        const string batPath = @"C:\Users\Test User\Desktop\hola & calc.bat";
        const string ps1Path = @"C:\Users\Test User\Desktop\hola & calc.ps1";

        ProcessStartInfo? batPsi = Launcher.BuildStartInfo(new MenuItemModel
        {
            Type = ItemType.Command,
            Path = batPath
        });
        ProcessStartInfo? ps1Psi = Launcher.BuildStartInfo(new MenuItemModel
        {
            Type = ItemType.Command,
            Path = ps1Path
        });

        Assert.NotNull(batPsi);
        Assert.True(batPsi.UseShellExecute);
        Assert.Equal(batPath, batPsi.FileName);
        Assert.Equal(ParentDir, batPsi.WorkingDirectory);

        Assert.NotNull(ps1Psi);
        Assert.False(ps1Psi.UseShellExecute);
        Assert.Equal("powershell.exe", ps1Psi.FileName);
        Assert.Equal(
            new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", ps1Path },
            ps1Psi.ArgumentList);
    }

    [Fact]
    public void BuildStartInfo_ForSeparatorOrEmptyPath_ReturnsNull()
    {
        Assert.Null(Launcher.BuildStartInfo(new MenuItemModel { Type = ItemType.Separator, Path = @"C:\a.exe" }));
        Assert.Null(Launcher.BuildStartInfo(new MenuItemModel { Type = ItemType.Exe, Path = "   " }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BuildStartInfo_WithBlankPath_ThrowsArgumentException(string invalidPath)
    {
        Assert.Throws<ArgumentException>(() => Launcher.BuildStartInfo(invalidPath));
    }
}
