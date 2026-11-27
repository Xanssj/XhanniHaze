using System.Diagnostics;
using XhanniHaze.Model;

namespace XhanniHaze.Services;

public static class Launcher
{
    /// <summary>
    /// Construye de forma segura el <see cref="ProcessStartInfo"/> para ejecutar una ruta o script,
    /// sin invocar <c>cmd.exe /c</c> ni concatenar rutas en un string de argumentos.
    /// </summary>
    public static ProcessStartInfo BuildStartInfo(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("La ruta no puede estar vacía.", nameof(path));

        string expanded = Environment.ExpandEnvironmentVariables(path);
        string ext = Path.GetExtension(expanded).ToLowerInvariant();
        string workingDirectory = Path.GetDirectoryName(expanded) ?? string.Empty;

        if (ext == ".ps1")
        {
            var psi = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false,
                WorkingDirectory = workingDirectory
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-File");
            psi.ArgumentList.Add(expanded);
            return psi;
        }

        // .bat, .cmd y cualquier otro archivo: ShellExecute directo sobre la ruta, sin inyección.
        return new ProcessStartInfo(expanded)
        {
            UseShellExecute = true,
            WorkingDirectory = workingDirectory
        };
    }

    /// <summary>
    /// Construye de forma segura el <see cref="ProcessStartInfo"/> para un elemento del menú,
    /// o <c>null</c> si no corresponde ejecutar nada (separador o ruta vacía).
    /// </summary>
    public static ProcessStartInfo? BuildStartInfo(MenuItemModel item)
    {
        if (item is null || item.Type == ItemType.Separator) return null;

        string path = Environment.ExpandEnvironmentVariables(item.Path ?? string.Empty);
        if (string.IsNullOrWhiteSpace(path)) return null;

        return item.Type switch
        {
            ItemType.Folder => new ProcessStartInfo(path)
            {
                UseShellExecute = true
            },
            ItemType.Command => BuildStartInfo(path),
            _ => new ProcessStartInfo(path)
            {
                Arguments = item.Arguments ?? string.Empty,
                UseShellExecute = true
            }
        };
    }

    public static bool Activate(MenuItemModel item)
    {
        ProcessStartInfo? startInfo = BuildStartInfo(item);
        if (startInfo is null) return false;

        try
        {
            if (item.Type == ItemType.Folder && !Directory.Exists(startInfo.FileName))
                return false;

            Process.Start(startInfo);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void OpenText(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            var psi = new ProcessStartInfo("notepad.exe")
            {
                UseShellExecute = false
            };
            psi.ArgumentList.Add(path);
            Process.Start(psi);
        }
        catch
        {
            // Notepad no disponible: no es crítico.
        }
    }

    public static MenuItemModel FromFile(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path).ToLowerInvariant();
        ItemType type = Directory.Exists(path) ? ItemType.Folder : ext switch
        {
            ".lnk" => ItemType.Lnk,
            ".url" => ItemType.Url,
            ".cmd" or ".bat" or ".ps1" => ItemType.Command,
            _ => ItemType.Exe
        };

        return new MenuItemModel
        {
            Type = type,
            Name = string.IsNullOrWhiteSpace(name) ? path : name,
            Path = path,
            Expand = type == ItemType.Folder,
            Icon = type == ItemType.Folder ? "D" : string.Empty
        };
    }
}
