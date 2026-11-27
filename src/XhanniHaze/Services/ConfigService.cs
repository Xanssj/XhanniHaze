using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Forms;
using XhanniHaze.Model;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze.Services;

/// <summary>
/// Config JSON en %LOCALAPPDATA%\XhanniHaze\config.json, con modo portátil
/// (config.json junto al exe). Recarga en caliente con debounce de 300 ms.
/// </summary>
public sealed class ConfigService : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) }
    };

    private readonly FileSystemWatcher? _watcher;
    private readonly Timer _debounce = new() { Interval = 300 };
    private readonly Control? _invoker;
    private bool _disposed;

    public string Path { get; }
    public AppConfig Current { get; private set; }
    public string? LastError { get; private set; }

    public event Action? Changed;

    public ConfigService()
        : this(ResolvePath(), enableWatcher: true)
    {
    }

    internal ConfigService(string configPath, bool enableWatcher = true)
    {
        Path = configPath;
        Current = LoadFromFileSafe(Path) ?? ConfigDefaults.Create();

        if (!File.Exists(Path)) Save();

        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            Reload();
        };

        if (enableWatcher)
        {
            // Fuerza la creación del HWND en el hilo de la interfaz para que InvokeRequired
            // sea true cuando FileSystemWatcher notifique desde el threadpool.
            _invoker = new Control();
            _ = _invoker.Handle;

            try
            {
                string? directory = System.IO.Path.GetDirectoryName(Path);
                string fileName = System.IO.Path.GetFileName(Path);
                if (!string.IsNullOrEmpty(directory) && !string.IsNullOrEmpty(fileName))
                {
                    Directory.CreateDirectory(directory);
                    _watcher = new FileSystemWatcher(directory, fileName)
                    {
                        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
                    };
                    _watcher.Changed += OnFileChanged;
                    _watcher.Created += OnFileChanged;
                    _watcher.Renamed += OnFileChanged;
                    _watcher.EnableRaisingEvents = true;
                }
            }
            catch
            {
                // Sistemas sin watcher: se puede recargar manualmente desde la bandeja.
            }
        }
    }

    private void OnFileChanged(object sender, FileSystemEventArgs e)
    {
        if (_disposed || _invoker is null) return;

        try
        {
            if (_invoker.IsDisposed || !_invoker.IsHandleCreated) return;

            if (_invoker.InvokeRequired)
                _invoker.BeginInvoke(new Action(RestartDebounce));
            else
                RestartDebounce();
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void RestartDebounce()
    {
        if (_disposed) return;
        _debounce.Stop();
        _debounce.Start();
    }

    public void Reload()
    {
        try
        {
            AppConfig? loaded = LoadFromFile(Path);
            if (loaded is null) return;
            Current = loaded;
            LastError = null;
            Changed?.Invoke();
        }
        catch (Exception ex)
        {
            LastError = ex.Message; // conserva la última configuración válida
        }
    }

    public void Save()
    {
        try
        {
            if (_watcher != null) _watcher.EnableRaisingEvents = false;
            string? directory = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            File.WriteAllText(Path, Serialize(Current));
            LastError = null;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
        }
        finally
        {
            if (_watcher != null && !_disposed) _watcher.EnableRaisingEvents = true;
        }
    }

    public static AppConfig? Parse(string json)
    {
        AppConfig? config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
        if (config == null) return null;

        config.Settings ??= new SettingsModel();
        config.Settings.Hotkey ??= new HotkeyModel();
        config.Settings.Fullscreen ??= new FullscreenModel();
        config.Categories ??= new List<CategoryModel>();
        foreach (CategoryModel category in config.Categories)
            category.Items ??= new List<MenuItemModel>();
        return config;
    }

    public static AppConfig? LoadFromFile(string path)
    {
        if (!File.Exists(path)) return null;
        string json = File.ReadAllText(path);
        return Parse(json);
    }

    public static string Serialize(AppConfig config)
        => JsonSerializer.Serialize(config, JsonOptions);

    /// <summary>
    /// Copia la configuración heredada de CleanDesk si existe y aún no existe la de Xhanni Haze.
    /// Nunca borra ni mueve el archivo original.
    /// </summary>
    internal static bool MigrateLegacyConfigIfNeeded(string legacyPath, string targetPath)
    {
        try
        {
            if (File.Exists(targetPath) || !File.Exists(legacyPath)) return false;

            string? targetDir = System.IO.Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(targetDir))
                Directory.CreateDirectory(targetDir);

            File.Copy(legacyPath, targetPath, overwrite: false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private AppConfig? LoadFromFileSafe(string path)
    {
        try
        {
            return LoadFromFile(path);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            return null;
        }
    }

    private static string ResolvePath()
    {
        string portable = System.IO.Path.Combine(System.AppContext.BaseDirectory, "config.json");
        if (File.Exists(portable)) return portable;

        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string local = System.IO.Path.Combine(localAppData, "XhanniHaze", "config.json");
        string legacy = System.IO.Path.Combine(localAppData, "CleanDesk", "config.json");

        MigrateLegacyConfigIfNeeded(legacy, local);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(local)!);
        return local;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_watcher != null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Changed -= OnFileChanged;
            _watcher.Created -= OnFileChanged;
            _watcher.Renamed -= OnFileChanged;
            _watcher.Dispose();
        }

        _debounce.Dispose();
        _invoker?.Dispose();
        GC.SuppressFinalize(this);
    }
}
