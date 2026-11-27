using System.Drawing;
using System.Runtime.InteropServices;

namespace XhanniHaze.Services;

/// <summary>
/// Extrae iconos del Shell de Windows y los cachea. Solo se piden los iconos visibles,
/// de modo que el scroll no hace trabajo de disco ni de Shell por cada celda ya vista.
/// </summary>
internal sealed class ShellIcons : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_LARGEICON = 0x000000000;
    private const uint SHGFI_SMALLICON = 0x000000001;
    private const uint SHGFI_ADDOVERLAYS = 0x000000020;

    private readonly Dictionary<string, Bitmap?> _cache = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    /// <summary>Devuelve el icono en el tamaño pedido, o null si el Shell no lo proporciona.</summary>
    public Bitmap? Get(string? path, int sizePx)
    {
        if (_disposed || string.IsNullOrWhiteSpace(path)) return null;

        string normalized = Normalize(path);
        string key = $"{sizePx}|{normalized}";
        if (_cache.TryGetValue(key, out Bitmap? cached)) return cached;

        Bitmap? result = Extract(normalized, sizePx);
        _cache[key] = result;
        return result;
    }

    /// <summary>Libera todos los bitmaps cacheados.</summary>
    public void Clear()
    {
        foreach (Bitmap? bitmap in _cache.Values) bitmap?.Dispose();
        _cache.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        Clear();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    private static Bitmap? Extract(string path, int sizePx)
    {
        var info = new ShellFileInfo();
        uint flags = SHGFI_ICON | SHGFI_ADDOVERLAYS | (sizePx <= 16 ? SHGFI_SMALLICON : SHGFI_LARGEICON);
        int result = SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<ShellFileInfo>(), flags);
        if (result == 0 || info.hIcon == IntPtr.Zero) return null;

        try
        {
            using Icon icon = Icon.FromHandle(info.hIcon);
            return icon.ToBitmap();
        }
        catch
        {
            return null;
        }
        finally
        {
            // Icon.FromHandle no es propietario del handle: debemos liberarlo nosotros.
            DestroyIcon(info.hIcon);
        }
    }

    private static string Normalize(string path)
    {
        try
        {
            string expanded = Environment.ExpandEnvironmentVariables(path);
            return Path.GetFullPath(expanded);
        }
        catch
        {
            return path;
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetFileInfo(string pszPath, uint dwFileAttributes,
        ref ShellFileInfo psfi, uint cbFileInfo, uint uFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
