namespace XhanniHaze.Services;

/// <summary>Log opcional: se activa con XHANNIHAZE_DEBUG=1. No escribe nada por defecto.</summary>
internal static class DebugLog
{
    private static readonly bool Enabled =
        string.Equals(Environment.GetEnvironmentVariable("XHANNIHAZE_DEBUG"), "1", StringComparison.Ordinal);

    private static readonly string Path = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "XhanniHaze", "debug.log");

    public static void Write(string message)
    {
        if (!Enabled) return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            File.AppendAllText(Path, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch
        {
            // El diagnóstico nunca debe afectar al funcionamiento.
        }
    }
}
