using System.Windows.Forms;
using XhanniHaze.Model;

namespace XhanniHaze.Services;

public enum PanelSizePreset
{
    Small = 0,
    Medium = 1,
    Large = 2
}

/// <summary>
/// Funciones puras para mapear las opciones de la ventana de Ajustes hacia y desde
/// <see cref="SettingsModel"/>, así como formatear y validar atajos de teclado.
/// </summary>
internal static class SettingsMapper
{
    public const int SmallWidthPx = 440;
    public const int SmallHeightPx = 340;
    public const int MediumWidthPx = 520;
    public const int MediumHeightPx = 420;
    public const int LargeWidthPx = 640;
    public const int LargeHeightPx = 540;

    public static readonly int[] BubbleHideDelayOptionsMs = { 1500, 2500, 5000 };

    public static PanelSizePreset GetPanelSize(SettingsModel settings)
    {
        int w = settings.MenuWidthPx;
        int dSmall = Math.Abs(w - SmallWidthPx);
        int dMedium = Math.Abs(w - MediumWidthPx);
        int dLarge = Math.Abs(w - LargeWidthPx);

        if (dSmall <= dMedium && dSmall <= dLarge) return PanelSizePreset.Small;
        if (dLarge < dMedium) return PanelSizePreset.Large;
        return PanelSizePreset.Medium;
    }

    public static void ApplyPanelSize(SettingsModel settings, PanelSizePreset preset)
    {
        (settings.MenuWidthPx, settings.MenuMaxHeightPx) = preset switch
        {
            PanelSizePreset.Small => (SmallWidthPx, SmallHeightPx),
            PanelSizePreset.Large => (LargeWidthPx, LargeHeightPx),
            _ => (MediumWidthPx, MediumHeightPx)
        };
    }

    public static int GetBubbleHideDelayIndex(SettingsModel settings)
    {
        int ms = settings.HideTabAfterMs;
        int bestIndex = 1; // 2,5 s por defecto
        int bestDist = int.MaxValue;
        for (int i = 0; i < BubbleHideDelayOptionsMs.Length; i++)
        {
            int dist = Math.Abs(ms - BubbleHideDelayOptionsMs[i]);
            if (dist < bestDist)
            {
                bestDist = dist;
                bestIndex = i;
            }
        }
        return bestIndex;
    }

    public static void ApplyBubbleHideDelayIndex(SettingsModel settings, int index)
    {
        int clamped = Math.Clamp(index, 0, BubbleHideDelayOptionsMs.Length - 1);
        settings.HideTabAfterMs = BubbleHideDelayOptionsMs[clamped];
    }

    /// <summary>
    /// La opción en Ajustes es "Ocultar los iconos del escritorio al iniciar",
    /// que es el valor invertido de <see cref="SettingsModel.DesktopIconsVisible"/>.
    /// </summary>
    public static bool GetHideDesktopIconsOnStart(SettingsModel settings)
        => !settings.DesktopIconsVisible;

    public static void ApplyHideDesktopIconsOnStart(SettingsModel settings, bool hideIcons)
        => settings.DesktopIconsVisible = !hideIcons;

    public static bool GetHideTrayOnFullscreen(SettingsModel settings)
        => settings.HideTrayOnFullscreen;

    public static void ApplyHideTrayOnFullscreen(SettingsModel settings, bool hideTray)
        => settings.HideTrayOnFullscreen = hideTray;

    public static bool GetCheckUpdates(SettingsModel settings)
        => settings.CheckUpdates;

    public static void ApplyCheckUpdates(SettingsModel settings, bool checkUpdates)
        => settings.CheckUpdates = checkUpdates;

    public static bool GetSeasonalDecor(SettingsModel settings)
        => settings.SeasonalDecor;

    public static void ApplySeasonalDecor(SettingsModel settings, bool seasonalDecor)
        => settings.SeasonalDecor = seasonalDecor;

    public static bool IsStartupEnabled(StartupMode mode)
        => mode != StartupMode.None;

    public static StartupMode ResolveStartupMode(bool enabled, StartupMode preferredMethod)
    {
        if (!enabled) return StartupMode.None;
        return preferredMethod == StartupMode.Task ? StartupMode.Task : StartupMode.Registry;
    }

    /// <summary>Formatea un atajo de config.json para mostrarlo al usuario en español.</summary>
    public static string FormatHotkey(string? modifiers, string? key)
    {
        uint modBits = HotkeySpec.ParseModifiers(modifiers);
        var parts = new List<string>(4);
        if ((modBits & HotkeySpec.Ctrl) != 0) parts.Add("Ctrl");
        if ((modBits & HotkeySpec.Shift) != 0) parts.Add("Shift");
        if ((modBits & HotkeySpec.Alt) != 0) parts.Add("Alt");
        if ((modBits & HotkeySpec.Win) != 0) parts.Add("Win");

        Keys parsedKey = HotkeySpec.ParseKey(key);
        parts.Add(FormatKeyName(parsedKey));
        return string.Join(" + ", parts);
    }

    public static string FormatHotkey(HotkeyModel? hotkey)
        => FormatHotkey(hotkey?.Modifiers, hotkey?.Key);

    /// <summary>Formatea un atajo en versión compacta sin espacios alrededor de '+' (ej. "Ctrl+Shift+Espacio").</summary>
    public static string FormatHotkeyCompact(string? modifiers, string? key)
    {
        uint modBits = HotkeySpec.ParseModifiers(modifiers);
        var parts = new List<string>(4);
        if ((modBits & HotkeySpec.Ctrl) != 0) parts.Add("Ctrl");
        if ((modBits & HotkeySpec.Shift) != 0) parts.Add("Shift");
        if ((modBits & HotkeySpec.Alt) != 0) parts.Add("Alt");
        if ((modBits & HotkeySpec.Win) != 0) parts.Add("Win");

        Keys parsedKey = HotkeySpec.ParseKey(key);
        parts.Add(FormatKeyName(parsedKey));
        return string.Join("+", parts);
    }

    public static string FormatHotkeyCompact(HotkeyModel? hotkey)
    {
        HotkeyModel effective = hotkey ?? new HotkeyModel();
        return FormatHotkeyCompact(effective.Modifiers, effective.Key);
    }

    public static string BuildFirstRunMessage(HotkeyModel? hotkey)
        => $"Xhanni Haze está arriba: pasa el cursor por el borde superior o pulsa {FormatHotkeyCompact(hotkey)}.";

    /// <summary>
    /// Valida una pulsación capturada por el grabador de atajos.
    /// Exige al menos un modificador (Ctrl, Shift o Alt) y una tecla principal no modificadora.
    /// </summary>
    public static bool TryBuildHotkey(Keys keyData, out string modifiers, out string keyName, out string? error)
    {
        modifiers = string.Empty;
        keyName = string.Empty;
        error = null;

        Keys keyCode = keyData & Keys.KeyCode;
        if (IsModifierOnlyKey(keyCode) || keyCode == Keys.None)
        {
            error = "Presiona una tecla junto con Ctrl, Shift o Alt.";
            return false;
        }

        var modList = new List<string>(3);
        if ((keyData & Keys.Control) == Keys.Control) modList.Add("Ctrl");
        if ((keyData & Keys.Shift) == Keys.Shift) modList.Add("Shift");
        if ((keyData & Keys.Alt) == Keys.Alt) modList.Add("Alt");

        if (modList.Count == 0)
        {
            error = "Usa al menos un modificador (Ctrl, Shift o Alt).";
            return false;
        }

        modifiers = string.Join(",", modList);
        keyName = keyCode.ToString();
        return true;
    }

    public static bool IsModifierOnlyKey(Keys keyCode)
        => keyCode is Keys.ControlKey or Keys.LControlKey or Keys.RControlKey
            or Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey
            or Keys.Menu or Keys.LMenu or Keys.RMenu
            or Keys.LWin or Keys.RWin;

    public static string FormatKeyName(Keys key) => key switch
    {
        Keys.Space => "Espacio",
        Keys.Return => "Intro",
        Keys.Back => "Retroceso",
        Keys.Escape => "Esc",
        Keys.Tab => "Tab",
        Keys.Delete => "Supr",
        Keys.Insert => "Ins",
        Keys.Home => "Inicio",
        Keys.End => "Fin",
        Keys.PageUp => "Re Pág",
        Keys.PageDown => "Av Pág",
        Keys.Up => "Arriba",
        Keys.Down => "Abajo",
        Keys.Left => "Izquierda",
        Keys.Right => "Derecha",
        >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0))).ToString(),
        >= Keys.NumPad0 and <= Keys.NumPad9 => $"Num {key - Keys.NumPad0}",
        _ => key.ToString()
    };
}
