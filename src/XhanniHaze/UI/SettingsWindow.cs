using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using XhanniHaze.Model;
using XhanniHaze.Native;
using XhanniHaze.Services;

namespace XhanniHaze.UI;

/// <summary>
/// Ventana "Ajustes de Xhanni Haze" con diseño inspirado en Ajustes de Apple
/// adaptado a Windows 11 (tarjetas redondeadas de 12 px, filas de 44 px,
/// interruptores 40x22 y aplicación instantánea sin botón Guardar).
/// </summary>
internal sealed class SettingsWindow : Form
{
    private const int WindowWidthDip = 448;
    private const int OuterPadDip = 16;
    private const int CardRadiusDip = 12;
    private const int RowHeightDip = 44;
    private const int GroupTitleHeightDip = 22;
    private const int GroupGapDip = 10;

    private readonly ConfigService _config;
    private readonly Action _onConfigMutated;
    private readonly Func<StartupMode, (bool ok, string message)> _onStartupModeChanged;
    private readonly Func<string, string, bool> _onTryRegisterHotkey;
    private readonly Action _onOpenConfigFile;

    private ThemePalette _theme;
    private float _scale = 1f;
    private StartupMode _preferredStartupMethod;
    private readonly Icon _windowIcon;

    // Controles interactivos
    private readonly AppleSwitch _startupSwitch;
    private readonly SegmentedControl _startupMethodSeg;
    private readonly HotkeyRecorderBox _hotkeyBox;
    private readonly Label _hotkeyErrorLabel;
    private readonly AppleSwitch _checkUpdatesSwitch;
    private readonly AppleSwitch _seasonalDecorSwitch;
    private readonly SegmentedControl _panelSizeSeg;
    private readonly SegmentedControl _bubbleDelaySeg;
    private readonly AppleSwitch _hideDesktopSwitch;
    private readonly AppleSwitch _hideTraySwitch;
    private readonly LinkLabel _openConfigLink;
    private readonly Label _versionLabel;

    // Tarjetas y filas (para relayout cuando se oculta/muestra "Método")
    private readonly Label _lblGeneralTitle;
    private readonly SettingsCard _cardGeneral;
    private readonly Panel _rowStartup;
    private readonly Panel _rowStartupMethod;
    private readonly Panel _rowHotkey;
    private readonly Panel _rowCheckUpdates;
    private readonly Panel _rowSeasonalDecor;

    private readonly Label _lblPanelTitle;
    private readonly SettingsCard _cardPanel;
    private readonly Panel _rowPanelSize;

    private readonly Label _lblBubbleTitle;
    private readonly SettingsCard _cardBubble;
    private readonly Panel _rowBubbleDelay;

    private readonly Label _lblDesktopTitle;
    private readonly SettingsCard _cardDesktop;
    private readonly Panel _rowHideDesktop;
    private readonly Panel _rowHideTray;

    private readonly Panel _footerPanel;

    private readonly List<Label> _sectionTitles = new();
    private readonly List<Label> _rowLabels = new();
    private readonly List<SettingsCard> _cards = new();

    private bool _syncing;
    private bool _showStartupMethod;
    private bool _showHotkeyError;

    public SettingsWindow(
        ConfigService config,
        ThemePalette initialTheme,
        Action onConfigMutated,
        Func<StartupMode, (bool ok, string message)> onStartupModeChanged,
        Func<string, string, bool> onTryRegisterHotkey,
        Action onOpenConfigFile)
    {
        _config = config;
        _theme = initialTheme;
        _onConfigMutated = onConfigMutated;
        _onStartupModeChanged = onStartupModeChanged;
        _onTryRegisterHotkey = onTryRegisterHotkey;
        _onOpenConfigFile = onOpenConfigFile;

        StartupMode currentStartup = _config.Current.Settings.Startup;
        _preferredStartupMethod = currentStartup == StartupMode.Task ? StartupMode.Task : StartupMode.Registry;

        Text = "Ajustes de Xhanni Haze";
        AccessibleName = "Ajustes de Xhanni Haze";
        _windowIcon = AppIconLoader.LoadWindowIcon();
        Icon = _windowIcon;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = true;
        DoubleBuffered = true;

        // Controles
        _startupSwitch = new AppleSwitch("Iniciar con Windows");
        _startupSwitch.CheckedChanged += OnStartupSwitchChanged;

        _startupMethodSeg = new SegmentedControl(
            "Método de inicio con Windows",
            new[] { "Al iniciar sesión", "Programador de tareas" });
        _startupMethodSeg.SelectedIndexChanged += OnStartupMethodChanged;

        _hotkeyBox = new HotkeyRecorderBox("Atajo para abrir el panel");
        _hotkeyBox.HotkeyCaptured += OnHotkeyCaptured;
        _hotkeyBox.ValidationError += ShowHotkeyError;
        _hotkeyBox.RecordingStarted += ClearHotkeyError;

        _hotkeyErrorLabel = new Label
        {
            AutoSize = false,
            Visible = false,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "Estado del atajo"
        };

        _checkUpdatesSwitch = new AppleSwitch("Avisarme de versiones nuevas");
        _checkUpdatesSwitch.CheckedChanged += OnCheckUpdatesChanged;

        _seasonalDecorSwitch = new AppleSwitch("Decoración navideña");
        _seasonalDecorSwitch.CheckedChanged += OnSeasonalDecorChanged;

        _panelSizeSeg = new SegmentedControl(
            "Tamaño del panel",
            new[] { "Pequeño", "Mediano", "Grande" });
        _panelSizeSeg.SelectedIndexChanged += OnPanelSizeChanged;

        _bubbleDelaySeg = new SegmentedControl(
            "Tiempo para ocultar la burbuja",
            new[] { "1,5 s", "2,5 s", "5 s" });
        _bubbleDelaySeg.SelectedIndexChanged += OnBubbleDelayChanged;

        _hideDesktopSwitch = new AppleSwitch("Ocultar los iconos del escritorio al iniciar");
        _hideDesktopSwitch.CheckedChanged += OnHideDesktopChanged;

        _hideTraySwitch = new AppleSwitch("Ocultar el icono de la bandeja en pantalla completa");
        _hideTraySwitch.CheckedChanged += OnHideTrayChanged;

        // Sección: General
        _lblGeneralTitle = CreateSectionTitle("GENERAL");
        _cardGeneral = CreateCard();
        _rowStartup = CreateRow("Iniciar con Windows", _startupSwitch);
        _rowStartupMethod = CreateRow("Método", _startupMethodSeg);
        _rowHotkey = CreateRow("Atajo para abrir el panel", _hotkeyBox);
        _rowHotkey.Controls.Add(_hotkeyErrorLabel);
        _rowCheckUpdates = CreateRow("Avisarme de versiones nuevas", _checkUpdatesSwitch);
        _rowSeasonalDecor = CreateRow("Decoración navideña", _seasonalDecorSwitch);
        _cardGeneral.Controls.Add(_rowStartup);
        _cardGeneral.Controls.Add(_rowStartupMethod);
        _cardGeneral.Controls.Add(_rowHotkey);
        _cardGeneral.Controls.Add(_rowCheckUpdates);
        _cardGeneral.Controls.Add(_rowSeasonalDecor);

        // Sección: Panel
        _lblPanelTitle = CreateSectionTitle("PANEL");
        _cardPanel = CreateCard();
        _rowPanelSize = CreateRow("Tamaño", _panelSizeSeg);
        _cardPanel.Controls.Add(_rowPanelSize);

        // Sección: Burbuja
        _lblBubbleTitle = CreateSectionTitle("BURBUJA");
        _cardBubble = CreateCard();
        _rowBubbleDelay = CreateRow("Ocultar la burbuja después de", _bubbleDelaySeg);
        _cardBubble.Controls.Add(_rowBubbleDelay);

        // Sección: Escritorio
        _lblDesktopTitle = CreateSectionTitle("ESCRITORIO");
        _cardDesktop = CreateCard();
        _rowHideDesktop = CreateRow("Ocultar los iconos del escritorio al iniciar", _hideDesktopSwitch);
        _rowHideTray = CreateRow("Ocultar el icono de la bandeja en pantalla completa", _hideTraySwitch);
        _cardDesktop.Controls.Add(_rowHideDesktop);
        _cardDesktop.Controls.Add(_rowHideTray);

        // Pie
        _footerPanel = new Panel { BackColor = Color.Transparent };
        _openConfigLink = new LinkLabel
        {
            Text = "Abrir archivo de configuración (avanzado)",
            AccessibleName = "Abrir archivo de configuración avanzado",
            AutoSize = true,
            LinkBehavior = LinkBehavior.HoverUnderline,
            BackColor = Color.Transparent
        };
        _openConfigLink.LinkClicked += (_, _) => _onOpenConfigFile();

        _versionLabel = new Label
        {
            Text = $"Xhanni Haze {UpdateChecker.CurrentAppVersion} · GPLv3",
            AccessibleName = $"Xhanni Haze {UpdateChecker.CurrentAppVersion}, licencia GPLv3",
            AutoSize = true,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleRight
        };
        _footerPanel.Controls.Add(_openConfigLink);
        _footerPanel.Controls.Add(_versionLabel);

        Controls.Add(_lblGeneralTitle);
        Controls.Add(_cardGeneral);
        Controls.Add(_lblPanelTitle);
        Controls.Add(_cardPanel);
        Controls.Add(_lblBubbleTitle);
        Controls.Add(_cardBubble);
        Controls.Add(_lblDesktopTitle);
        Controls.Add(_cardDesktop);
        Controls.Add(_footerPanel);

        SyncFromConfig();
        ApplyTheme(_theme);
        LayoutAll();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        uint dpi = Win32.GetDpiForWindow(Handle);
        _scale = Math.Clamp(dpi / 96f, 0.75f, 3f);
        ApplyDwmTitleBarTheme();
        ApplyTheme(_theme);
        LayoutAll();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape && !_hotkeyBox.IsRecording)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            Close();
            return;
        }
        base.OnKeyDown(e);
    }

    public void ApplyTheme(ThemePalette theme)
    {
        _theme = theme;
        BackColor = theme.BackgroundOpaque;
        ForeColor = theme.TextPrimary;

        Color cardBack = ResolveCardBackground(theme);
        Color separator = ResolveSeparatorColor(theme);

        foreach (Label title in _sectionTitles)
        {
            title.ForeColor = theme.TextSecondary;
            title.BackColor = theme.BackgroundOpaque;
        }

        foreach (Label label in _rowLabels)
        {
            label.ForeColor = theme.TextPrimary;
            label.BackColor = cardBack;
        }

        foreach (SettingsCard card in _cards)
        {
            card.ApplyColors(cardBack, theme.Border, separator, theme.IsHighContrast);
        }

        _startupSwitch.ApplyTheme(theme, cardBack);
        _checkUpdatesSwitch.ApplyTheme(theme, cardBack);
        _seasonalDecorSwitch.ApplyTheme(theme, cardBack);
        _hideDesktopSwitch.ApplyTheme(theme, cardBack);
        _hideTraySwitch.ApplyTheme(theme, cardBack);

        _startupMethodSeg.ApplyTheme(theme, cardBack);
        _panelSizeSeg.ApplyTheme(theme, cardBack);
        _bubbleDelaySeg.ApplyTheme(theme, cardBack);
        _hotkeyBox.ApplyTheme(theme, cardBack);

        _hotkeyErrorLabel.BackColor = cardBack;
        _hotkeyErrorLabel.ForeColor = theme.IsLight
            ? Color.FromArgb(255, 0xC6, 0x28, 0x28)
            : Color.FromArgb(255, 0xFF, 0x6B, 0x6B);

        _footerPanel.BackColor = theme.BackgroundOpaque;
        _openConfigLink.LinkColor = theme.Accent;
        _openConfigLink.ActiveLinkColor = theme.Accent;
        _openConfigLink.VisitedLinkColor = theme.Accent;
        _openConfigLink.BackColor = theme.BackgroundOpaque;
        _versionLabel.ForeColor = theme.TextSecondary;
        _versionLabel.BackColor = theme.BackgroundOpaque;

        ApplyDwmTitleBarTheme();
        Invalidate(true);
    }

    public void SyncFromConfig()
    {
        _syncing = true;
        try
        {
            SettingsModel s = _config.Current.Settings;
            bool startupEnabled = SettingsMapper.IsStartupEnabled(s.Startup);
            if (startupEnabled) _preferredStartupMethod = s.Startup;

            _startupSwitch.Checked = startupEnabled;
            _startupMethodSeg.SelectedIndex = _preferredStartupMethod == StartupMode.Task ? 1 : 0;
            _showStartupMethod = startupEnabled;
            _rowStartupMethod.Visible = startupEnabled;

            _hotkeyBox.SetHotkeyText(SettingsMapper.FormatHotkey(s.Hotkey));
            ClearHotkeyError();
            _checkUpdatesSwitch.Checked = SettingsMapper.GetCheckUpdates(s);
            _seasonalDecorSwitch.Checked = SettingsMapper.GetSeasonalDecor(s);

            _panelSizeSeg.SelectedIndex = (int)SettingsMapper.GetPanelSize(s);
            _bubbleDelaySeg.SelectedIndex = SettingsMapper.GetBubbleHideDelayIndex(s);
            _hideDesktopSwitch.Checked = SettingsMapper.GetHideDesktopIconsOnStart(s);
            _hideTraySwitch.Checked = SettingsMapper.GetHideTrayOnFullscreen(s);
        }
        finally
        {
            _syncing = false;
        }

        LayoutAll();
    }

    /// <summary>
    /// Renderiza de forma determinista el contenido de Ajustes en un Bitmap
    /// para capturas de informe en claro y oscuro.
    /// </summary>
    internal Bitmap RenderPreview(ThemePalette theme)
    {
        ThemePalette prev = _theme;
        FormStartPosition prevStart = StartPosition;
        Point prevLoc = Location;
        bool prevTaskbar = ShowInTaskbar;
        bool wasVisible = Visible;
        try
        {
            _scale = 1f;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            Location = new Point(-20000, -20000);
            if (!Visible) Show();
            ApplyTheme(theme);
            LayoutAll();
            PerformLayout();
            Refresh();
            var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
            DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
            return bmp;
        }
        finally
        {
            if (!wasVisible) Hide();
            ShowInTaskbar = prevTaskbar;
            StartPosition = prevStart;
            Location = prevLoc;
            ApplyTheme(prev);
        }
    }

    private void OnStartupSwitchChanged(object? sender, EventArgs e)
    {
        if (_syncing) return;
        StartupMode next = SettingsMapper.ResolveStartupMode(_startupSwitch.Checked, _preferredStartupMethod);
        _showStartupMethod = _startupSwitch.Checked;
        _rowStartupMethod.Visible = _showStartupMethod;
        LayoutAll();
        ApplyStartupChange(next);
    }

    private void OnStartupMethodChanged(object? sender, EventArgs e)
    {
        if (_syncing) return;
        _preferredStartupMethod = _startupMethodSeg.SelectedIndex == 1 ? StartupMode.Task : StartupMode.Registry;
        if (_startupSwitch.Checked)
            ApplyStartupChange(_preferredStartupMethod);
    }

    private void ApplyStartupChange(StartupMode mode)
    {
        _ = _onStartupModeChanged(mode);
        _config.Current.Settings.Startup = mode;
        _config.Save();
        _onConfigMutated();
    }

    private void OnHotkeyCaptured(string modifiers, string keyName)
    {
        if (_syncing) return;
        if (!_onTryRegisterHotkey(modifiers, keyName))
        {
            ShowHotkeyError("Ese atajo ya está ocupado por otra app.");
            _hotkeyBox.SetHotkeyText(SettingsMapper.FormatHotkey(_config.Current.Settings.Hotkey));
            return;
        }

        ClearHotkeyError();
        _config.Current.Settings.Hotkey.Modifiers = modifiers;
        _config.Current.Settings.Hotkey.Key = keyName;
        _hotkeyBox.SetHotkeyText(SettingsMapper.FormatHotkey(modifiers, keyName));
        _config.Save();
        _onConfigMutated();
    }

    private void ShowHotkeyError(string message)
    {
        _showHotkeyError = true;
        _hotkeyErrorLabel.Text = message;
        _hotkeyErrorLabel.Visible = true;
        LayoutAll();
    }

    private void ClearHotkeyError()
    {
        if (!_showHotkeyError && string.IsNullOrEmpty(_hotkeyErrorLabel.Text)) return;
        _showHotkeyError = false;
        _hotkeyErrorLabel.Text = string.Empty;
        _hotkeyErrorLabel.Visible = false;
        LayoutAll();
    }

    private void OnPanelSizeChanged(object? sender, EventArgs e)
    {
        if (_syncing) return;
        SettingsMapper.ApplyPanelSize(_config.Current.Settings, (PanelSizePreset)_panelSizeSeg.SelectedIndex);
        _config.Save();
        _onConfigMutated();
    }

    private void OnBubbleDelayChanged(object? sender, EventArgs e)
    {
        if (_syncing) return;
        SettingsMapper.ApplyBubbleHideDelayIndex(_config.Current.Settings, _bubbleDelaySeg.SelectedIndex);
        _config.Save();
        _onConfigMutated();
    }

    private void OnHideDesktopChanged(object? sender, EventArgs e)
    {
        if (_syncing) return;
        SettingsMapper.ApplyHideDesktopIconsOnStart(_config.Current.Settings, _hideDesktopSwitch.Checked);
        _config.Save();
        _onConfigMutated();
    }

    private void OnHideTrayChanged(object? sender, EventArgs e)
    {
        if (_syncing) return;
        SettingsMapper.ApplyHideTrayOnFullscreen(_config.Current.Settings, _hideTraySwitch.Checked);
        _config.Save();
        _onConfigMutated();
    }

    private void OnCheckUpdatesChanged(object? sender, EventArgs e)
    {
        if (_syncing) return;
        SettingsMapper.ApplyCheckUpdates(_config.Current.Settings, _checkUpdatesSwitch.Checked);
        _config.Save();
        _onConfigMutated();
    }

    private void OnSeasonalDecorChanged(object? sender, EventArgs e)
    {
        if (_syncing) return;
        SettingsMapper.ApplySeasonalDecor(_config.Current.Settings, _seasonalDecorSwitch.Checked);
        _config.Save();
        _onConfigMutated();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _windowIcon.Dispose();
        }
        base.Dispose(disposing);
    }

    private Label CreateSectionTitle(string text)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = false,
            TextAlign = ContentAlignment.BottomLeft
        };
        _sectionTitles.Add(label);
        return label;
    }

    private SettingsCard CreateCard()
    {
        var card = new SettingsCard(CardRadiusDip);
        _cards.Add(card);
        return card;
    }

    private Panel CreateRow(string text, Control rightControl)
    {
        var row = new Panel { BackColor = Color.Transparent };
        var label = new Label
        {
            Text = text,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _rowLabels.Add(label);
        row.Controls.Add(label);
        row.Controls.Add(rightControl);
        row.Tag = rightControl;
        return row;
    }

    private void LayoutAll()
    {
        SuspendLayout();
        try
        {
            int clientW = S(WindowWidthDip);
            int pad = S(OuterPadDip);
            int cardW = clientW - pad * 2;
            int rowH = S(RowHeightDip);
            int titleH = S(GroupTitleHeightDip);
            int gap = S(GroupGapDip);

            Font sectionFont = ThemeService.CreateFont(SFloat(11f), FontStyle.Bold);
            Font rowFont = ThemeService.CreateFont(SFloat(13f));
            Font smallFont = ThemeService.CreateFont(SFloat(11.5f));

            foreach (Label t in _sectionTitles) t.Font = sectionFont;
            foreach (Label l in _rowLabels) l.Font = rowFont;
            _hotkeyErrorLabel.Font = smallFont;
            _openConfigLink.Font = smallFont;
            _versionLabel.Font = smallFont;

            int y = S(10);

            // General
            _lblGeneralTitle.SetBounds(pad + S(8), y, cardW - S(16), titleH);
            y += titleH + S(4);
            y = LayoutCard(_cardGeneral, pad, y, cardW, rowH, new[] { _rowStartup, _rowStartupMethod, _rowHotkey, _rowCheckUpdates, _rowSeasonalDecor });
            y += gap;

            // Panel
            _lblPanelTitle.SetBounds(pad + S(8), y, cardW - S(16), titleH);
            y += titleH + S(4);
            y = LayoutCard(_cardPanel, pad, y, cardW, rowH, new[] { _rowPanelSize });
            y += gap;

            // Burbuja
            _lblBubbleTitle.SetBounds(pad + S(8), y, cardW - S(16), titleH);
            y += titleH + S(4);
            y = LayoutCard(_cardBubble, pad, y, cardW, rowH, new[] { _rowBubbleDelay });
            y += gap;

            // Escritorio
            _lblDesktopTitle.SetBounds(pad + S(8), y, cardW - S(16), titleH);
            y += titleH + S(4);
            y = LayoutCard(_cardDesktop, pad, y, cardW, rowH, new[] { _rowHideDesktop, _rowHideTray });
            y += S(12);

            // Pie
            int footerH = S(26);
            _footerPanel.SetBounds(pad, y, cardW, footerH);
            _openConfigLink.Location = new Point(S(4), (footerH - _openConfigLink.Height) / 2);
            _versionLabel.Location = new Point(cardW - _versionLabel.Width - S(4), (footerH - _versionLabel.Height) / 2);
            y += footerH + S(12);

            ClientSize = new Size(clientW, y);
        }
        finally
        {
            ResumeLayout(true);
        }
    }

    private int LayoutCard(SettingsCard card, int x, int y, int width, int rowH, Panel[] rows)
    {
        int innerPadX = S(14);
        int curY = 1;
        var dividerYs = new List<int>();
        Panel[] visibleRows = rows.Where(r => r != _rowStartupMethod || _showStartupMethod).ToArray();

        for (int i = 0; i < visibleRows.Length; i++)
        {
            Panel row = visibleRows[i];
            int h = rowH;
            bool isHotkeyWithError = row == _rowHotkey && _showHotkeyError;
            if (isHotkeyWithError) h = rowH + S(18);

            row.SetBounds(1, curY, width - 2, h);

            Control right = (Control)row.Tag!;
            Label label = row.Controls.OfType<Label>().First(l => l != _hotkeyErrorLabel);

            Size rightSize = MeasureRightControl(right);
            int rightX = row.Width - innerPadX - rightSize.Width;
            int rightY = (rowH - rightSize.Height) / 2;
            right.SetBounds(rightX, rightY, rightSize.Width, rightSize.Height);

            label.SetBounds(innerPadX, 0, Math.Max(S(80), rightX - innerPadX - S(10)), rowH);

            if (isHotkeyWithError)
            {
                _hotkeyErrorLabel.SetBounds(innerPadX, rowH - S(4), row.Width - innerPadX * 2, S(18));
            }

            curY += h;
            if (i < visibleRows.Length - 1)
                dividerYs.Add(curY);
        }

        card.SetLayoutInfo(S(CardRadiusDip), S(14), dividerYs);
        card.SetBounds(x, y, width, curY + 1);
        return y + card.Height;
    }

    private Size MeasureRightControl(Control c)
    {
        if (c is AppleSwitch) return new Size(S(40), S(22));
        if (c == _startupMethodSeg) return new Size(S(288), S(28));
        if (c == _panelSizeSeg) return new Size(S(216), S(28));
        if (c == _bubbleDelaySeg) return new Size(S(168), S(28));
        if (c == _hotkeyBox) return new Size(S(186), S(28));
        return new Size(S(120), S(28));
    }

    private void ApplyDwmTitleBarTheme()
    {
        if (!IsHandleCreated) return;
        try
        {
            int useDark = (!_theme.IsLight && !_theme.IsHighContrast) ? 1 : 0;
            Win32.DwmSetWindowAttribute(Handle, Win32.DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
        }
        catch
        {
            // En versiones antiguas de Windows 10 el atributo puede no estar soportado.
        }
    }

    private static Color ResolveCardBackground(ThemePalette theme)
    {
        if (theme.IsHighContrast) return SystemColors.Window;
        return theme.IsLight
            ? Color.FromArgb(255, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(255, 0x2C, 0x2C, 0x2E);
    }

    private static Color ResolveSeparatorColor(ThemePalette theme)
    {
        if (theme.IsHighContrast) return SystemColors.WindowFrame;
        return theme.IsLight
            ? Color.FromArgb(255, 0xE5, 0xE5, 0xEA)
            : Color.FromArgb(255, 0x3A, 0x3A, 0x3C);
    }

    private int S(int dip) => (int)Math.Round(dip * _scale);
    private float SFloat(float dip) => dip * _scale;

    // =========================================================================
    // Controles visuales estilo Ajustes de Apple (accesibles por teclado)
    // =========================================================================

    private sealed class SettingsCard : Panel
    {
        private int _radius;
        private int _dividerInset = 14;
        private List<int> _dividerYs = new();
        private Color _cardBack = Color.FromArgb(255, 0x2C, 0x2C, 0x2E);
        private Color _border = Color.FromArgb(26, 255, 255, 255);
        private Color _separator = Color.FromArgb(255, 0x3A, 0x3A, 0x3C);
        private bool _highContrast;

        public SettingsCard(int radius)
        {
            _radius = radius;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void ApplyColors(Color cardBack, Color border, Color separator, bool highContrast)
        {
            _cardBack = cardBack;
            _border = border;
            _separator = separator;
            _highContrast = highContrast;
            BackColor = cardBack;
            foreach (Control child in Controls) child.BackColor = cardBack;
            Invalidate();
        }

        public void SetLayoutInfo(int radius, int dividerInset, List<int> dividerYs)
        {
            _radius = radius;
            _dividerInset = dividerInset;
            _dividerYs = dividerYs;
            UpdateRegion();
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateRegion();
        }

        private void UpdateRegion()
        {
            if (Width <= 2 || Height <= 2) return;
            using GraphicsPath path = CreateRoundedRect(new RectangleF(0, 0, Width, Height), _radius);
            Region?.Dispose();
            Region = new Region(path);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rect = new(0.5f, 0.5f, Width - 1f, Height - 1f);
            using GraphicsPath path = CreateRoundedRect(rect, _radius);
            using (var fill = new SolidBrush(_cardBack)) g.FillPath(fill, path);

            Color borderCol = _highContrast ? SystemColors.WindowFrame : _border;
            using (var pen = new Pen(borderCol, _highContrast ? 1.5f : 1f)) g.DrawPath(pen, path);

            using var sepPen = new Pen(_separator, 1f);
            foreach (int dy in _dividerYs)
            {
                g.DrawLine(sepPen, _dividerInset, dy, Width - _dividerInset, dy);
            }
        }
    }

    private sealed class AppleSwitch : Control
    {
        private bool _checked;
        private bool _hovered;
        private ThemePalette _theme = ThemeService.ReadFromSystem();
        private Color _parentBack = Color.FromArgb(255, 0x2C, 0x2C, 0x2E);

        public event EventHandler? CheckedChanged;

        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                AccessibleDescription = _checked ? "Activado" : "Desactivado";
                Invalidate();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public AppleSwitch(string accessibleName)
        {
            AccessibleName = accessibleName;
            AccessibleRole = AccessibleRole.CheckButton;
            AccessibleDescription = "Desactivado";
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        }

        public void ApplyTheme(ThemePalette theme, Color parentBack)
        {
            _theme = theme;
            _parentBack = parentBack;
            BackColor = parentBack;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Space or Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                Checked = !Checked;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(_parentBack);

            float pad = 2f;
            RectangleF track = new(pad, pad, Width - pad * 2, Height - pad * 2);
            float radius = track.Height / 2f;

            Color offColor = _theme.IsHighContrast
                ? SystemColors.ControlDark
                : _theme.IsLight
                    ? (_hovered ? Color.FromArgb(255, 0xC7, 0xC7, 0xCC) : Color.FromArgb(255, 0xD1, 0xD1, 0xD6))
                    : (_hovered ? Color.FromArgb(255, 0x52, 0x52, 0x56) : Color.FromArgb(255, 0x48, 0x48, 0x4A));
            Color trackColor = _checked ? _theme.Accent : offColor;

            using (GraphicsPath trackPath = CreateRoundedRect(track, radius))
            using (var trackBrush = new SolidBrush(trackColor))
            {
                g.FillPath(trackBrush, trackPath);
            }

            if (Focused)
            {
                RectangleF focusRect = new(0.8f, 0.8f, Width - 1.6f, Height - 1.6f);
                using GraphicsPath focusPath = CreateRoundedRect(focusRect, focusRect.Height / 2f);
                using var focusPen = new Pen(_theme.Accent, 1.6f);
                g.DrawPath(focusPen, focusPath);
            }

            float knobMargin = 2f;
            float knobDia = track.Height - knobMargin * 2f;
            float knobX = _checked ? track.Right - knobMargin - knobDia : track.Left + knobMargin;
            float knobY = track.Top + knobMargin;
            RectangleF knob = new(knobX, knobY, knobDia, knobDia);

            using (var shadow = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
                g.FillEllipse(shadow, knob.X, knob.Y + 0.8f, knob.Width, knob.Height);
            using (var knobBrush = new SolidBrush(Color.White))
                g.FillEllipse(knobBrush, knob);
        }
    }

    private sealed class SegmentedControl : Control
    {
        private readonly string[] _options;
        private int _selectedIndex;
        private int _hoverIndex = -1;
        private ThemePalette _theme = ThemeService.ReadFromSystem();
        private Color _parentBack = Color.FromArgb(255, 0x2C, 0x2C, 0x2E);

        public event EventHandler? SelectedIndexChanged;

        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                int clamped = Math.Clamp(value, 0, _options.Length - 1);
                if (_selectedIndex == clamped) return;
                _selectedIndex = clamped;
                AccessibleDescription = _options[_selectedIndex];
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public SegmentedControl(string accessibleName, string[] options)
        {
            _options = options;
            AccessibleName = accessibleName;
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleDescription = options.Length > 0 ? options[0] : string.Empty;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        }

        public void ApplyTheme(ThemePalette theme, Color parentBack)
        {
            _theme = theme;
            _parentBack = parentBack;
            BackColor = parentBack;
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
            => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = IndexAt(e.X);
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                int idx = IndexAt(e.X);
                if (idx >= 0) SelectedIndex = idx;
            }
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left)
            {
                SelectedIndex = Math.Max(0, _selectedIndex - 1);
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Right)
            {
                SelectedIndex = Math.Min(_options.Length - 1, _selectedIndex + 1);
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        private int IndexAt(int x)
        {
            if (_options.Length == 0 || Width <= 0) return -1;
            float segW = Width / (float)_options.Length;
            return Math.Clamp((int)(x / segW), 0, _options.Length - 1);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(_parentBack);

            RectangleF outer = new(0.5f, 0.5f, Width - 1f, Height - 1f);
            float outerRadius = 8f;
            Color trackBg = _theme.IsHighContrast
                ? SystemColors.Control
                : _theme.IsLight
                    ? Color.FromArgb(255, 0xEE, 0xEE, 0xF0)
                    : Color.FromArgb(255, 0x1C, 0x1C, 0x1E);

            using (GraphicsPath trackPath = CreateRoundedRect(outer, outerRadius))
            using (var trackBrush = new SolidBrush(trackBg))
            {
                g.FillPath(trackBrush, trackPath);
            }

            float segW = (Width - 4f) / _options.Length;
            using Font font = ThemeService.CreateFont(11.5f);
            using Font activeFont = ThemeService.CreateFont(11.5f, FontStyle.Bold);
            using var fmt = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };

            for (int i = 0; i < _options.Length; i++)
            {
                RectangleF segRect = new(2f + i * segW, 2f, segW, Height - 4f);
                bool active = i == _selectedIndex;
                if (active)
                {
                    Color pillBg = _theme.IsHighContrast
                        ? SystemColors.Highlight
                        : _theme.IsLight
                            ? Color.White
                            : Color.FromArgb(255, 0x3A, 0x3A, 0x3C);
                    using GraphicsPath pill = CreateRoundedRect(segRect, 6f);
                    using var brush = new SolidBrush(pillBg);
                    g.FillPath(brush, pill);
                    if (_theme.IsLight && !_theme.IsHighContrast)
                    {
                        using var pen = new Pen(Color.FromArgb(24, 0, 0, 0), 1f);
                        g.DrawPath(pen, pill);
                    }
                }
                else if (i == _hoverIndex)
                {
                    using GraphicsPath pill = CreateRoundedRect(segRect, 6f);
                    using var brush = new SolidBrush(_theme.HoverFill);
                    g.FillPath(brush, pill);
                }

                Color textColor = active
                    ? (_theme.IsHighContrast ? SystemColors.HighlightText : _theme.TextPrimary)
                    : _theme.TextSecondary;
                using var textBrush = new SolidBrush(textColor);
                g.DrawString(_options[i], active ? activeFont : font, textBrush, segRect, fmt);
            }

            if (Focused)
            {
                using GraphicsPath focusPath = CreateRoundedRect(outer, outerRadius);
                using var pen = new Pen(_theme.Accent, 1.5f);
                g.DrawPath(pen, focusPath);
            }
        }
    }

    private sealed class HotkeyRecorderBox : Control
    {
        private string _displayText = "Ctrl + Shift + Espacio";
        private bool _recording;
        private bool _hovered;
        private ThemePalette _theme = ThemeService.ReadFromSystem();
        private Color _parentBack = Color.FromArgb(255, 0x2C, 0x2C, 0x2E);

        public bool IsRecording => _recording;

        public event Action<string, string>? HotkeyCaptured;
        public event Action<string>? ValidationError;
        public event Action? RecordingStarted;

        public HotkeyRecorderBox(string accessibleName)
        {
            AccessibleName = accessibleName;
            AccessibleRole = AccessibleRole.PushButton;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        }

        public void SetHotkeyText(string text)
        {
            _displayText = text;
            AccessibleDescription = text;
            Invalidate();
        }

        public void ApplyTheme(ThemePalette theme, Color parentBack)
        {
            _theme = theme;
            _parentBack = parentBack;
            BackColor = parentBack;
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData) => _recording || base.IsInputKey(keyData);

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            StartRecording();
            base.OnClick(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            if (_recording)
            {
                _recording = false;
                Invalidate();
            }
            base.OnLostFocus(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!_recording)
            {
                if (e.KeyCode is Keys.Space or Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    StartRecording();
                    return;
                }
                base.OnKeyDown(e);
                return;
            }

            e.Handled = true;
            e.SuppressKeyPress = true;

            if (e.KeyCode == Keys.Escape && e.Modifiers == Keys.None)
            {
                _recording = false;
                Invalidate();
                return;
            }

            if (SettingsMapper.IsModifierOnlyKey(e.KeyCode))
            {
                // El usuario todavía está manteniendo Ctrl/Shift/Alt esperando la tecla principal.
                return;
            }

            _recording = false;
            Invalidate();

            if (!SettingsMapper.TryBuildHotkey(e.KeyData, out string mods, out string keyName, out string? error))
            {
                ValidationError?.Invoke(error ?? "Atajo no válido.");
                return;
            }

            HotkeyCaptured?.Invoke(mods, keyName);
        }

        private void StartRecording()
        {
            _recording = true;
            RecordingStarted?.Invoke();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(_parentBack);

            RectangleF rect = new(0.75f, 0.75f, Width - 1.5f, Height - 1.5f);
            float radius = 8f;

            Color bg = _theme.IsHighContrast
                ? SystemColors.Window
                : _theme.IsLight
                    ? (_hovered ? Color.FromArgb(255, 0xE8, 0xE8, 0xEC) : Color.FromArgb(255, 0xEE, 0xEE, 0xF0))
                    : (_hovered ? Color.FromArgb(255, 0x26, 0x26, 0x29) : Color.FromArgb(255, 0x1C, 0x1C, 0x1E));

            using (GraphicsPath path = CreateRoundedRect(rect, radius))
            {
                using (var fill = new SolidBrush(bg)) g.FillPath(fill, path);
                Color borderColor = (_recording || Focused)
                    ? _theme.Accent
                    : (_theme.IsHighContrast ? SystemColors.WindowFrame : _theme.Border);
                using var pen = new Pen(borderColor, (_recording || Focused) ? 1.5f : 1f);
                g.DrawPath(pen, path);
            }

            string text = _recording ? "Presiona el nuevo atajo…" : _displayText;
            Color textColor = _recording ? _theme.Accent : _theme.TextPrimary;
            using Font font = ThemeService.CreateFont(11.5f, _recording ? FontStyle.Regular : FontStyle.Bold);
            using var brush = new SolidBrush(textColor);
            using var fmt = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };
            g.DrawString(text, font, brush, rect, fmt);
        }
    }

    private static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        float d = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
        var path = new GraphicsPath();
        if (d <= 0.5f)
        {
            path.AddRectangle(bounds);
            return path;
        }
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
