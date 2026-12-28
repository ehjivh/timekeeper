namespace TimeKeeper.Core;

public enum TimerMode
{
    CountUp,
    CountDown
}

public static class TimerModeHelper
{
    public static TimerMode Parse(string? key)
    {
        return TryParse(key, out TimerMode mode) ? mode : TimerMode.CountUp;
    }

    public static bool TryParse(string? key, out TimerMode mode)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            mode = TimerMode.CountUp;
            return false;
        }

        switch (key.Trim().ToLowerInvariant())
        {
            case "countup":
                mode = TimerMode.CountUp;
                return true;
            case "countdown":
                mode = TimerMode.CountDown;
                return true;
            default:
                mode = TimerMode.CountUp;
                return false;
        }
    }

    public static string ToKey(TimerMode mode) => mode switch
    {
        TimerMode.CountDown => "countdown",
        _ => "countup"
    };

    public static string GetDisplayName(TimerMode mode) => mode switch
    {
        TimerMode.CountDown => "カウントダウン",
        _ => "カウントアップ"
    };

    public static string GetShortLabel(TimerMode mode) => mode switch
    {
        TimerMode.CountDown => "DOWN",
        _ => "UP"
    };
}
