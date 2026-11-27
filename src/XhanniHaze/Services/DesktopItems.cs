using XhanniHaze.Model;

namespace XhanniHaze.Services;

/// <summary>Lee únicamente los elementos reales presentes en el escritorio.</summary>
internal static class DesktopItems
{
    public static List<MenuItemModel> Scan() => ScanFolders(DesktopFolders());

    internal static List<MenuItemModel> ScanFolders(IEnumerable<string> folders)
    {
        var result = new List<MenuItemModel>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string folder in folders)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                continue;

            try
            {
                foreach (string path in Directory.EnumerateDirectories(folder)) Add(path);
                foreach (string path in Directory.EnumerateFiles(folder))
                {
                    if (string.Equals(Path.GetFileName(path), "desktop.ini", StringComparison.OrdinalIgnoreCase))
                        continue;
                    Add(path);
                }
            }
            catch
            {
                // Carpeta no accesible: se ignoran sus elementos.
            }
        }

        result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return result;

        void Add(string path)
        {
            try
            {
                FileAttributes attributes = File.GetAttributes(path);
                if ((attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) return;

                string key = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
                if (!seen.Add(key)) return;
                result.Add(Launcher.FromFile(path));
            }
            catch
            {
                // Elemento desaparecido o sin permisos: se omite.
            }
        }
    }

    private static IEnumerable<string> DesktopFolders()
    {
        foreach (Environment.SpecialFolder folder in new[]
                 {
                     Environment.SpecialFolder.DesktopDirectory,
                     Environment.SpecialFolder.CommonDesktopDirectory
                 })
        {
            string path = Environment.GetFolderPath(folder);
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                yield return path;
        }
    }
}
