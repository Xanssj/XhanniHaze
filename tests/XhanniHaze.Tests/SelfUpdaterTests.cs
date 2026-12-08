using XhanniHaze.Input;
using XhanniHaze.Services;

namespace XhanniHaze.Tests;

public sealed class SelfUpdaterTests
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData("Progman", false, true)]
    [InlineData("WorkerW", false, true)]
    [InlineData("Chrome_WidgetWin_1", false, false)]
    [InlineData("ApplicationFrameWindow", false, false)]
    [InlineData("WindowsForms10.Window", true, true)]
    public void EdgeFilter_OnlyDesktopOrOwnWindows(string className, bool own, bool expected)
        => Assert.Equal(expected, MouseEdgeHook.ShouldReactOver(className, own));

    [Theory]
    [InlineData("v1.2.0", true, "XhanniHaze-1.2.0-win-x64.exe")]
    [InlineData("v1.2.0", false, "XhanniHaze-1.2.0-win-x64-ligero.exe")]
    public void ExpectedAssetName_MatchesReleaseWorkflow(string tag, bool selfContained, string expected)
        => Assert.Equal(expected, SelfUpdater.ExpectedAssetName(tag, selfContained));

    [Fact]
    public void FindHash_ReadsGetFileHashFormat()
    {
        string sums = $"{Hash}  XhanniHaze-1.2.0-win-x64.exe\r\n{new string('f', 64)}  XhanniHaze-1.2.0-win-x64-ligero.exe\r\n";
        Assert.Equal(Hash, SelfUpdater.FindHash(sums, "XhanniHaze-1.2.0-win-x64.exe"));
        Assert.Equal(new string('f', 64), SelfUpdater.FindHash(sums, "XhanniHaze-1.2.0-win-x64-ligero.exe"));
    }

    [Theory]
    [InlineData("otro.exe")]
    [InlineData("XhanniHaze-1.2.0-win-x64.exe.bak")]
    public void FindHash_MissingFile_ReturnsNull(string name)
        => Assert.Null(SelfUpdater.FindHash($"{Hash}  XhanniHaze-1.2.0-win-x64.exe", name));

    [Fact]
    public void FindHash_MalformedHash_ReturnsNull()
        => Assert.Null(SelfUpdater.FindHash("zzzz  XhanniHaze-1.2.0-win-x64.exe", "XhanniHaze-1.2.0-win-x64.exe"));

    [Fact]
    public void HashMatches_DetectsTampering()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "hola");
            // SHA-256 de "hola"
            const string ok = "b221d9dbb083a7f33428d7c2a3c3198ae925614d70210e28716ccaa7cd4ddb79";
            Assert.True(SelfUpdater.HashMatches(file, ok));
            Assert.True(SelfUpdater.HashMatches(file, ok.ToUpperInvariant()));
            Assert.False(SelfUpdater.HashMatches(file, Hash));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void EvaluateReleaseJson_KeepsOnlySafeAssets()
    {
        const string json = """
        {
          "tag_name": "v9.0.0",
          "html_url": "https://github.com/Xanssj/XhanniHaze/releases/tag/v9.0.0",
          "assets": [
            { "name": "XhanniHaze-9.0.0-win-x64.exe", "browser_download_url": "https://github.com/Xanssj/XhanniHaze/releases/download/v9.0.0/XhanniHaze-9.0.0-win-x64.exe" },
            { "name": "SHA256SUMS.txt", "browser_download_url": "https://github.com/Xanssj/XhanniHaze/releases/download/v9.0.0/SHA256SUMS.txt" },
            { "name": "malo.exe", "browser_download_url": "https://evil.example.com/malo.exe" }
          ]
        }
        """;
        UpdateCheckOutcome outcome = UpdateChecker.EvaluateReleaseJson("1.2.0", json);
        Assert.True(outcome.IsUpdateAvailable);
        Assert.NotNull(outcome.Assets);
        Assert.Equal(2, outcome.Assets!.Count);
        Assert.False(outcome.Assets.ContainsKey("malo.exe"));
    }

    [Fact]
    public async Task DownloadAsync_WithoutAssets_DoesNothing()
    {
        UpdateCheckOutcome outcome = UpdateCheckOutcome.UpdateAvailable("v9.0.0",
            "https://github.com/Xanssj/XhanniHaze/releases/tag/v9.0.0");
        (string? file, string? error) = await SelfUpdater.DownloadAsync(outcome, true, CancellationToken.None);
        Assert.Null(file);
        Assert.NotNull(error);
    }

    [Fact]
    public void InstallAndLaunch_Failure_KeepsOriginalExe()
    {
        string dir = Path.Combine(Path.GetTempPath(), "xh-upd-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string exe = Path.Combine(dir, "XhanniHaze.exe");
            File.WriteAllText(exe, "original");
            string missingNew = Path.Combine(dir, "no-existe.exe");

            string? error = SelfUpdater.InstallAndLaunch(missingNew, exe);

            Assert.NotNull(error);
            Assert.Equal("original", File.ReadAllText(exe));
            Assert.False(File.Exists(exe + ".old"));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
