using Avalonia.Controls;
using Avalonia.Interactivity;
using TimeKeeper.Core;

namespace TimeKeeper;

public partial class ForceTimeDialog : Window
{
    public ForceTimeDialog()
        : this("00:00")
    {
    }

    public ForceTimeDialog(string currentTimeText)
    {
        InitializeComponent();
        TimeInputBox.Text = currentTimeText;
        Opened += OnDialogOpened;
    }

    private void OnDialogOpened(object? sender, EventArgs e)
    {
        TimeInputBox.Focus();
        TimeInputBox.SelectAll();
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e)
    {
        if (TimeParser.TryParseMilliseconds(TimeInputBox.Text, out long ms))
        {
            Close(ms);
            return;
        }

        ErrorText.Text = "時刻の形式が正しくありません（例: 15:00、-5:00、90:00）";
        ErrorText.IsVisible = true;
        TimeInputBox.Focus();
        TimeInputBox.SelectAll();
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }
}
