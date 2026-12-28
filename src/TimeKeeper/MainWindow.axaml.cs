using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using TimeKeeper.Core;
using TimeKeeper.Services;

namespace TimeKeeper;

public partial class MainWindow : Window
{
    private readonly TimerEngine _engine = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly ChimePlayer _chimePlayer = new();
    private readonly SleepPreventer _sleepPreventer = new();
    private readonly DispatcherTimer _timer;

    private ThemeId _currentTheme = ThemeId.Default;
    private AppearanceMode _currentAppearance = AppearanceMode.Dark;
    private TimerMode _currentMode = TimerMode.CountUp;
    private bool _dualScreenEnabled;
    private string? _selectedTemplateId;
    private List<TimerTemplate> _userTemplates = new();

    private DisplayWindow? _displayWindow;
    private SettingsWindow? _settingsWindow;

    private int _lastTimeCharCount = 5;
    private bool _isInitializing = true;
    private bool _isUpdatingUi;
    private bool _isClosingMainWindow;
    private bool _hasHandledInitialOpened;
    private bool _isFullscreen;
    private WindowState _previousWindowState = WindowState.Normal;

    public MainWindow()
    {
        InitializeComponent();

        // Intercept F11, Escape, and Space during tunneling so focus remains predictable.
        AddHandler(InputElement.KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);

        LoadSettings();

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(50)
        };
        _timer.Tick += OnTimerTick;
        _timer.Start();

        if (Application.Current is not null)
        {
            Application.Current.ActualThemeVariantChanged += OnActualThemeVariantChanged;
        }

        Opened += OnMainWindowOpened;
        Closing += OnWindowClosing;

        _isInitializing = false;
        UpdateModeUi();
        ApplyTheme();
        UpdateDisplay();
        UpdateButtonStates();
        UpdateFontSizes();
    }

    private void LoadSettings()
    {
        AppSettings settings = _settingsStore.Load();

        _userTemplates = TemplateCatalog.SanitizeUserTemplates(settings.UserTemplates);
        _selectedTemplateId = TemplateCatalog.FindById(settings.SelectedTemplateId, _userTemplates)?.Id;

        _currentTheme = ThemeDefinition.ParseThemeId(settings.Theme);
        _currentAppearance = ThemeDefinition.ParseAppearanceMode(settings.Appearance);
        _currentMode = TimerModeHelper.Parse(settings.TimerMode);
        _dualScreenEnabled = settings.DualScreenEnabled;

        InitialTimeBox.Text = TimeParser.NormalizeToMinutesSeconds(settings.InitialTime, AppSettings.DefaultInitialTime);
        Bell1Box.Text = TimeParser.NormalizeToMinutesSeconds(settings.Bell1, AppSettings.DefaultBell1);
        Bell2Box.Text = TimeParser.NormalizeToMinutesSeconds(settings.Bell2, AppSettings.DefaultBell2);
        Bell3Box.Text = TimeParser.NormalizeToMinutesSeconds(settings.Bell3, AppSettings.DefaultBell3);
        MessageBox.Text = settings.Message;

        _engine.SetMode(_currentMode);
        ApplyTimeInputsToEngine();
        _engine.Standby();

        RebuildTemplateComboBox();
    }

    private void SaveSettings()
    {
        if (_isInitializing)
        {
            return;
        }

        var settings = new AppSettings
        {
            InitialTime = GetValidTimeOrDefault(InitialTimeBox.Text, AppSettings.DefaultInitialTime),
            Bell1 = GetValidTimeOrDefault(Bell1Box.Text, AppSettings.DefaultBell1),
            Bell2 = GetValidTimeOrDefault(Bell2Box.Text, AppSettings.DefaultBell2),
            Bell3 = GetValidTimeOrDefault(Bell3Box.Text, AppSettings.DefaultBell3),
            Message = MessageBox.Text ?? string.Empty,
            Theme = ThemeDefinition.ToKey(_currentTheme),
            Appearance = ThemeDefinition.ToKey(_currentAppearance),
            TimerMode = TimerModeHelper.ToKey(_currentMode),
            DualScreenEnabled = _dualScreenEnabled,
            SelectedTemplateId = _selectedTemplateId,
            UserTemplates = _userTemplates.Select(t => t.Clone()).ToList()
        };
        _settingsStore.Save(settings);
    }

    private static string GetValidTimeOrDefault(string? text, string fallback)
    {
        return TimeParser.NormalizeToMinutesSeconds(text, fallback);
    }

    private void RebuildTemplateComboBox()
    {
        _isUpdatingUi = true;
        try
        {
            TemplateComboBox.Items.Clear();
            ComboBoxItem? selectedItem = null;

            foreach (TimerTemplate template in TemplateCatalog.GetAllTemplates(_userTemplates))
            {
                var item = new ComboBoxItem
                {
                    Content = template.Name,
                    Tag = template.Id
                };
                TemplateComboBox.Items.Add(item);

                if (_selectedTemplateId is not null &&
                    string.Equals(template.Id, _selectedTemplateId, StringComparison.Ordinal))
                {
                    selectedItem = item;
                }
            }

            TemplateComboBox.SelectedItem = selectedItem;
        }
        finally
        {
            _isUpdatingUi = false;
        }
    }

    private void ClearSelectedTemplate()
    {
        if (_selectedTemplateId is null && TemplateComboBox.SelectedIndex == -1)
        {
            return;
        }

        _selectedTemplateId = null;
        _isUpdatingUi = true;
        try
        {
            TemplateComboBox.SelectedIndex = -1;
        }
        finally
        {
            _isUpdatingUi = false;
        }
    }

    private void ApplyTemplate(TimerTemplate template)
    {
        _isUpdatingUi = true;
        try
        {
            InitialTimeBox.Text = TimeParser.NormalizeToMinutesSeconds(template.InitialTime, AppSettings.DefaultInitialTime);
            Bell1Box.Text = TimeParser.NormalizeToMinutesSeconds(template.Bell1, AppSettings.DefaultBell1);
            Bell2Box.Text = TimeParser.NormalizeToMinutesSeconds(template.Bell2, AppSettings.DefaultBell2);
            Bell3Box.Text = TimeParser.NormalizeToMinutesSeconds(template.Bell3, AppSettings.DefaultBell3);
            MessageBox.Text = template.Message ?? string.Empty;

            _currentMode = TimerModeHelper.Parse(template.Mode);
            _engine.SetMode(_currentMode);
            _selectedTemplateId = template.Id;
        }
        finally
        {
            _isUpdatingUi = false;
        }

        ApplyTimeInputsToEngine();
        _engine.Standby();
        _sleepPreventer.SetActive(false);

        UpdateModeUi();
        ApplyTheme();
        UpdateDisplay();
        UpdateButtonStates();
        SyncSettingsWindowState();
        SaveSettings();
        DisplayArea.Focus();
    }

    private bool ApplyTimeInputsToEngine()
    {
        bool ok0 = ValidateTimeBox(InitialTimeBox, out long t0);
        bool ok1 = ValidateTimeBox(Bell1Box, out long t1);
        bool ok2 = ValidateTimeBox(Bell2Box, out long t2);
        bool ok3 = ValidateTimeBox(Bell3Box, out long t3);

        if (ok0)
        {
            _engine.SetInitialTime(t0);
        }

        long bell1 = ok1 ? t1 : _engine.Bell1Ms;
        long bell2 = ok2 ? t2 : _engine.Bell2Ms;
        long bell3 = ok3 ? t3 : _engine.Bell3Ms;
        _engine.SetBellTimes(bell1, bell2, bell3);

        return ok0 && ok1 && ok2 && ok3;
    }

    private static bool ValidateTimeBox(TextBox box, out long milliseconds)
    {
        bool valid = TimeParser.TryParseMilliseconds(box.Text, out milliseconds);
        box.Classes.Set("invalid", !valid);
        return valid;
    }

    private void OnMainWindowOpened(object? sender, EventArgs e)
    {
        if (_hasHandledInitialOpened)
        {
            return;
        }

        _hasHandledInitialOpened = true;
        if (_dualScreenEnabled)
        {
            OpenDisplayWindow();
        }
    }

    private void OnStandbyClick(object? sender, RoutedEventArgs e)
    {
        ApplyTimeInputsToEngine();
        _engine.Standby();
        _sleepPreventer.SetActive(false);
        ApplyTheme();
        UpdateDisplay();
        UpdateButtonStates();
        DisplayArea.Focus();
    }

    private void OnStartClick(object? sender, RoutedEventArgs e)
    {
        StartTimer();
        DisplayArea.Focus();
    }

    private void OnPauseClick(object? sender, RoutedEventArgs e)
    {
        PauseTimer();
        DisplayArea.Focus();
    }

    private void StartTimer()
    {
        ApplyTimeInputsToEngine();
        if (_engine.Start(Environment.TickCount64))
        {
            _sleepPreventer.SetActive(true);
            ApplyTheme();
            UpdateDisplay();
            UpdateButtonStates();
        }
    }

    private void PauseTimer()
    {
        if (_engine.Pause(Environment.TickCount64))
        {
            _sleepPreventer.SetActive(false);
            ApplyTheme();
            UpdateDisplay();
            UpdateButtonStates();
        }
    }

    private void ToggleStartPause()
    {
        if (_engine.State == TimerState.Running)
        {
            PauseTimer();
        }
        else
        {
            // Standby -> Start (per spec) and Paused -> Start.
            StartTimer();
        }
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_engine.State != TimerState.Running)
        {
            return;
        }

        TickResult result = _engine.Tick(Environment.TickCount64);
        if (result.TriggeredBells.Count > 0)
        {
            foreach (BellEvent bell in result.TriggeredBells)
            {
                _chimePlayer.Play(bell.BellNumber);
            }

            ApplyTheme();
        }

        UpdateDisplay();
    }

    private void UpdateDisplay()
    {
        string formatted = _engine.FormattedTime;
        string status = _engine.StatusText;
        TimeText.Text = formatted;
        StateText.Text = status;

        if (formatted.Length != _lastTimeCharCount)
        {
            _lastTimeCharCount = formatted.Length;
            UpdateFontSizes();
        }

        SyncDisplayWindow();
    }

    private void SyncDisplayWindow()
    {
        _displayWindow?.UpdateState(_engine.FormattedTime, _engine.StatusText, MessageBox.Text ?? string.Empty);
    }

    private void UpdateButtonStates()
    {
        StartButton.IsEnabled = _engine.State != TimerState.Running;
        PauseButton.IsEnabled = _engine.State == TimerState.Running;
    }

    private void UpdateModeUi()
    {
        ModeIndicatorText.Text = TimerModeHelper.GetShortLabel(_currentMode);
        ToolTip.SetTip(ModeIndicatorText, $"現在のモード: {TimerModeHelper.GetDisplayName(_currentMode)}");

        if (_currentMode == TimerMode.CountDown)
        {
            ToolTip.SetTip(InitialTimeBox, "初期時刻（分:秒・開始時の残り時間）");
            ToolTip.SetTip(Bell1Box, "ベル1（分:秒・残り時間）");
            ToolTip.SetTip(Bell2Box, "ベル2（分:秒・残り時間）");
            ToolTip.SetTip(Bell3Box, "ベル3（分:秒・残り時間）");
        }
        else
        {
            ToolTip.SetTip(InitialTimeBox, "初期時刻（分:秒）");
            ToolTip.SetTip(Bell1Box, "ベル1（分:秒）");
            ToolTip.SetTip(Bell2Box, "ベル2（分:秒）");
            ToolTip.SetTip(Bell3Box, "ベル3（分:秒）");
        }
    }

    private AppearanceMode EffectiveAppearance =>
        _currentAppearance == AppearanceMode.System
            ? ActualThemeVariant == ThemeVariant.Light
                ? AppearanceMode.Light
                : AppearanceMode.Dark
            : _currentAppearance;

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        if (_currentAppearance == AppearanceMode.System && !_isInitializing)
        {
            ApplyTheme();
        }
    }

    private ThemePalette GetCurrentPalette()
    {
        return ThemeDefinition.GetPalette(_currentTheme, _engine.Phase, EffectiveAppearance);
    }

    private void ApplyTheme()
    {
        if (Application.Current is not null)
        {
            Application.Current.RequestedThemeVariant = _currentAppearance switch
            {
                AppearanceMode.Light => ThemeVariant.Light,
                AppearanceMode.System => ThemeVariant.Default,
                _ => ThemeVariant.Dark
            };
        }

        bool isLightAppearance = EffectiveAppearance == AppearanceMode.Light;
        ToolbarBorder.Background = new SolidColorBrush(Color.Parse(isLightAppearance ? "#E8E8E8" : "#1E1E1E"));
        ToolbarBorder.BorderBrush = new SolidColorBrush(Color.Parse(isLightAppearance ? "#CCCCCC" : "#2D2D2D"));
        ModeIndicatorText.Foreground = new SolidColorBrush(Color.Parse(isLightAppearance ? "#333333" : "#E0E0E0"));

        ThemePalette palette = GetCurrentPalette();
        var bg = new SolidColorBrush(Color.Parse(palette.BackgroundHex));
        var timeFg = new SolidColorBrush(Color.Parse(palette.TimeTextHex));
        var stateFg = new SolidColorBrush(Color.Parse(palette.StateTextHex));
        var msgFg = new SolidColorBrush(Color.Parse(palette.MessageTextHex));

        Background = bg;
        RootContainer.Background = bg;
        TimeText.Foreground = timeFg;
        StateText.Foreground = stateFg;
        MessageBox.Foreground = msgFg;
        MessageBox.CaretBrush = msgFg;
        MessageBox.Classes.Set("light-bg", ThemeDefinition.IsLightDisplayBackground(_currentTheme, EffectiveAppearance));

        _displayWindow?.ApplyPalette(palette);
    }

    private void UpdateFontSizes()
    {
        double width = DisplayArea.Bounds.Width;
        double height = DisplayArea.Bounds.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        int charCount = Math.Max(5, TimeText.Text?.Length ?? 5);
        DisplayMetrics metrics = DisplayLayoutCalculator.Calculate(width, height, charCount);
        TimeText.FontSize = metrics.TimeFontSize;
        StateText.FontSize = metrics.StateFontSize;
        MessageBox.FontSize = metrics.MessageFontSize;
    }

    private void SetAppearance(AppearanceMode appearance)
    {
        if (_currentAppearance == appearance)
        {
            return;
        }

        _currentAppearance = appearance;
        ApplyTheme();
        SaveSettings();
    }

    private void SetTheme(ThemeId theme)
    {
        if (_currentTheme == theme)
        {
            return;
        }

        _currentTheme = theme;
        ApplyTheme();
        SaveSettings();
    }

    private void SetTimerMode(TimerMode mode)
    {
        if (_currentMode == mode)
        {
            return;
        }

        _currentMode = mode;
        _engine.SetMode(mode);
        _sleepPreventer.SetActive(false);
        ClearSelectedTemplate();
        UpdateModeUi();
        ApplyTheme();
        UpdateDisplay();
        UpdateButtonStates();
        SaveSettings();
    }

    private void SetDualScreenEnabled(bool enabled)
    {
        _dualScreenEnabled = enabled;
        if (enabled)
        {
            OpenDisplayWindow();
        }
        else
        {
            CloseDisplayWindow();
        }

        SaveSettings();
    }

    private void OpenDisplayWindow()
    {
        if (_displayWindow is not null)
        {
            _displayWindow.Activate();
            return;
        }

        var displayWindow = new DisplayWindow();
        displayWindow.Closed += OnDisplayWindowClosed;
        _displayWindow = displayWindow;
        displayWindow.Show();
        displayWindow.ApplyPalette(GetCurrentPalette());
        displayWindow.UpdateState(_engine.FormattedTime, _engine.StatusText, MessageBox.Text ?? string.Empty);
    }

    private void CloseDisplayWindow()
    {
        DisplayWindow? window = _displayWindow;
        _displayWindow = null;
        if (window is not null)
        {
            window.Closed -= OnDisplayWindowClosed;
            window.Close();
        }
    }

    private void OnDisplayWindowClosed(object? sender, EventArgs e)
    {
        _displayWindow = null;
        if (_isClosingMainWindow)
        {
            return;
        }

        _dualScreenEnabled = false;
        _settingsWindow?.SyncDualScreen(false);
        SaveSettings();
    }

    private (bool Success, string Message) SaveTemplateFromSettings(string name)
    {
        bool ok = TemplateCatalog.TrySaveUserTemplate(
            _userTemplates,
            name,
            GetValidTimeOrDefault(InitialTimeBox.Text, AppSettings.DefaultInitialTime),
            GetValidTimeOrDefault(Bell1Box.Text, AppSettings.DefaultBell1),
            GetValidTimeOrDefault(Bell2Box.Text, AppSettings.DefaultBell2),
            GetValidTimeOrDefault(Bell3Box.Text, AppSettings.DefaultBell3),
            _currentMode,
            MessageBox.Text ?? string.Empty,
            out TimerTemplate? saved,
            out string errorMessage);

        if (!ok || saved is null)
        {
            return (false, errorMessage);
        }

        _selectedTemplateId = saved.Id;
        RebuildTemplateComboBox();
        _settingsWindow?.SyncUserTemplates(_userTemplates);
        SaveSettings();
        return (true, $"「{saved.Name}」を保存しました");
    }

    private bool DeleteTemplateFromSettings(string templateId)
    {
        if (!TemplateCatalog.DeleteUserTemplate(_userTemplates, templateId))
        {
            return false;
        }

        if (string.Equals(_selectedTemplateId, templateId, StringComparison.Ordinal))
        {
            _selectedTemplateId = null;
        }

        RebuildTemplateComboBox();
        _settingsWindow?.SyncUserTemplates(_userTemplates);
        SaveSettings();
        return true;
    }

    private void SyncSettingsWindowState()
    {
        _settingsWindow?.SyncState(
            EffectiveAppearance,
            _currentTheme,
            _currentMode,
            _dualScreenEnabled,
            _userTemplates);
    }

    private void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (_settingsWindow is not null)
        {
            SyncSettingsWindowState();
            _settingsWindow.Activate();
            return;
        }

        var callbacks = new SettingsCallbacks
        {
            OnAppearanceChanged = SetAppearance,
            OnThemeChanged = SetTheme,
            OnModeChanged = SetTimerMode,
            OnDualScreenChanged = SetDualScreenEnabled,
            OnSoundCheck = () => _chimePlayer.Play(1),
            OnSaveTemplate = SaveTemplateFromSettings,
            OnDeleteTemplate = DeleteTemplateFromSettings
        };

        var settingsWindow = new SettingsWindow(
            EffectiveAppearance,
            _currentTheme,
            _currentMode,
            _dualScreenEnabled,
            _userTemplates,
            callbacks);
        settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow = settingsWindow;
        settingsWindow.Show(this);
    }

    private async void OnTimeDoubleTapped(object? sender, TappedEventArgs e)
    {
        var dialog = new ForceTimeDialog(_engine.FormattedTime);
        long? result = await dialog.ShowDialog<long?>(this);
        if (result is long newTimeMs)
        {
            _engine.ForceSetTime(newTimeMs, Environment.TickCount64);
            UpdateDisplay();
        }
    }

    private void OnTimeInputChanged(object? sender, TextChangedEventArgs e)
    {
        if (_isInitializing || _isUpdatingUi)
        {
            return;
        }

        ClearSelectedTemplate();
        ApplyTimeInputsToEngine();
        if (_engine.State == TimerState.Standby)
        {
            UpdateDisplay();
        }

        SaveSettings();
    }

    private void OnTimeInputLostFocus(object? sender, RoutedEventArgs e)
    {
        if (_isInitializing || _isUpdatingUi)
        {
            return;
        }

        if (sender is TextBox box &&
            TimeParser.TryParseMilliseconds(box.Text, out long ms))
        {
            _isUpdatingUi = true;
            try
            {
                box.Text = TimeFormatter.FormatMinutesSeconds(ms);
            }
            finally
            {
                _isUpdatingUi = false;
            }
        }

        ApplyTimeInputsToEngine();
        if (_engine.State == TimerState.Standby)
        {
            UpdateDisplay();
        }

        SaveSettings();
    }

    private void OnTemplateSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _isUpdatingUi)
        {
            return;
        }

        if (TemplateComboBox.SelectedItem is ComboBoxItem item && item.Tag is string templateId)
        {
            TimerTemplate? template = TemplateCatalog.FindById(templateId, _userTemplates);
            if (template is not null)
            {
                ApplyTemplate(template);
            }
        }
    }

    private void OnMessageChanged(object? sender, TextChangedEventArgs e)
    {
        if (_isInitializing || _isUpdatingUi)
        {
            return;
        }

        ClearSelectedTemplate();
        SyncDisplayWindow();
        SaveSettings();
    }

    private void OnMessageLostFocus(object? sender, RoutedEventArgs e)
    {
        SaveSettings();
    }

    private void OnMessageKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SaveSettings();
            DisplayArea.Focus();
            e.Handled = true;
        }
    }

    private void OnFullscreenClick(object? sender, RoutedEventArgs e)
    {
        ToggleFullscreen();
        DisplayArea.Focus();
    }

    private void ToggleFullscreen()
    {
        if (_isFullscreen)
        {
            ExitFullscreen();
        }
        else
        {
            _previousWindowState = WindowState;
            WindowState = WindowState.FullScreen;
            _isFullscreen = true;
            FullscreenButton.Content = "解除";
        }
    }

    private void ExitFullscreen()
    {
        if (!_isFullscreen)
        {
            return;
        }

        WindowState = _previousWindowState == WindowState.FullScreen
            ? WindowState.Normal
            : _previousWindowState;
        _isFullscreen = false;
        FullscreenButton.Content = "全画面";
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11)
        {
            ToggleFullscreen();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && _isFullscreen)
        {
            ExitFullscreen();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Space)
        {
            IInputElement? focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            if (focused is TextBox || focused is ComboBox { IsDropDownOpen: true })
            {
                return;
            }

            ToggleStartPause();
            e.Handled = true;
        }
    }

    private void OnDisplayAreaPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source == DisplayArea || e.Source == TimeHitArea || e.Source == TimeText || e.Source == StateText)
        {
            DisplayArea.Focus();
        }
    }

    private void OnDisplayAreaSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        UpdateFontSizes();
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        _isClosingMainWindow = true;
        _timer.Stop();
        SaveSettings();
        _settingsWindow?.Close();
        CloseDisplayWindow();
        _sleepPreventer.Dispose();
        _chimePlayer.Dispose();
    }
}
