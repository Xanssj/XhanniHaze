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
        if (!createdNew) return; // ya hay una instancia en esta sesión

        using var config = new ConfigService();
        Application.Run(new AppContext(config));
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
