using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using TimeKeeper.Core;

namespace TimeKeeper;

internal sealed class SettingsCallbacks
{
    public required Action<AppearanceMode> OnAppearanceChanged { get; init; }
    public required Action<ThemeId> OnThemeChanged { get; init; }
    public required Action<TimerMode> OnModeChanged { get; init; }
    public required Action<bool> OnDualScreenChanged { get; init; }
    public required Action OnSoundCheck { get; init; }
    public required Func<string, (bool Success, string Message)> OnSaveTemplate { get; init; }
    public required Func<string, bool> OnDeleteTemplate { get; init; }
}

public partial class SettingsWindow : Window
{
    private readonly SettingsCallbacks? _callbacks;
    private bool _isSyncing;

    public SettingsWindow()
    {
        InitializeComponent();
    }

    internal SettingsWindow(
        AppearanceMode appearance,
        ThemeId theme,
        TimerMode mode,
        bool dualScreenEnabled,
        IReadOnlyList<TimerTemplate> userTemplates,
        SettingsCallbacks callbacks)
    {
        InitializeComponent();
        _callbacks = callbacks;
        SyncState(appearance, theme, mode, dualScreenEnabled, userTemplates);
    }

    public void SyncState(
        AppearanceMode appearance,
        ThemeId theme,
        TimerMode mode,
        bool dualScreenEnabled,
        IReadOnlyList<TimerTemplate> userTemplates)
    {
        _isSyncing = true;
        try
        {
            SelectComboItemByTag(AppearanceComboBox, ThemeDefinition.ToKey(appearance));
            SelectComboItemByTag(ThemeComboBox, ThemeDefinition.ToKey(theme));
            SelectComboItemByTag(ModeComboBox, TimerModeHelper.ToKey(mode));
            DualScreenCheckBox.IsChecked = dualScreenEnabled;
            PopulateUserTemplates(userTemplates);
        }
        finally
        {
            _isSyncing = false;
        }
    }

    public void SyncDualScreen(bool enabled)
    {
        _isSyncing = true;
        try
        {
            DualScreenCheckBox.IsChecked = enabled;
        }
        finally
        {
            _isSyncing = false;
        }
    }

    public void SyncUserTemplates(IReadOnlyList<TimerTemplate> userTemplates)
    {
        _isSyncing = true;
        try
        {
            PopulateUserTemplates(userTemplates);
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void PopulateUserTemplates(IReadOnlyList<TimerTemplate> userTemplates)
    {
        string? previousSelectedId = (UserTemplateListBox.SelectedItem as ListBoxItem)?.Tag as string;

        UserTemplateListBox.Items.Clear();
        ListBoxItem? itemToSelect = null;

        foreach (TimerTemplate template in userTemplates)
        {
            string modeLabel = TimerModeHelper.GetShortLabel(TimerModeHelper.Parse(template.Mode));
            string display = $"{template.Name}（{template.InitialTime} / {modeLabel} / ベル {template.Bell1}, {template.Bell2}, {template.Bell3}）";
            var item = new ListBoxItem
            {
                Content = display,
                Tag = template.Id
            };
            UserTemplateListBox.Items.Add(item);

            if (previousSelectedId is not null &&
                string.Equals(template.Id, previousSelectedId, StringComparison.Ordinal))
            {
                itemToSelect = item;
            }
        }

        bool hasItems = userTemplates.Count > 0;
        NoUserTemplatesText.IsVisible = !hasItems;
        UserTemplateListBox.IsVisible = hasItems;
        UserTemplateListBox.SelectedItem = itemToSelect;
        DeleteTemplateButton.IsEnabled = itemToSelect is not null;
    }

    private static void SelectComboItemByTag(ComboBox comboBox, string tag)
    {
        foreach (object? item in comboBox.Items)
        {
            if (item is ComboBoxItem comboItem &&
                string.Equals(comboItem.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
            {
                comboBox.SelectedItem = comboItem;
                return;
            }
        }

        comboBox.SelectedIndex = 0;
    }

    private void ShowStatus(string message, bool isError)
    {
        bool isLight = ActualThemeVariant == ThemeVariant.Light;
        string colorHex = isError
            ? (isLight ? "#C62828" : "#FF6B6B")
            : (isLight ? "#1E7E34" : "#4CD964");

        TemplateStatusText.Text = message;
        TemplateStatusText.Foreground = new SolidColorBrush(Color.Parse(colorHex));
        TemplateStatusText.IsVisible = true;
    }

    private void SaveTemplate()
    {
        if (_callbacks is null)
        {
            return;
        }

        (bool success, string message) = _callbacks.OnSaveTemplate(TemplateNameBox.Text ?? string.Empty);
        ShowStatus(message, isError: !success);
        if (success)
        {
            TemplateNameBox.Text = string.Empty;
        }
        else
        {
            TemplateNameBox.Focus();
        }
    }

    private void OnAppearanceSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isSyncing || _callbacks is null)
        {
            return;
        }

        if (AppearanceComboBox.SelectedItem is ComboBoxItem item && item.Tag is string key)
        {
            _callbacks.OnAppearanceChanged(ThemeDefinition.ParseAppearanceMode(key));
        }
    }

    private void OnThemeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isSyncing || _callbacks is null)
        {
            return;
        }

        if (ThemeComboBox.SelectedItem is ComboBoxItem item && item.Tag is string key)
        {
            _callbacks.OnThemeChanged(ThemeDefinition.ParseThemeId(key));
        }
    }

    private void OnModeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isSyncing || _callbacks is null)
        {
            return;
        }

        if (ModeComboBox.SelectedItem is ComboBoxItem item && item.Tag is string key)
        {
            _callbacks.OnModeChanged(TimerModeHelper.Parse(key));
        }
    }

    private void OnDualScreenCheckedChanged(object? sender, RoutedEventArgs e)
    {
        if (_isSyncing || _callbacks is null)
        {
            return;
        }

        _callbacks.OnDualScreenChanged(DualScreenCheckBox.IsChecked == true);
    }

    private void OnSoundCheckClick(object? sender, RoutedEventArgs e)
    {
        _callbacks?.OnSoundCheck();
    }

    private void OnSaveTemplateClick(object? sender, RoutedEventArgs e)
    {
        SaveTemplate();
    }

    private void OnTemplateNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SaveTemplate();
            e.Handled = true;
        }
    }

    private void OnUserTemplateSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        DeleteTemplateButton.IsEnabled = UserTemplateListBox.SelectedItem is ListBoxItem;
    }

    private void OnDeleteTemplateClick(object? sender, RoutedEventArgs e)
    {
        if (_callbacks is null)
        {
            return;
        }

        if (UserTemplateListBox.SelectedItem is ListBoxItem item && item.Tag is string templateId)
        {
            bool deleted = _callbacks.OnDeleteTemplate(templateId);
            if (deleted)
            {
                ShowStatus("テンプレートを削除しました", isError: false);
            }
            else
            {
                ShowStatus("テンプレートを削除できませんでした", isError: true);
            }
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
