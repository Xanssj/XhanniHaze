using System.Windows.Forms;
using Microsoft.Win32;
using XhanniHaze.Input;
using XhanniHaze.Model;
using XhanniHaze.Native;
using XhanniHaze.Services;
using XhanniHaze.UI;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze;

/// <summary>
/// Orquestador. Solo dos estados: ACTIVO (hook de ratón + ventanas) y
/// SUSPENDIDO (sin hook, sin dibujo; únicamente WinEvent + timer de 750 ms).
/// </summary>
internal sealed class AppContext : ApplicationContext
{
    private readonly ConfigService _config;
    private readonly ThemeService _theme;
    private readonly EdgeTab _tab;
    private readonly MenuPanel _menu;
    private readonly GlobalHotKeys _hotkeys;
    private readonly MouseEdgeHook _mouse;
    private readonly FullscreenDetector _detector;
    private readonly TrayIcon _tray;
    private readonly Timer _watch = new();
    private SettingsWindow? _settingsWindow;

    private bool _fullscreen;
    private bool _locked;
    private bool _powerOff;
    private bool _suspended;
    private bool _panelDragging;
    private bool _disposed;
    private float _scale = 1f;
    private string _hotkeySignature = string.Empty;

    public AppContext(ConfigService config)
    {
        _config = config;
        _theme = new ThemeService();
        _tab = new EdgeTab();
        _menu = new MenuPanel();
        _hotkeys = new GlobalHotKeys();
        _detector = new FullscreenDetector(msg => _hotkeys.Post(msg));
        _mouse = new MouseEdgeHook(_tab.Handle, GetWindowTargets);
        _tray = new TrayIcon();

        _watch.Tick += (_, _) => EvaluateFullscreen();

        _tab.Clicked += OnTabClicked;
        _tab.VisibleChanged += OnWindowGeometryChanged;
        _tab.LocationChanged += OnWindowGeometryChanged;
        _tab.SizeChanged += OnWindowGeometryChanged;

        _menu.ItemActivated += OnItemActivated;
        _menu.CommandRequested += OnMenuCommand;
        _menu.Dismissed += CloseMenu;
        _menu.DragStarted += OnMenuDragStarted;
        _menu.DragMoved += OnMenuDragMoved;
        _menu.DragEnded += OnMenuDragEnded;
        _menu.VisibleChanged += OnWindowGeometryChanged;
        _menu.LocationChanged += OnWindowGeometryChanged;
        _menu.SizeChanged += OnWindowGeometryChanged;

        _hotkeys.HotKeyPressed += OnHotKey;
        _hotkeys.ExternalMessage += OnExternalMessage;

        _tray.OpenMenu += ToggleMenu;
        _tray.ToggleDesktop += ToggleDesktopIcons;
        _tray.OpenSettings += OpenSettingsWindow;
        _tray.Exit += ExitApp;

        _config.Changed += ApplyConfig;
        _theme.ThemeChanged += ApplyTheme;

        SystemEvents.DisplaySettingsChanged += OnSystemChange;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerMode;

        ApplyTheme(_theme.Current);
        ApplyConfig();
        RegisterMainHotkey();

        _detector.Start();
        _mouse.Install();
        _watch.Start();
        Services.DebugLog.Write("AppContext listo");
    }

    private bool ShouldSuspend => _fullscreen || _locked || _powerOff;

    private void OnWindowGeometryChanged(object? sender, EventArgs e)
    {
        if (!_disposed) _mouse.RefreshTargets();
    }

    private void OnExternalMessage(int message)
    {
        if (message == (int)Win32.WM_APP_FOREGROUND) EvaluateFullscreen();
    }

    private void EvaluateFullscreen()
    {
        SettingsModel settings = _config.Current.Settings;
        bool previous = _fullscreen;
        _fullscreen = FullscreenDetector.IsFullscreen(_tab.Handle, _menu.Handle,
            Math.Max(0, settings.Fullscreen.TolerancePx),
            Math.Clamp(settings.Fullscreen.MinCoverage, 0.5, 1.0));
        if (previous != _fullscreen)
            Services.DebugLog.Write($"Fullscreen={_fullscreen}");
        UpdateSuspended();
    }

    private void OnSystemChange(object? sender, EventArgs e) => EvaluateFullscreen();

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        _locked = e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionLogoff;
        UpdateSuspended();
    }

    private void OnPowerMode(object? sender, PowerModeChangedEventArgs e)
    {
        _powerOff = e.Mode == PowerModes.Suspend;
        UpdateSuspended();
    }

    private void UpdateSuspended()
    {
        bool should = ShouldSuspend;
        if (should == _suspended) return;

        _suspended = should;
        _tab.ReactionsEnabled = !_suspended;
        Services.DebugLog.Write($"Suspended={_suspended} (fs={_fullscreen} lock={_locked} power={_powerOff})");
        if (_suspended)
        {
            _mouse.Uninstall();          // deja de escuchar la posición del cursor
            CloseMenu(immediate: true);
            _tab.HideTab(immediate: true);
            _tab.ReleaseResources();     // detiene animaciones y libera bitmaps
            _menu.ReleaseResources();    // libera bitmaps e iconos cacheados
            _tray.SetSuspended(true);
        }
        else
        {
            _tray.SetSuspended(false);
            _mouse.Install();            // la pestaña reaparece al volver al borde
        }
    }

    private void ApplyTheme(ThemePalette theme)
    {
        if (_disposed) return;
        _tab.ApplyTheme(theme);
        _menu.ApplyTheme(theme);
        _tray.ApplyTheme(theme);
        if (_settingsWindow is { IsDisposed: false })
            _settingsWindow.ApplyTheme(theme);
    }

    private void ApplyConfig()
    {
        if (_disposed) return;
        SettingsModel settings = _config.Current.Settings;

        uint dpi = Win32.GetDpiForWindow(_tab.Handle);
        _scale = Math.Clamp(dpi / 96f, 0.75f, 3f);

        _mouse.Configure(Math.Max(1, S(settings.EdgeHeightPx)), Math.Max(80, S(settings.EdgeZoneWidthPx)));

        _tab.Configure(S(settings.TabWidthPx), S(settings.TabHeightPx),
            settings.TabOpacity, settings.HideTabAfterMs, _scale);
        _menu.Configure(_config.Current, _scale, settings.PanelOpacity);
        _mouse.RefreshTargets();

        _watch.Interval = Math.Clamp(settings.Fullscreen.CheckMs, 250, 5000);
        _tray.SetHideOnFullscreen(settings.HideTrayOnFullscreen);
        _tray.SetDesktopVisible(settings.DesktopIconsVisible);
        if (_settingsWindow is { IsDisposed: false })
            _settingsWindow.SyncFromConfig();

        try
        {
            DesktopIcons.Set(settings.DesktopIconsVisible);
        }
        catch (Exception ex)
        {
            _tray.Balloon("Xhanni Haze", "No se pudo cambiar los iconos del escritorio: " + ex.Message);
        }

        if (!string.IsNullOrEmpty(_config.LastError))
            _tray.Balloon("Xhanni Haze", "Configuración no válida: " + _config.LastError);

        RegisterMainHotkey();
    }

    private void RegisterMainHotkey()
    {
        HotkeyModel hotkey = _config.Current.Settings.Hotkey;
        string signature = $"{hotkey.Modifiers}|{hotkey.Key}";
        if (signature == _hotkeySignature) return;
        _hotkeySignature = signature;

        bool ok = _hotkeys.Set(1, HotkeySpec.ParseModifiers(hotkey.Modifiers),
            HotkeySpec.ParseKey(hotkey.Key));
        if (!ok && !_suspended)
            _tray.Balloon("Xhanni Haze", "El atajo global está ocupado. Usa la pestaña o el menú de la bandeja.");
    }

    private void OnHotKey(int id)
    {
        switch (id)
        {
            case 1:
                ToggleMenu();
                break;
            case 2:
                CloseMenu();
                break;
        }
    }

    private void OnTabClicked() => ToggleMenu(fromTab: true);

    private void ToggleMenu() => ToggleMenu(fromTab: false);

    private void ToggleMenu(bool fromTab)
    {
        if (_suspended) return;
        if (_menu.Visible)
        {
            if (_tab.Visible) _tab.HideTab();
            CloseMenu();
            return;
        }

        Point cursor = Cursor.Position;
        RECT monitor = MonitorHelper.ForPoint(cursor);
        if (fromTab && _tab.Visible)
        {
            _tab.TriggerSiriPulseAndHide();
            _menu.Open(new Point(cursor.X, monitor.Top), monitor, _tab.CapsuleBottomOffset);
        }
        else
        {
            if (_tab.Visible) _tab.HideTab();
            _menu.Open(cursor, monitor, _tab.CapsuleHeight);
        }
    }

    private void CloseMenu() => CloseMenu(immediate: false);

    private void CloseMenu(bool immediate)
    {
        if (_panelDragging)
        {
            _panelDragging = false;
            _tab.EndDragTarget(absorbed: false);
        }
        if (!_menu.Visible) return;
        _menu.HideMenu(immediate);
    }

    private void OnMenuDragStarted(Point cursor)
    {
        if (_disposed || _suspended || !_menu.Visible) return;
        _panelDragging = true;
        Point panelCenter = new(_menu.Left + _menu.Width / 2, _menu.Top + _menu.Height / 2);
        RECT monitor = MonitorHelper.ForPoint(panelCenter);
        _tab.BeginDragTarget(monitor, _scale);
        UpdateMenuDragAbsorption(cursor);
    }

    private void OnMenuDragMoved(Point cursor)
    {
        if (_disposed || _suspended || !_panelDragging) return;
        UpdateMenuDragAbsorption(cursor);
    }

    private void OnMenuDragEnded(Point cursor)
    {
        if (!_panelDragging) return;
        _panelDragging = false;

        if (_disposed || _suspended)
        {
            _tab.EndDragTarget(absorbed: false);
            return;
        }

        ThemePalette theme = _theme.Current;
        DragAbsorptionState state = DragAbsorption.Evaluate(
            cursor,
            _tab.TargetCenterScreen,
            _tab.TargetDropBounds,
            _scale,
            theme.AnimationsEnabled,
            theme.IsHighContrast);

        if (state.InDropZone)
        {
            CloseMenu(immediate: true);
            _tab.EndDragTarget(absorbed: true);
        }
        else
        {
            _menu.SetDragAbsorption(1.0, 1.0);
            _tab.EndDragTarget(absorbed: false);
        }
    }

    private DragAbsorptionState UpdateMenuDragAbsorption(Point cursor)
    {
        ThemePalette theme = _theme.Current;
        DragAbsorptionState state = DragAbsorption.Evaluate(
            cursor,
            _tab.TargetCenterScreen,
            _tab.TargetDropBounds,
            _scale,
            theme.AnimationsEnabled,
            theme.IsHighContrast);
        _menu.SetDragAbsorption(state.PanelScale, state.PanelOpacity);
        _tab.UpdateDragProximity(state.Proximity, state.InDropZone);
        return state;
    }

    private void OnItemActivated(MenuItemModel item)
    {
        CloseMenu(immediate: true);
        Launcher.Activate(item);
    }

    private void ToggleDesktopIcons()
    {
        _config.Current.Settings.DesktopIconsVisible = !_config.Current.Settings.DesktopIconsVisible;
        _config.Save();
        ApplyConfig();
    }

    private void OnMenuCommand(string command)
    {
        // La cabecera del menú solo expone dos acciones; el resto vive en la bandeja.
        if (command == "desktop") ToggleDesktopIcons();
        else if (command == "exit") ExitApp();
    }

    private void OpenSettingsWindow()
    {
        if (_disposed) return;
        if (_settingsWindow is { IsDisposed: false })
        {
            if (_settingsWindow.WindowState == FormWindowState.Minimized)
                _settingsWindow.WindowState = FormWindowState.Normal;
            _settingsWindow.BringToFront();
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(
            _config,
            _theme.Current,
            onConfigMutated: ApplyConfig,
            onStartupModeChanged: mode => StartupService.Apply(mode, Application.ExecutablePath),
            onTryRegisterHotkey: TryRegisterHotkey,
            onOpenConfigFile: () => Launcher.OpenText(_config.Path));
        _settingsWindow.FormClosed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private bool TryRegisterHotkey(string modifiers, string key)
    {
        uint modBits = HotkeySpec.ParseModifiers(modifiers);
        Keys parsedKey = HotkeySpec.ParseKey(key);
        if (modBits == 0) return false;

        bool ok = _hotkeys.Set(1, modBits, parsedKey);
        if (ok)
        {
            _hotkeySignature = $"{modifiers}|{key}";
            return true;
        }

        // Restaurar el atajo previo si el nuevo está ocupado
        HotkeyModel prev = _config.Current.Settings.Hotkey;
        _hotkeys.Set(1, HotkeySpec.ParseModifiers(prev.Modifiers), HotkeySpec.ParseKey(prev.Key));
        return false;
    }

    private int S(int dip) => (int)Math.Round(dip * _scale);

    /// <summary>Objetos visuales que el hook debe considerar para hover y clics.</summary>
    private MouseEdgeHook.WindowTarget[] GetWindowTargets()
    {
        var targets = new List<MouseEdgeHook.WindowTarget>(2);
        if (_tab.Visible) targets.Add(new MouseEdgeHook.WindowTarget(_tab.Handle, _tab.HitBounds, false));
        if (_menu.Visible) targets.Add(new MouseEdgeHook.WindowTarget(_menu.Handle, _menu.Bounds, true));
        return targets.ToArray();
    }

    private void ExitApp()
    {
        Cleanup();
        ExitThread();
    }

    private void Cleanup()
    {
        if (_disposed) return;
        _disposed = true;

        _config.Changed -= ApplyConfig;
        _theme.ThemeChanged -= ApplyTheme;

        _watch.Stop();
        _detector.Stop();
        _mouse.Dispose();
        _hotkeys.Dispose();
        _theme.Dispose();

        SystemEvents.DisplaySettingsChanged -= OnSystemChange;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerMode;

        _tab.VisibleChanged -= OnWindowGeometryChanged;
        _tab.LocationChanged -= OnWindowGeometryChanged;
        _tab.SizeChanged -= OnWindowGeometryChanged;
        _menu.DragStarted -= OnMenuDragStarted;
        _menu.DragMoved -= OnMenuDragMoved;
        _menu.DragEnded -= OnMenuDragEnded;
        _menu.VisibleChanged -= OnWindowGeometryChanged;
        _menu.LocationChanged -= OnWindowGeometryChanged;
        _menu.SizeChanged -= OnWindowGeometryChanged;

        _settingsWindow?.Dispose();
        _settingsWindow = null;
        _tab.Dispose();
        _menu.Dispose();
        _tray.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Cleanup();
        base.Dispose(disposing);
    }
}
