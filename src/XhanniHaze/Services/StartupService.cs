using System.Diagnostics;
using Microsoft.Win32;
using XhanniHaze.Model;

namespace XhanniHaze.Services;

/// <summary>
/// Arranque automático: HKCU\Run (sin admin) o Programador de tareas ONLOGON.
/// Al cambiar de modo se desinstalan los otros (incluidas entradas heredadas de CleanDesk)
/// para evitar arranques duplicados.
/// </summary>
internal static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string ValueName = "XhanniHaze";
    internal const string TaskName = "XhanniHaze";
    internal const string LegacyValueName = "CleanDesk";
    internal const string LegacyTaskName = "CleanDesk";

    public static (bool Ok, string Message) Apply(StartupMode mode, string exePath)
    {
        RemoveRegistry();
        RemoveTask();

        return mode switch
        {
            StartupMode.Registry => InstallRegistry(exePath),
            StartupMode.Task => InstallTask(exePath),
            _ => (true, "Arranque automático desactivado")
        };
    }

    /// <summary>
    /// La config trae "registry" por defecto pero nadie lo instalaba la primera vez, y al mover o
    /// actualizar el .exe la entrada apuntaba a otra ruta. Se comprueba en cada arranque.
    /// </summary>
    public static void EnsureInstalled(StartupMode mode, string exePath)
    {
        if (mode == StartupMode.None || IsInstalled(mode, exePath)) return;
        (bool ok, string message) = Apply(mode, exePath);
        DebugLog.Write($"Autostart reparado ({mode}): {ok} {message}");
    }

    internal static string CommandFor(string exePath) => $"\"{exePath}\" --minimized";

    private static bool IsInstalled(StartupMode mode, string exePath)
    {
        if (mode == StartupMode.Registry)
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, false);
                return string.Equals(key?.GetValue(ValueName) as string, CommandFor(exePath),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        (int code, string output) = RunSchTasks("/Query", "/TN", TaskName, "/XML");
        return code == 0 && output.Contains(exePath, StringComparison.OrdinalIgnoreCase);
    }

    private static (bool Ok, string Message) InstallRegistry(string exePath)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (key == null) return (false, "No se pudo abrir HKCU\\Run");
            key.SetValue(ValueName, CommandFor(exePath), RegistryValueKind.String);
            return (true, "Inicio con Windows activado (registro de usuario)");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static void RemoveRegistry()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, true);
            key?.DeleteValue(ValueName, false);
            key?.DeleteValue(LegacyValueName, false);
        }
        catch
        {
            // ignorar
        }
    }

    private static (bool Ok, string Message) InstallTask(string exePath)
    {
        (int code, string output) = RunSchTasks(
            "/Create",
            "/TN", TaskName,
            "/TR", CommandFor(exePath),
            "/SC", "ONLOGON",
            "/RL", "LIMITED",
            "/F");
        return code == 0
            ? (true, "Inicio con Windows activado (tarea programada)")
            : (false, $"No se pudo crear la tarea: {output.Trim()}");
    }

    private static void RemoveTask()
    {
        RunSchTasks("/Delete", "/TN", TaskName, "/F");
        RunSchTasks("/Delete", "/TN", LegacyTaskName, "/F");
    }

    private static (int Code, string Output) RunSchTasks(params string[] arguments)
    {
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (string arg in arguments)
                psi.ArgumentList.Add(arg);

            using Process? process = Process.Start(psi);
            if (process == null) return (-1, "schtasks.exe no disponible");

            string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit(5000);
            return (process.ExitCode, output);
        }
        catch (Exception ex)
        {
            return (-1, ex.Message);
        }
    }
}
