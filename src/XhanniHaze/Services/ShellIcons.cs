using System.Drawing;
using System.Runtime.InteropServices;

namespace XhanniHaze.Services;

/// <summary>
/// Extrae iconos del Shell de Windows sin la flecha de acceso directo y los cachea.
/// Para tamaños mayores a 32 px usa la lista de imágenes SHIL_EXTRALARGE (48×48) para mayor nitidez.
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

    [ComImport]
    [Guid("46EB5926-582E-4017-9FDF-E8998DAA0950")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IImageList
    {
        int Add(IntPtr hbmImage, IntPtr hbmMask, ref int pi);
        int ReplaceIcon(int i, IntPtr hicon, ref int pi);
        int SetOverlayImage(int iImage, int iOverlay);
        int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);
        int AddMasked(IntPtr hbmImage, int crMask, ref int pi);
        int Draw(IntPtr pimldp);
        int Remove(int i);
        int GetIcon(int i, int flags, ref IntPtr picon);
    }

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_SYSICONINDEX = 0x000004000;
    private const uint SHGFI_LARGEICON = 0x000000000;
    private const uint SHGFI_SMALLICON = 0x000000001;
    private const int SHIL_EXTRALARGE = 0x2; // 48x48
    private const int ILD_TRANSPARENT = 0x00000001;
    private static readonly Guid IidImageList = new("46EB5926-582E-4017-9FDF-E8998DAA0950");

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
        if (sizePx > 32)
        {
            Bitmap? extraLarge = TryExtractExtraLarge(path);
            if (extraLarge != null) return extraLarge;
        }

        // Sin SHGFI_ADDOVERLAYS: no se dibuja la flecha de acceso directo sobre el icono.
        var info = new ShellFileInfo();
        uint flags = SHGFI_ICON | (sizePx <= 16 ? SHGFI_SMALLICON : SHGFI_LARGEICON);
        IntPtr result = SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<ShellFileInfo>(), flags);
        if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;

        return BitmapFromHIcon(info.hIcon);
    }

    private static Bitmap? TryExtractExtraLarge(string path)
    {
        var info = new ShellFileInfo();
        IntPtr result = SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<ShellFileInfo>(), SHGFI_SYSICONINDEX);
        if (result == IntPtr.Zero) return null;

        IImageList? imageList = null;
        try
        {
            Guid iid = IidImageList;
            if (SHGetImageList(SHIL_EXTRALARGE, ref iid, out imageList) != 0 || imageList == null)
                return null;

            IntPtr hIcon = IntPtr.Zero;
            if (imageList.GetIcon(info.iIcon, ILD_TRANSPARENT, ref hIcon) != 0 || hIcon == IntPtr.Zero)
                return null;

            return BitmapFromHIcon(hIcon);
        }
        catch
        {
            return null;
        }
        finally
        {
            if (imageList != null && Marshal.IsComObject(imageList))
                Marshal.ReleaseComObject(imageList);
        }
    }

    private static Bitmap? BitmapFromHIcon(IntPtr hIcon)
    {
        try
        {
            using Icon icon = Icon.FromHandle(hIcon);
            return icon.ToBitmap();
        }
        catch
        {
            return null;
        }
        finally
        {
            // Icon.FromHandle no es propietario del handle: debemos liberarlo nosotros.
            DestroyIcon(hIcon);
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
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes,
        ref ShellFileInfo psfi, uint cbFileInfo, uint uFlags);

    [DllImport("shell32.dll", EntryPoint = "#727")]
    private static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList? ppv);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
