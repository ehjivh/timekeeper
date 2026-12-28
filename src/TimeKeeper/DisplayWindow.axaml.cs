using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using TimeKeeper.Core;

namespace TimeKeeper;

public partial class DisplayWindow : Window
{
    private int _lastTimeCharCount = 5;
    private bool _isFullscreen;
    private WindowState _previousWindowState = WindowState.Normal;

    public DisplayWindow()
    {
        InitializeComponent();
        AddHandler(InputElement.KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
    }

    public void UpdateState(string formattedTime, string statusText, string message)
    {
        TimeText.Text = formattedTime;
        StateText.Text = statusText;
        MessageText.Text = message;

        if (formattedTime.Length != _lastTimeCharCount)
        {
            _lastTimeCharCount = formattedTime.Length;
            UpdateFontSizes();
        }
    }

    public void ApplyPalette(ThemePalette palette)
    {
        var bg = new SolidColorBrush(Color.Parse(palette.BackgroundHex));
        var timeFg = new SolidColorBrush(Color.Parse(palette.TimeTextHex));
        var stateFg = new SolidColorBrush(Color.Parse(palette.StateTextHex));
        var msgFg = new SolidColorBrush(Color.Parse(palette.MessageTextHex));

        Background = bg;
        DisplayArea.Background = bg;
        TimeText.Foreground = timeFg;
        StateText.Foreground = stateFg;
        MessageText.Foreground = msgFg;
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
        MessageText.FontSize = metrics.MessageFontSize;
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
    }

    private void OnDisplayDoubleTapped(object? sender, TappedEventArgs e)
    {
        ToggleFullscreen();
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
        }
    }

    private void OnDisplayAreaSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        UpdateFontSizes();
    }
}
