namespace TimeKeeper.Core;

public sealed class AppSettings
{
    public const string DefaultInitialTime = "0:00";
    public const string DefaultBell1 = "15:00";
    public const string DefaultBell2 = "20:00";
    public const string DefaultBell3 = "25:00";
    public const string DefaultMessage = "クリックしてメッセージを編集";
    public const string DefaultTheme = "default";

    public string InitialTime { get; set; } = DefaultInitialTime;
    public string Bell1 { get; set; } = DefaultBell1;
    public string Bell2 { get; set; } = DefaultBell2;
    public string Bell3 { get; set; } = DefaultBell3;
    public string Message { get; set; } = DefaultMessage;
    public string Theme { get; set; } = DefaultTheme;

    public static AppSettings CreateDefault() => new();
}
