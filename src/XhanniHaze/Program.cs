using XhanniHaze.Services;

namespace XhanniHaze;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        if (args.Any(a => string.Equals(a, "--install-autostart", StringComparison.OrdinalIgnoreCase)))
        {
            using var setupConfig = new ConfigService();
            (bool ok, string message) = StartupService.Apply(
                setupConfig.Current.Settings.Startup, Application.ExecutablePath);
            WriteSetupLog(ok ? "OK: " + message : "ERROR: " + message);
            return;
        }

        using var mutex = new Mutex(true, @"Local\XhanniHaze_SingleInstance", out bool createdNew);
        bool updated = args.Any(a => string.Equals(a, SelfUpdater.UpdatedArg, StringComparison.OrdinalIgnoreCase));
        if (!createdNew && !(updated && WaitForPreviousInstance(mutex)))
            return; // ya hay una instancia en esta sesión
        if (updated)
            _ = Task.Run(() => SelfUpdater.CleanupOldAsync(Application.ExecutablePath));

        using var config = new ConfigService();
        Application.Run(new AppContext(config));
    }

    /// <summary>Tras actualizar, la versión anterior tarda un momento en cerrarse y soltar el mutex.</summary>
    private static bool WaitForPreviousInstance(Mutex mutex)
    {
        try
        {
            return mutex.WaitOne(TimeSpan.FromSeconds(15));
        }
        catch (AbandonedMutexException)
        {
            return true; // la anterior salió sin soltarlo: el mutex ya es nuestro
        }
    }

    private static void WriteSetupLog(string line)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XhanniHaze");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "autostart.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
        }
        catch
        {
            // Instalación silenciosa: sin ventanas ni errores visibles.
        }
    }
}
