namespace TimeKeeper.Core;

public sealed class AppSettings
{
    public const string DefaultInitialTime = "0:00";
    public const string DefaultBell1 = "15:00";
    public const string DefaultBell2 = "20:00";
    public const string DefaultBell3 = "25:00";
    public const string DefaultMessage = "クリックしてメッセージを編集";
    public const string DefaultTheme = "default";
    public const string DefaultAppearance = "dark";
    public const string DefaultTimerMode = "countup";

    public string InitialTime { get; set; } = DefaultInitialTime;
    public string Bell1 { get; set; } = DefaultBell1;
    public string Bell2 { get; set; } = DefaultBell2;
    public string Bell3 { get; set; } = DefaultBell3;
    public string Message { get; set; } = DefaultMessage;
    public string Theme { get; set; } = DefaultTheme;
    public string Appearance { get; set; } = DefaultAppearance;
    public string TimerMode { get; set; } = DefaultTimerMode;
    public bool DualScreenEnabled { get; set; }
    public string? SelectedTemplateId { get; set; }
    public List<TimerTemplate> UserTemplates { get; set; } = new();

    public static AppSettings CreateDefault() => new();
}
