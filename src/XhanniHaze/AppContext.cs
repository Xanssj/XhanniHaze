using System.Diagnostics;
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
    private readonly CancellationTokenSource _shutdownCts = new();
    private SettingsWindow? _settingsWindow;
    private FirstRunCallout? _firstRunCallout;

    private bool _fullscreen;
    private bool _locked;
    private bool _powerOff;
    private bool _suspended;
    private bool _panelDragging;
    private bool _checkingUpdates;
    private bool _updating;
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
        _tray.ToggleSeasonalDecor += ToggleSeasonalDecor;
        _tray.CheckUpdatesRequested += OnCheckUpdatesRequested;
        _tray.OpenSettings += OpenSettingsWindow;
        _tray.Exit += ExitApp;

        _config.Changed += ApplyConfig;
        _theme.ThemeChanged += ApplyTheme;

        SystemEvents.DisplaySettingsChanged += OnSystemChange;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerMode;
        SystemEvents.SessionEnding += OnSessionEnding;

        ApplyTheme(_theme.Current);
        ApplyConfig();
        RegisterMainHotkey();

        _detector.Start();
        _mouse.Install();
        _watch.Start();
        EvaluateFullscreen();
        ShowFirstRunCalloutIfNeeded();
        StartAutoUpdateCheckIfDue();
        StartupMode startup = _config.Current.Settings.Startup;
        string exePath = Application.ExecutablePath;
        _ = Task.Run(() => StartupService.EnsureInstalled(startup, exePath)); // schtasks puede tardar: fuera del hilo de UI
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
            DestroyFirstRunCallout();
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
            ShowFirstRunCalloutIfNeeded();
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
        if (_firstRunCallout is { IsDisposed: false })
            _firstRunCallout.ApplyTheme(theme);
    }

    private void ApplyConfig()
    {
        if (_disposed) return;
        SettingsModel settings = _config.Current.Settings;

        uint dpi = Win32.GetDpiForWindow(_tab.Handle);
        _scale = Math.Clamp(dpi / 96f, 0.75f, 3f);

        _mouse.Configure(Math.Max(1, S(settings.EdgeHeightPx)), Math.Max(80, S(settings.EdgeZoneWidthPx)));

        _tab.SetSeasonalDecor(settings.SeasonalDecor);
        _tab.Configure(S(settings.TabWidthPx), S(settings.TabHeightPx),
            settings.TabOpacity, settings.HideTabAfterMs, _scale);
        _menu.SetSeasonalDecor(settings.SeasonalDecor);
        _menu.Configure(_config.Current, _scale, settings.PanelOpacity);
        _mouse.RefreshTargets();

        _watch.Interval = Math.Clamp(settings.Fullscreen.CheckMs, 250, 5000);
        _tray.SetHideOnFullscreen(settings.HideTrayOnFullscreen);
        _tray.SetDesktopVisible(settings.DesktopIconsVisible);
        _tray.SetSeasonalDecor(settings.SeasonalDecor);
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
        DestroyFirstRunCallout();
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

    private void ToggleSeasonalDecor()
    {
        _config.Current.Settings.SeasonalDecor = !_config.Current.Settings.SeasonalDecor;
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

    private void ShowFirstRunCalloutIfNeeded()
    {
        if (_disposed || _suspended || _config.Current.Settings.FirstRunShown) return;

        _config.Current.Settings.FirstRunShown = true;
        _config.Save();

        RECT monitor = MonitorHelper.ForPoint(Cursor.Position);
        _tab.ShowAt(monitor);

        string message = SettingsMapper.BuildFirstRunMessage(_config.Current.Settings.Hotkey);
        var callout = new FirstRunCallout();
        callout.DismissRequested += DestroyFirstRunCallout;
        _firstRunCallout = callout;
        callout.ShowNearTopBar(monitor, _tab.CapsuleBottomOffset, message, _theme.Current, _scale);
    }

    private void DestroyFirstRunCallout()
    {
        FirstRunCallout? callout = _firstRunCallout;
        if (callout == null) return;
        _firstRunCallout = null;

        callout.DismissRequested -= DestroyFirstRunCallout;
        callout.StopAutoCloseTimer();
        if (!callout.IsDisposed)
        {
            if (callout.Visible) callout.Hide();
            callout.Dispose();
        }
    }

    private void StartAutoUpdateCheckIfDue()
    {
        if (_disposed) return;
        string stateFile = UpdateChecker.ResolveDefaultStateFilePath();
        DateTimeOffset? lastCheckUtc = UpdateChecker.ReadLastCheckUtc(stateFile);
        if (!UpdateChecker.ShouldAutoCheck(_config.Current.Settings.CheckUpdates, lastCheckUtc, DateTimeOffset.UtcNow))
            return;

        _ = CheckForUpdatesAsync(manual: false);
    }

    private void OnCheckUpdatesRequested()
    {
        if (_disposed) return;
        _ = CheckForUpdatesAsync(manual: true);
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (_disposed || _checkingUpdates) return;
        _checkingUpdates = true;
        try
        {
            UpdateCheckOutcome outcome = await UpdateChecker.CheckLatestAsync(
                UpdateChecker.CurrentAppVersion,
                _shutdownCts.Token);

            if (_disposed || _shutdownCts.IsCancellationRequested) return;

            if (outcome.Status is UpdateCheckStatus.UpToDate or UpdateCheckStatus.UpdateAvailable)
            {
                UpdateChecker.WriteLastCheckUtc(
                    UpdateChecker.ResolveDefaultStateFilePath(),
                    DateTimeOffset.UtcNow);
            }

            if (outcome.IsUpdateAvailable && manual)
            {
                PromptUpdate(outcome);
            }
            else if (outcome.IsUpdateAvailable)
            {
                _tray.Balloon(
                    "Xhanni Haze",
                    $"Hay una versión nueva de Xhanni Haze ({outcome.DisplayTag}). Haz clic para actualizar.",
                    onClick: () => PromptUpdate(outcome));
            }
            else if (manual)
            {
                string message = outcome.IsUpToDate
                    ? "Tienes la última versión"
                    : "No se pudo buscar actualizaciones sin conexión.";
                _tray.Balloon("Xhanni Haze", message);
            }
        }
        finally
        {
            _checkingUpdates = false;
        }
    }

    private void PromptUpdate(UpdateCheckOutcome outcome)
    {
        if (_disposed || _updating) return;
        DialogResult answer = MessageBox.Show(
            $"Hay una versión nueva de Xhanni Haze ({outcome.DisplayTag}).\n\n" +
            "¿Actualizar ahora?\n\n" +
            "Sí: se descarga, se comprueba que sea la oficial y la app se reinicia sola.\n" +
            "No: ver las novedades en el navegador.",
            "Xhanni Haze", MessageBoxButtons.YesNoCancel, MessageBoxIcon.None);
        if (answer == DialogResult.Yes) _ = RunUpdateAsync(outcome);
        else if (answer == DialogResult.No) OpenReleasePage(outcome.ReleaseUrl);
    }

    private async Task RunUpdateAsync(UpdateCheckOutcome outcome)
    {
        if (_disposed || _updating) return;
        _updating = true;
        try
        {
            _tray.Balloon("Xhanni Haze", "Descargando la actualización…");
            (string? file, string? error) = await SelfUpdater.DownloadAsync(
                outcome, SelfUpdater.IsSelfContained(), _shutdownCts.Token);
            if (_disposed) return;

            error ??= SelfUpdater.InstallAndLaunch(file!, Application.ExecutablePath);
            if (error != null)
            {
                _tray.Balloon("Xhanni Haze", error, onClick: () => OpenReleasePage(outcome.ReleaseUrl));
                return;
            }
            ExitApp(); // la versión nueva ya arrancó y espera a que esta suelte el mutex
        }
        finally
        {
            _updating = false;
        }
    }

    private static void OpenReleasePage(string url)
    {
        if (!UpdateChecker.IsSafeReleaseUrl(url)) url = UpdateChecker.FallbackReleasePageUrl;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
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

    private void OnSessionEnding(object? sender, SessionEndingEventArgs e) => RestoreIconsIfNoAutostart();

    /// <summary>Sin arranque automático nadie volvería a mostrar los iconos: no dejar el escritorio escondido.</summary>
    private void RestoreIconsIfNoAutostart()
    {
        if (_config.Current.Settings.Startup != StartupMode.None || _config.Current.Settings.DesktopIconsVisible) return;
        try { DesktopIcons.Set(true); } catch { }
    }

    private void ExitApp()
    {
        RestoreIconsIfNoAutostart();
        Cleanup();
        ExitThread();
    }

    private void Cleanup()
    {
        if (_disposed) return;
        _disposed = true;

        _config.Changed -= ApplyConfig;
        _theme.ThemeChanged -= ApplyTheme;

        try { _shutdownCts.Cancel(); } catch { }

        _watch.Stop();
        _detector.Stop();
        _mouse.Dispose();
        _hotkeys.Dispose();
        _theme.Dispose();

        SystemEvents.DisplaySettingsChanged -= OnSystemChange;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerMode;
        SystemEvents.SessionEnding -= OnSessionEnding;

        _tab.VisibleChanged -= OnWindowGeometryChanged;
        _tab.LocationChanged -= OnWindowGeometryChanged;
        _tab.SizeChanged -= OnWindowGeometryChanged;
        _menu.DragStarted -= OnMenuDragStarted;
        _menu.DragMoved -= OnMenuDragMoved;
        _menu.DragEnded -= OnMenuDragEnded;
        _menu.VisibleChanged -= OnWindowGeometryChanged;
        _menu.LocationChanged -= OnWindowGeometryChanged;
        _menu.SizeChanged -= OnWindowGeometryChanged;

        DestroyFirstRunCallout();
        _settingsWindow?.Dispose();
        _settingsWindow = null;
        _tab.Dispose();
        _menu.Dispose();
        _tray.Dispose();
        _shutdownCts.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Cleanup();
        base.Dispose(disposing);
    }
}
