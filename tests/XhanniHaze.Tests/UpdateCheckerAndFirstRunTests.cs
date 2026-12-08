using System.Drawing;
using System.Net;
using System.Reflection;
using System.Text;
using XhanniHaze.Model;
using XhanniHaze.Services;
using XhanniHaze.UI;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze.Tests;

public sealed class UpdateCheckerAndFirstRunTests
{
    private static readonly BindingFlags AllStaticAndInstance =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    // =========================================================================
    // 1. Comparación pura de versiones
    // =========================================================================

    [Theory]
    [InlineData("1.0.0", "1.0.1", true)]
    [InlineData("1.0.1", "1.1.0", true)]
    [InlineData("1.1.0", "2.0.0", true)]
    [InlineData("1.0.0", "v1.0.1", true)]
    [InlineData("1.0.0", "V1.2.0", true)]
    [InlineData("v1.0.0", "v1.0.1", true)]
    [InlineData("1.0.0", "1.0.0", false)]
    [InlineData("1.0.0", "v1.0.0", false)]
    [InlineData("v1.0.0", "1.0.0", false)]
    [InlineData("1.0", "v1.0.0", false)]
    [InlineData("1.0.0", "1.0", false)]
    [InlineData("1.0.0", "0.9.9", false)]
    [InlineData("2.0.0", "1.9.9", false)]
    public void IsNewerVersion_ComparesStableVersionsAndPrefixesCorrectly(
        string currentVersion,
        string candidateTag,
        bool expected)
    {
        Assert.Equal(expected, UpdateChecker.IsNewerVersion(currentVersion, candidateTag));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("v")]
    [InlineData("V")]
    [InlineData("abc")]
    [InlineData("v1.1.0-beta.1")]
    [InlineData("v1.1.0-rc1")]
    [InlineData("1.1.0+20261201")]
    [InlineData("1.0.0.0.0")]
    [InlineData("1.0.0.1")]
    [InlineData("1")]
    [InlineData("1..0")]
    [InlineData("-1.0.0")]
    public void TryParseReleaseVersion_And_IsNewerVersion_RejectInvalidOrPrereleaseInputs(string? invalidInput)
    {
        Assert.False(UpdateChecker.TryParseReleaseVersion(invalidInput, out _));
        Assert.False(UpdateChecker.IsNewerVersion("1.0.0", invalidInput));
        Assert.False(UpdateChecker.IsNewerVersion(invalidInput, "2.0.0"));
    }

    [Fact]
    public void TryParseReleaseVersion_NormalizesTwoAndThreeComponentTags()
    {
        Assert.True(UpdateChecker.TryParseReleaseVersion("v1.2.3", out Version v1));
        Assert.Equal(new Version(1, 2, 3), v1);

        Assert.True(UpdateChecker.TryParseReleaseVersion("  V1.0  ", out Version v2));
        Assert.Equal(new Version(1, 0, 0), v2);
    }

    // =========================================================================
    // 2. Seguridad de URL de versión
    // =========================================================================

    [Theory]
    [InlineData("https://github.com/Xanssj/XhanniHaze/releases/tag/v1.1.0", true)]
    [InlineData("https://github.com/Xanssj/XhanniHaze/releases/latest", true)]
    [InlineData("https://github.com/Xanssj/XhanniHaze/releases", true)]
    [InlineData("  https://github.com/Xanssj/XhanniHaze/releases/tag/v1.0.1  ", true)]
    [InlineData("http://github.com/Xanssj/XhanniHaze/releases/tag/v1.1.0", false)]
    [InlineData("https://evil.com/Xanssj/XhanniHaze/releases/tag/v1.1.0", false)]
    [InlineData("https://github.com/otro/repo/releases/tag/v1.1.0", false)]
    [InlineData("https://github.com/Xanssj/XhanniHaze/releases-fake/v1.1.0", false)]
    [InlineData("https://github.com/Xanssj/XhanniHaze/releases/../../otro/repo", false)]
    [InlineData("https://user@github.com/Xanssj/XhanniHaze/releases/latest", false)]
    [InlineData("https://github.com:8443/Xanssj/XhanniHaze/releases/latest", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("cmd.exe", false)]
    [InlineData(@"C:\Windows\System32\cmd.exe", false)]
    [InlineData("file:///C:/Windows/System32/calc.exe", false)]
    [InlineData("https://github.com/Xanssj/XhanniHaze/releases/tag/v1.1\r\n.0", false)]
    [InlineData("https://github.com/Xanssj/XhanniHaze/releases/tag/v1.1\u0000.0", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void IsSafeReleaseUrl_AcceptsOnlyOfficialHttpsGitHubReleases(string? candidateUrl, bool expected)
    {
        Assert.Equal(expected, UpdateChecker.IsSafeReleaseUrl(candidateUrl));
    }

    [Fact]
    public void TrayIcon_Balloon_StoresPendingUrlOnlyWhenSafe()
    {
        using var tray = new TrayIcon();

        tray.Balloon("Xhanni Haze", "Aviso malicioso", clickUrl: "https://evil.com/payload.exe");
        Assert.Null(tray.PendingReleaseUrl);
        Assert.False(tray.OpenPendingReleaseUrl());

        const string safeUrl = "https://github.com/Xanssj/XhanniHaze/releases/tag/v1.1.0";
        tray.Balloon("Xhanni Haze", "Hay una versión nueva de Xhanni Haze (v1.1.0)", clickUrl: safeUrl);
        Assert.Equal(safeUrl, tray.PendingReleaseUrl);
    }

    // =========================================================================
    // 3. Evaluación de JSON y HttpClient simulado (sin red real)
    // =========================================================================

    [Fact]
    public async Task CheckLatestAsync_200WithNewerStableRelease_ReturnsUpdateAvailableAndSendsStrictGet()
    {
        HttpRequestMessage? capturedRequest = null;
        const string json = """
        {
          "tag_name": "v9.9.0",
          "draft": false,
          "prerelease": false,
          "html_url": "https://github.com/Xanssj/XhanniHaze/releases/tag/v9.9.0"
        }
        """;

        using var handler = new StubHttpMessageHandler((req, _) =>
        {
            capturedRequest = req;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        });
        using HttpClient client = UpdateChecker.CreateHttpClient(handler);

        UpdateCheckOutcome outcome = await UpdateChecker.CheckLatestAsync(UpdateChecker.CurrentAppVersion, client);

        Assert.True(outcome.IsUpdateAvailable);
        Assert.Equal(UpdateCheckStatus.UpdateAvailable, outcome.Status);
        Assert.Equal("v9.9.0", outcome.DisplayTag);
        Assert.Equal("https://github.com/Xanssj/XhanniHaze/releases/tag/v9.9.0", outcome.ReleaseUrl);

        // Auditoría de petición HTTP: solo GET al endpoint oficial, sin body ni cabeceras con datos privados
        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Get, capturedRequest!.Method);
        Assert.Equal(UpdateChecker.LatestReleaseApiUrl, capturedRequest.RequestUri?.ToString());
        Assert.Null(capturedRequest.Content);
        Assert.Equal("1.2.0", UpdateChecker.CurrentAppVersion);
        Assert.Equal("XhanniHaze/1.2.0", UpdateChecker.UserAgentValue);
        Assert.Contains(UpdateChecker.UserAgentValue, client.DefaultRequestHeaders.UserAgent.ToString());
        Assert.Contains(UpdateChecker.AcceptHeaderValue, client.DefaultRequestHeaders.Accept.ToString());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task CheckLatestAsync_200WithDraftOrPrerelease_ReturnsUpToDate(bool isDraft, bool isPrerelease)
    {
        string json = $$"""
        {
          "tag_name": "v2.0.0",
          "draft": {{(isDraft ? "true" : "false")}},
          "prerelease": {{(isPrerelease ? "true" : "false")}},
          "html_url": "https://github.com/Xanssj/XhanniHaze/releases/tag/v2.0.0"
        }
        """;

        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            }));
        using HttpClient client = UpdateChecker.CreateHttpClient(handler);

        UpdateCheckOutcome outcome = await UpdateChecker.CheckLatestAsync(UpdateChecker.CurrentAppVersion, client);

        Assert.True(outcome.IsUpToDate);
        Assert.Equal(string.Empty, outcome.DisplayTag);
        Assert.Equal(string.Empty, outcome.ReleaseUrl);
    }

    [Fact]
    public async Task CheckLatestAsync_200WithSameVersion_ReturnsUpToDate()
    {
        string json = $$"""
        {
          "tag_name": "v{{UpdateChecker.CurrentAppVersion}}",
          "draft": false,
          "prerelease": false,
          "html_url": "https://github.com/Xanssj/XhanniHaze/releases/tag/v{{UpdateChecker.CurrentAppVersion}}"
        }
        """;

        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            }));
        using HttpClient client = UpdateChecker.CreateHttpClient(handler);

        UpdateCheckOutcome outcome = await UpdateChecker.CheckLatestAsync(UpdateChecker.CurrentAppVersion, client);

        Assert.True(outcome.IsUpToDate);
    }

    [Theory]
    [InlineData("https://evil.example/download.exe")]
    [InlineData("http://github.com/Xanssj/XhanniHaze/releases/tag/v9.9.0")]
    [InlineData("javascript:alert(1)")]
    [InlineData("cmd.exe")]
    public void EvaluateReleaseJson_WithMaliciousHtmlUrl_FallsBackToSafeReleasePage(string maliciousUrl)
    {
        string json = $$"""
        {
          "tag_name": "v9.9.0",
          "draft": false,
          "prerelease": false,
          "html_url": "{{maliciousUrl}}"
        }
        """;

        UpdateCheckOutcome outcome = UpdateChecker.EvaluateReleaseJson(UpdateChecker.CurrentAppVersion, json);

        Assert.True(outcome.IsUpdateAvailable);
        Assert.Equal("v9.9.0", outcome.DisplayTag);
        Assert.Equal(UpdateChecker.FallbackReleasePageUrl, outcome.ReleaseUrl);
        Assert.True(UpdateChecker.IsSafeReleaseUrl(outcome.ReleaseUrl));
    }

    [Fact]
    public async Task CheckLatestAsync_404NotFound_ReturnsUpToDate()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
        using HttpClient client = UpdateChecker.CreateHttpClient(handler);

        UpdateCheckOutcome outcome = await UpdateChecker.CheckLatestAsync(UpdateChecker.CurrentAppVersion, client);

        Assert.True(outcome.IsUpToDate);
    }

    [Fact]
    public async Task CheckLatestAsync_500InternalServerError_ReturnsUnavailableWithoutThrowing()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));
        using HttpClient client = UpdateChecker.CreateHttpClient(handler);

        UpdateCheckOutcome outcome = await UpdateChecker.CheckLatestAsync(UpdateChecker.CurrentAppVersion, client);

        Assert.True(outcome.IsUnavailable);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{ json corrupto")]
    [InlineData("[]")]
    [InlineData("{}")]
    public async Task CheckLatestAsync_InvalidOrIncompleteJson_ReturnsUnavailableWithoutThrowing(string badJson)
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(badJson, Encoding.UTF8, "application/json")
            }));
        using HttpClient client = UpdateChecker.CreateHttpClient(handler);

        UpdateCheckOutcome outcome = await UpdateChecker.CheckLatestAsync(UpdateChecker.CurrentAppVersion, client);

        Assert.True(outcome.IsUnavailable);
    }

    [Fact]
    public async Task CheckLatestAsync_NetworkExceptionOrTimeout_ReturnsUnavailableWithoutThrowing()
    {
        using var netFailHandler = new StubHttpMessageHandler((_, _) =>
            throw new HttpRequestException("Sin conexión de red simulada"));
        using HttpClient netFailClient = UpdateChecker.CreateHttpClient(netFailHandler);

        UpdateCheckOutcome netOutcome = await UpdateChecker.CheckLatestAsync(UpdateChecker.CurrentAppVersion, netFailClient);
        Assert.True(netOutcome.IsUnavailable);

        using var timeoutHandler = new StubHttpMessageHandler((_, _) =>
            throw new TaskCanceledException("Timeout simulado"));
        using HttpClient timeoutClient = UpdateChecker.CreateHttpClient(timeoutHandler);

        UpdateCheckOutcome timeoutOutcome = await UpdateChecker.CheckLatestAsync(UpdateChecker.CurrentAppVersion, timeoutClient);
        Assert.True(timeoutOutcome.IsUnavailable);
    }

    // =========================================================================
    // 4. Ventana de 24 horas y persistencia de marca temporal
    // =========================================================================

    [Fact]
    public void ShouldAutoCheck_Enforces24HourWindowAndRespectsEnabledFlag()
    {
        DateTimeOffset now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        // Interruptor apagado -> nunca chequea automáticamente
        Assert.False(UpdateChecker.ShouldAutoCheck(checkUpdatesEnabled: false, lastCheckUtc: null, nowUtc: now));
        Assert.False(UpdateChecker.ShouldAutoCheck(checkUpdatesEnabled: false, lastCheckUtc: now.AddDays(-5), nowUtc: now));

        // Primera vez (sin marca previa) -> sí chequea
        Assert.True(UpdateChecker.ShouldAutoCheck(checkUpdatesEnabled: true, lastCheckUtc: null, nowUtc: now));

        // Menos de 24 h (23.9 h) -> no chequea
        Assert.False(UpdateChecker.ShouldAutoCheck(checkUpdatesEnabled: true, lastCheckUtc: now.AddHours(-23.9), nowUtc: now));

        // Exactamente 24 h y más -> sí chequea
        Assert.True(UpdateChecker.ShouldAutoCheck(checkUpdatesEnabled: true, lastCheckUtc: now.AddHours(-24.0), nowUtc: now));
        Assert.True(UpdateChecker.ShouldAutoCheck(checkUpdatesEnabled: true, lastCheckUtc: now.AddHours(-36.0), nowUtc: now));
    }

    [Fact]
    public void ReadAndWriteLastCheckUtc_RoundTripsTimestampAndHandlesMissingOrCorruptFiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"xh_upd_{Guid.NewGuid():N}");
        string stateFile = Path.Combine(tempDir, "last-update-check.txt");
        try
        {
            Assert.Null(UpdateChecker.ReadLastCheckUtc(stateFile));

            DateTimeOffset expected = new(2026, 12, 1, 3, 15, 42, TimeSpan.Zero);
            UpdateChecker.WriteLastCheckUtc(stateFile, expected);

            DateTimeOffset? loaded = UpdateChecker.ReadLastCheckUtc(stateFile);
            Assert.NotNull(loaded);
            Assert.Equal(expected, loaded!.Value);

            File.WriteAllText(stateFile, "no-es-una-fecha");
            Assert.Null(UpdateChecker.ReadLastCheckUtc(stateFile));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    // =========================================================================
    // 5. Aviso de primera vez, mapeo de Ajustes y cero timers residuales
    // =========================================================================

    [Fact]
    public void BuildFirstRunMessage_ReadsDynamicHotkeyInCompactSpanishFormat()
    {
        var defaultHotkey = new HotkeyModel { Modifiers = "Ctrl,Shift", Key = "Space" };
        Assert.Equal("Ctrl+Shift+Espacio", SettingsMapper.FormatHotkeyCompact(defaultHotkey));
        Assert.Equal(
            "Xhanni Haze está arriba: pasa el cursor por el borde superior o pulsa Ctrl+Shift+Espacio.",
            SettingsMapper.BuildFirstRunMessage(defaultHotkey));

        var customHotkey = new HotkeyModel { Modifiers = "Alt", Key = "D" };
        Assert.Equal("Alt+D", SettingsMapper.FormatHotkeyCompact(customHotkey));
        Assert.Equal(
            "Xhanni Haze está arriba: pasa el cursor por el borde superior o pulsa Alt+D.",
            SettingsMapper.BuildFirstRunMessage(customHotkey));
    }

    [Fact]
    public void SettingsModel_Defaults_And_CheckUpdatesMapper_WorkAsExpected()
    {
        var defaults = new SettingsModel();
        Assert.False(defaults.FirstRunShown);
        Assert.True(defaults.CheckUpdates);
        Assert.True(SettingsMapper.GetCheckUpdates(defaults));

        SettingsMapper.ApplyCheckUpdates(defaults, checkUpdates: false);
        Assert.False(defaults.CheckUpdates);
        Assert.False(SettingsMapper.GetCheckUpdates(defaults));

        SettingsMapper.ApplyCheckUpdates(defaults, checkUpdates: true);
        Assert.True(defaults.CheckUpdates);
        Assert.True(SettingsMapper.GetCheckUpdates(defaults));
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    [InlineData("high-contrast")]
    public void FirstRunCallout_RenderPreview_ProducesValidNonEmptyBitmapAcrossThemes(string mode)
    {
        ThemePalette theme = mode switch
        {
            "dark" => ThemeService.CreatePalette(useLightTheme: false, enableTransparency: true, highContrast: false, animationsEnabled: true),
            "light" => ThemeService.CreatePalette(useLightTheme: true, enableTransparency: true, highContrast: false, animationsEnabled: true),
            "high-contrast" => ThemeService.CreatePalette(useLightTheme: false, enableTransparency: false, highContrast: true, animationsEnabled: false),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        string msg = SettingsMapper.BuildFirstRunMessage(new HotkeyModel());
        using var callout = new FirstRunCallout();
        using Bitmap bmp = callout.RenderPreview(theme, msg, scale: 1f);

        Assert.True(bmp.Width > 200 && bmp.Height > 30);

        int visiblePixels = 0;
        for (int y = 0; y < bmp.Height; y++)
        {
            for (int x = 0; x < bmp.Width; x++)
            {
                if (bmp.GetPixel(x, y).A > 0) visiblePixels++;
            }
        }

        Assert.True(visiblePixels > 1000, $"FirstRunCallout en '{mode}' generó muy pocos píxeles ({visiblePixels}).");
        Assert.Equal(msg, callout.AccessibleName);
    }

    [Fact]
    public void UpdateChecker_And_HiddenCallout_LeaveZeroActiveTimers()
    {
        // UpdateChecker no debe definir ningún temporizador de fondo (WinForms, Threading ni Timers)
        FieldInfo[] fields = typeof(UpdateChecker).GetFields(AllStaticAndInstance);
        Assert.DoesNotContain(fields, f =>
            typeof(Timer).IsAssignableFrom(f.FieldType) ||
            typeof(System.Threading.Timer).IsAssignableFrom(f.FieldType) ||
            typeof(System.Timers.Timer).IsAssignableFrom(f.FieldType) ||
            typeof(PeriodicTimer).IsAssignableFrom(f.FieldType));

        // FirstRunCallout oculto / detenido: 0 timers activos y 0 animaciones corriendo
        using var callout = new FirstRunCallout();
        callout.StopAutoCloseTimer();
        Assert.False(callout.IsAnimating);

        var autoCloseTimer = (Timer)typeof(FirstRunCallout)
            .GetField("_autoCloseTimer", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(callout)!;
        Assert.False(autoCloseTimer.Enabled);
    }

    // =========================================================================
    // 6. Ícono oficial incrustado (AppIconLoader y directorio .ico)
    // =========================================================================

    [Fact]
    public void AppIconLoader_EmbeddedIcoExistsWithExpectedSixSizesAndLoadsValidIcons()
    {
        Assembly asm = typeof(AppIconLoader).Assembly;
        using Stream? stream = asm.GetManifestResourceStream(AppIconLoader.EmbeddedResourceName);
        Assert.NotNull(stream);

        using var ms = new MemoryStream();
        stream!.CopyTo(ms);
        byte[] bytes = ms.ToArray();
        Assert.True(bytes.Length > 6 + 6 * 16);

        // Cabecera ICO: Reserved = 0, Type = 1 (ICO), Count = 6
        ushort reserved = BitConverter.ToUInt16(bytes, 0);
        ushort type = BitConverter.ToUInt16(bytes, 2);
        ushort count = BitConverter.ToUInt16(bytes, 4);
        Assert.Equal((ushort)0, reserved);
        Assert.Equal((ushort)1, type);
        Assert.Equal((ushort)6, count);

        var sizes = new List<int>(count);
        for (int i = 0; i < count; i++)
        {
            int entryOffset = 6 + i * 16;
            int w = bytes[entryOffset] == 0 ? 256 : bytes[entryOffset];
            int h = bytes[entryOffset + 1] == 0 ? 256 : bytes[entryOffset + 1];
            uint sizeInBytes = BitConverter.ToUInt32(bytes, entryOffset + 8);
            uint dataOffset = BitConverter.ToUInt32(bytes, entryOffset + 12);

            Assert.Equal(w, h);
            Assert.True(sizeInBytes > 0);
            Assert.True(dataOffset + sizeInBytes <= bytes.Length);
            sizes.Add(w);
        }

        sizes.Sort();
        Assert.Equal(new[] { 16, 24, 32, 48, 64, 256 }, sizes.ToArray());

        using Icon smallIcon = AppIconLoader.LoadSmallIcon();
        using Icon windowIcon = AppIconLoader.LoadWindowIcon();
        using Icon icon32 = AppIconLoader.LoadIcon(new Size(32, 32));

        Assert.True(smallIcon.Width > 0 && smallIcon.Height > 0);
        Assert.True(windowIcon.Width > 0 && windowIcon.Height > 0);
        Assert.Equal(32, icon32.Width);
        Assert.Equal(32, icon32.Height);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _handler(request, cancellationToken);
    }
}
