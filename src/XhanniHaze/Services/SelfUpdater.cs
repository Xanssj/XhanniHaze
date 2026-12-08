using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace XhanniHaze.Services;

/// <summary>
/// Actualización desde la app, solo cuando el usuario la pide: descarga el .exe de la misma
/// variante desde GitHub Releases, lo verifica contra SHA256SUMS.txt y reemplaza el .exe actual.
/// Si algo falla, el .exe original queda en su lugar.
/// </summary>
internal static class SelfUpdater
{
    public const string SumsFileName = "SHA256SUMS.txt";
    public const string UpdatedArg = "--updated";
    private const string OldSuffix = ".old";

    /// <summary>El autocontenido trae el runtime dentro: CoreLib no viene de la carpeta compartida de .NET.</summary>
    public static bool IsSelfContained()
    {
        // En el ligero CoreLib viene de la carpeta compartida de .NET (Location con ruta); en el
        // autocontenido de un solo archivo va embebido y Location es "": justo lo que se quiere distinguir.
#pragma warning disable IL3000
        string coreLib = typeof(object).Assembly.Location;
#pragma warning restore IL3000
        return string.IsNullOrEmpty(coreLib)
               || coreLib.StartsWith(System.AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Nombre del asset que publica release.yml para esta variante (displayTag = "v1.2.0").</summary>
    public static string ExpectedAssetName(string displayTag, bool selfContained)
        => $"XhanniHaze-{displayTag.TrimStart('v', 'V')}-win-x64{(selfContained ? "" : "-ligero")}.exe";

    /// <summary>Busca el hash de un archivo en el formato "hash  nombre" de SHA256SUMS.txt.</summary>
    public static string? FindHash(string sums, string fileName)
    {
        foreach (string rawLine in sums.Split('\n'))
        {
            string[] parts = rawLine.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) continue;
            string name = parts[1].Trim().TrimStart('*');
            if (!string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase)) continue;
            string hash = parts[0].Trim();
            return hash.Length == 64 && hash.All(Uri.IsHexDigit) ? hash.ToLowerInvariant() : null;
        }
        return null;
    }

    public static bool HashMatches(string filePath, string expectedHex)
    {
        using FileStream stream = File.OpenRead(filePath);
        string actual = Convert.ToHexString(SHA256.HashData(stream));
        return string.Equals(actual, expectedHex, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Descarga y verifica. Devuelve la ruta del .exe verificado o un mensaje de error para el usuario.</summary>
    public static async Task<(string? File, string? Error)> DownloadAsync(
        UpdateCheckOutcome outcome, bool selfContained, CancellationToken ct)
    {
        string assetName = ExpectedAssetName(outcome.DisplayTag, selfContained);
        IReadOnlyDictionary<string, string> assets = outcome.Assets ?? new Dictionary<string, string>();
        if (!assets.TryGetValue(assetName, out string? exeUrl) || !UpdateChecker.IsSafeReleaseUrl(exeUrl) ||
            !assets.TryGetValue(SumsFileName, out string? sumsUrl) || !UpdateChecker.IsSafeReleaseUrl(sumsUrl))
        {
            return (null, "Esta versión no trae el archivo para actualizar. Descárgala desde la página.");
        }

        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XhanniHaze", "update");
        string target = Path.Combine(dir, assetName);
        try
        {
            Directory.CreateDirectory(dir);
            using HttpClient client = UpdateChecker.CreateHttpClient();
            client.Timeout = TimeSpan.FromMinutes(10);
            client.DefaultRequestHeaders.Accept.Clear();
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));

            string sums = await client.GetStringAsync(sumsUrl, ct).ConfigureAwait(false);
            string? expected = FindHash(sums, assetName);
            if (expected == null)
                return (null, "La versión nueva no trae su huella SHA-256. No se instaló nada.");

            using (HttpResponseMessage response = await client
                       .GetAsync(exeUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                await using FileStream file = File.Create(target);
                await response.Content.CopyToAsync(file, ct).ConfigureAwait(false);
            }

            if (!HashMatches(target, expected))
            {
                TryDelete(target);
                return (null, "La descarga no es válida, no se instaló nada.");
            }
            return (target, null);
        }
        catch (Exception ex)
        {
            TryDelete(target);
            DebugLog.Write("Update download error: " + ex.Message);
            return (null, "No se pudo descargar la actualización. Inténtalo más tarde.");
        }
    }

    /// <summary>
    /// Un .exe en uso no se puede sobrescribir pero sí renombrar: actual → .old, nuevo → actual,
    /// y se lanza el nuevo. Si algo falla se deshace y el original sigue funcionando.
    /// </summary>
    public static string? InstallAndLaunch(string newFile, string exePath)
    {
        string oldPath = exePath + OldSuffix;
        bool renamed = false;
        try
        {
            TryDelete(oldPath);
            File.Move(exePath, oldPath);
            renamed = true;
            File.Move(newFile, exePath);
            Process.Start(new ProcessStartInfo(exePath, UpdatedArg) { UseShellExecute = false });
            return null;
        }
        catch (Exception ex)
        {
            DebugLog.Write("Update install error: " + ex.Message);
            if (renamed)
            {
                try
                {
                    if (File.Exists(exePath)) File.Delete(exePath);
                    File.Move(oldPath, exePath);
                }
                catch (Exception rollback)
                {
                    DebugLog.Write("Update rollback error: " + rollback.Message);
                }
            }
            return ex is UnauthorizedAccessException or IOException
                ? "No se puede escribir en la carpeta de Xhanni Haze. Descarga la versión nueva desde la página."
                : "No se pudo instalar la actualización. Sigues con la versión actual.";
        }
    }

    /// <summary>Tras actualizar, el .exe viejo puede seguir abierto unos segundos: se reintenta.</summary>
    public static async Task CleanupOldAsync(string exePath)
    {
        string oldPath = exePath + OldSuffix;
        for (int i = 0; i < 10 && File.Exists(oldPath); i++)
        {
            TryDelete(oldPath);
            if (File.Exists(oldPath)) await Task.Delay(1000).ConfigureAwait(false);
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
