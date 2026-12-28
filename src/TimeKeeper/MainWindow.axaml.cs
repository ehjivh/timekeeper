using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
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
    private int _lastTimeCharCount = 5;
    private bool _isInitializing = true;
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

        Closing += OnWindowClosing;

        _isInitializing = false;
        ApplyTheme();
        UpdateDisplay();
        UpdateButtonStates();
        UpdateFontSizes();
    }

    private void LoadSettings()
    {
        AppSettings settings = _settingsStore.Load();

        InitialTimeBox.Text = TimeParser.NormalizeToMinutesSeconds(settings.InitialTime, AppSettings.DefaultInitialTime);
        Bell1Box.Text = TimeParser.NormalizeToMinutesSeconds(settings.Bell1, AppSettings.DefaultBell1);
        Bell2Box.Text = TimeParser.NormalizeToMinutesSeconds(settings.Bell2, AppSettings.DefaultBell2);
        Bell3Box.Text = TimeParser.NormalizeToMinutesSeconds(settings.Bell3, AppSettings.DefaultBell3);
        MessageBox.Text = settings.Message;

        _currentTheme = ThemeDefinition.ParseThemeId(settings.Theme);
        SelectThemeComboItem(_currentTheme);

        ApplyTimeInputsToEngine();
        _engine.Standby();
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
            Theme = ThemeDefinition.ToKey(_currentTheme)
        };
        _settingsStore.Save(settings);
    }

    private static string GetValidTimeOrDefault(string? text, string fallback)
    {
        return TimeParser.NormalizeToMinutesSeconds(text, fallback);
    }

    private void SelectThemeComboItem(ThemeId themeId)
    {
        string targetKey = ThemeDefinition.ToKey(themeId);
        foreach (object? item in ThemeComboBox.Items)
        {
            if (item is ComboBoxItem comboItem &&
                string.Equals(comboItem.Tag as string, targetKey, StringComparison.OrdinalIgnoreCase))
            {
                ThemeComboBox.SelectedItem = comboItem;
                return;
            }
        }

        ThemeComboBox.SelectedIndex = 0;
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
        TimeText.Text = formatted;
        StateText.Text = _engine.StatusText;

        if (formatted.Length != _lastTimeCharCount)
        {
            _lastTimeCharCount = formatted.Length;
            UpdateFontSizes();
        }
    }

    private void UpdateButtonStates()
    {
        StartButton.IsEnabled = _engine.State != TimerState.Running;
        PauseButton.IsEnabled = _engine.State == TimerState.Running;
    }

    private void ApplyTheme()
    {
        ThemePalette palette = ThemeDefinition.GetPalette(_currentTheme, _engine.Phase);
        var bg = new SolidColorBrush(Color.Parse(palette.BackgroundHex));
        var timeFg = new SolidColorBrush(Color.Parse(palette.TimeTextHex));
        var stateFg = new SolidColorBrush(Color.Parse(palette.StateTextHex));
        var msgFg = new SolidColorBrush(Color.Parse(palette.MessageTextHex));

        Background = bg;
        RootContainer.Background = bg;
        TimeText.Foreground = timeFg;
        StateText.Foreground = stateFg;
        MessageBox.Foreground = msgFg;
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
        if (_isInitializing)
        {
            return;
        }

        ApplyTimeInputsToEngine();
        if (_engine.State == TimerState.Standby)
        {
            UpdateDisplay();
        }

        SaveSettings();
    }

    private void OnTimeInputLostFocus(object? sender, RoutedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        if (sender is TextBox box &&
            TimeParser.TryParseMilliseconds(box.Text, out long ms))
        {
            box.Text = TimeFormatter.FormatMinutesSeconds(ms);
        }

        ApplyTimeInputsToEngine();
        if (_engine.State == TimerState.Standby)
        {
            UpdateDisplay();
        }

        SaveSettings();
    }

    private void OnThemeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        if (ThemeComboBox.SelectedItem is ComboBoxItem item && item.Tag is string key)
        {
            _currentTheme = ThemeDefinition.ParseThemeId(key);
            ApplyTheme();
            SaveSettings();
        }
    }

    private void OnMessageChanged(object? sender, TextChangedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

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

    private void OnSoundCheckClick(object? sender, RoutedEventArgs e)
    {
        _chimePlayer.Play(1);
        DisplayArea.Focus();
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
        _timer.Stop();
        SaveSettings();
        _sleepPreventer.Dispose();
        _chimePlayer.Dispose();
    }
}
