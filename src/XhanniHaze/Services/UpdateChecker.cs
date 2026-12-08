using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace XhanniHaze.Services;

public enum UpdateCheckStatus
{
    UpToDate,
    UpdateAvailable,
    Unavailable
}

public readonly record struct UpdateCheckOutcome(
    UpdateCheckStatus Status,
    string DisplayTag,
    string ReleaseUrl)
{
    public bool IsUpToDate => Status == UpdateCheckStatus.UpToDate;
    public bool IsUpdateAvailable => Status == UpdateCheckStatus.UpdateAvailable;
    public bool IsUnavailable => Status == UpdateCheckStatus.Unavailable;

    /// <summary>Assets de la versión: nombre → browser_download_url (solo con UpdateAvailable).</summary>
    public IReadOnlyDictionary<string, string>? Assets { get; init; }

    public static UpdateCheckOutcome UpToDate()
        => new(UpdateCheckStatus.UpToDate, string.Empty, string.Empty);

    public static UpdateCheckOutcome Unavailable()
        => new(UpdateCheckStatus.Unavailable, string.Empty, string.Empty);

    public static UpdateCheckOutcome UpdateAvailable(string displayTag, string releaseUrl)
        => new(UpdateCheckStatus.UpdateAvailable, displayTag, releaseUrl);
}

/// <summary>
/// Comprobación puntual de versiones públicas en GitHub Releases (solo lectura HTTPS,
/// sin telemetría y sin temporizadores en segundo plano; la descarga la hace SelfUpdater solo con clic del usuario).
/// </summary>
public static class UpdateChecker
{
    public const string CurrentAppVersion = "1.2.0";
    public const string LatestReleaseApiUrl = "https://api.github.com/repos/Xanssj/XhanniHaze/releases/latest";
    public const string FallbackReleasePageUrl = "https://github.com/Xanssj/XhanniHaze/releases/latest";
    public const string AllowedReleasePathPrefix = "/Xanssj/XhanniHaze/releases";
    public const string UserAgentValue = "XhanniHaze/" + CurrentAppVersion;
    public const string AcceptHeaderValue = "application/vnd.github+json";

    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan AutoCheckInterval = TimeSpan.FromHours(24);

    /// <summary>
    /// Parsea una etiqueta de versión estable (con prefijo opcional 'v'/'V') y la normaliza
    /// a 3 componentes (Major, Minor, Build >= 0). Rechaza sufijos pre-release/build o valores no numéricos.
    /// </summary>
    public static bool TryParseReleaseVersion(string? raw, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(raw)) return false;

        ReadOnlySpan<char> span = raw.AsSpan().Trim();
        if (span.Length == 0) return false;

        if (span[0] is 'v' or 'V')
            span = span[1..];

        if (span.Length == 0) return false;

        // Rechaza pre-release (-beta, -rc1), build metadata (+meta) o cualquier carácter fuera de [0-9.]
        for (int i = 0; i < span.Length; i++)
        {
            char ch = span[i];
            if (ch != '.' && (ch < '0' || ch > '9'))
                return false;
        }

        string normalizedText = span.ToString();
        string[] parts = normalizedText.Split('.');
        if (parts.Length is < 2 or > 3)
            return false;

        if (!TryParseNonNegativeInt(parts[0], out int major)) return false;
        if (!TryParseNonNegativeInt(parts[1], out int minor)) return false;

        int build = 0;
        if (parts.Length == 3 && !TryParseNonNegativeInt(parts[2], out build))
            return false;

        version = new Version(major, minor, build);
        return true;
    }

    /// <summary>Devuelve true únicamente cuando ambas versiones son válidas y candidateTag &gt; currentVersion.</summary>
    public static bool IsNewerVersion(string? currentVersion, string? candidateTag)
    {
        if (!TryParseReleaseVersion(currentVersion, out Version current)) return false;
        if (!TryParseReleaseVersion(candidateTag, out Version candidate)) return false;
        return candidate > current;
    }

    /// <summary>
    /// Valida que la URL sea estrictamente HTTPS bajo https://github.com/Xanssj/XhanniHaze/releases.
    /// </summary>
    public static bool IsSafeReleaseUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;

        string trimmed = url.Trim();
        foreach (char ch in trimmed)
        {
            if (char.IsControl(ch)) return false;
        }

        if (trimmed.Contains("..", StringComparison.Ordinal)) return false;
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri)) return false;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase)) return false;
        if (!uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo)) return false;

        string path = uri.AbsolutePath;
        if (string.Equals(path, AllowedReleasePathPrefix, StringComparison.OrdinalIgnoreCase))
            return true;

        return path.StartsWith(AllowedReleasePathPrefix + "/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Evalúa la respuesta JSON de GitHub Releases (/releases/latest) de forma pura y sin efectos secundarios.
    /// </summary>
    public static UpdateCheckOutcome EvaluateReleaseJson(string currentVersion, string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return UpdateCheckOutcome.Unavailable();

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return UpdateCheckOutcome.Unavailable();

            if (root.TryGetProperty("draft", out JsonElement draftProp) &&
                draftProp.ValueKind == JsonValueKind.True)
            {
                return UpdateCheckOutcome.UpToDate();
            }

            if (root.TryGetProperty("prerelease", out JsonElement preProp) &&
                preProp.ValueKind == JsonValueKind.True)
            {
                return UpdateCheckOutcome.UpToDate();
            }

            if (!root.TryGetProperty("tag_name", out JsonElement tagProp) ||
                tagProp.ValueKind != JsonValueKind.String)
            {
                return UpdateCheckOutcome.Unavailable();
            }

            string? tagName = tagProp.GetString();
            if (!IsNewerVersion(currentVersion, tagName) ||
                !TryParseReleaseVersion(tagName, out Version parsedVersion))
            {
                return UpdateCheckOutcome.UpToDate();
            }

            string displayTag = $"v{parsedVersion.Major}.{parsedVersion.Minor}.{parsedVersion.Build}";

            string? htmlUrl = null;
            if (root.TryGetProperty("html_url", out JsonElement urlProp) &&
                urlProp.ValueKind == JsonValueKind.String)
            {
                htmlUrl = urlProp.GetString();
            }

            string safeUrl = IsSafeReleaseUrl(htmlUrl) ? htmlUrl!.Trim() : FallbackReleasePageUrl;
            var assets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("assets", out JsonElement assetsProp) &&
                assetsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement asset in assetsProp.EnumerateArray())
                {
                    if (asset.ValueKind == JsonValueKind.Object &&
                        asset.TryGetProperty("name", out JsonElement nameProp) &&
                        nameProp.ValueKind == JsonValueKind.String &&
                        asset.TryGetProperty("browser_download_url", out JsonElement dlProp) &&
                        dlProp.ValueKind == JsonValueKind.String &&
                        IsSafeReleaseUrl(dlProp.GetString()))
                    {
                        assets[nameProp.GetString()!] = dlProp.GetString()!.Trim();
                    }
                }
            }
            return UpdateCheckOutcome.UpdateAvailable(displayTag, safeUrl) with { Assets = assets };
        }
        catch (JsonException)
        {
            return UpdateCheckOutcome.Unavailable();
        }
    }

    /// <summary>Determina si corresponde ejecutar el chequeo automático al iniciar (máximo una vez cada 24 h).</summary>
    public static bool ShouldAutoCheck(bool checkUpdatesEnabled, DateTimeOffset? lastCheckUtc, DateTimeOffset nowUtc)
    {
        if (!checkUpdatesEnabled) return false;
        if (lastCheckUtc is null) return true;
        return (nowUtc - lastCheckUtc.Value) >= AutoCheckInterval;
    }

    public static DateTimeOffset? ParseTimestampUtc(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (DateTimeOffset.TryParse(
                raw.Trim(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out DateTimeOffset dto))
        {
            return dto;
        }
        return null;
    }

    public static DateTimeOffset? ReadLastCheckUtc(string filePath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return null;
            string text = File.ReadAllText(filePath);
            return ParseTimestampUtc(text);
        }
        catch
        {
            return null;
        }
    }

    public static void WriteLastCheckUtc(string filePath, DateTimeOffset timestampUtc)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(filePath)) return;
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(filePath, timestampUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        }
        catch
        {
            // Fallo de escritura local no crítico.
        }
    }

    public static string ResolveDefaultStateFilePath()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "XhanniHaze", "last-update-check.txt");
    }

    public static HttpClient CreateHttpClient(HttpMessageHandler? handler = null, bool disposeHandler = true)
    {
        HttpMessageHandler effectiveHandler = handler ?? new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 3,
            ConnectTimeout = RequestTimeout
        };

        var client = new HttpClient(effectiveHandler, disposeHandler)
        {
            Timeout = RequestTimeout
        };
        client.DefaultRequestHeaders.Clear();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgentValue);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(AcceptHeaderValue));
        return client;
    }

    public static async Task<UpdateCheckOutcome> CheckLatestAsync(
        string currentVersion = CurrentAppVersion,
        CancellationToken cancellationToken = default)
    {
        using HttpClient client = CreateHttpClient();
        return await CheckLatestAsync(currentVersion, client, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<UpdateCheckOutcome> CheckLatestAsync(
        string currentVersion,
        HttpClient httpClient,
        CancellationToken cancellationToken = default)
    {
        if (httpClient is null) return UpdateCheckOutcome.Unavailable();

        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, LatestReleaseApiUrl);
            using HttpResponseMessage response = await httpClient
                .SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return UpdateCheckOutcome.UpToDate();

            if (response.StatusCode != HttpStatusCode.OK)
                return UpdateCheckOutcome.Unavailable();

            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return EvaluateReleaseJson(currentVersion, json);
        }
        catch
        {
            return UpdateCheckOutcome.Unavailable();
        }
    }

    private static bool TryParseNonNegativeInt(string segment, out int value)
    {
        value = 0;
        if (string.IsNullOrEmpty(segment)) return false;
        return int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 0;
    }
}
