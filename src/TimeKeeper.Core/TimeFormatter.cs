using System.Globalization;

namespace TimeKeeper.Core;

/// <summary>
/// Formats timer milliseconds matching HTML version format_time():
/// negative values round up toward zero in magnitude (e.g. -500ms -> "−00:01"),
/// 0 displays "00:00", >= 1 hour displays "H:MM:SS", minus sign is U+2212.
/// </summary>
public static class TimeFormatter
{
    public const char MinusSign = '\u2212';

    public static string FormatMilliseconds(long milliseconds)
    {
        if (milliseconds < 0)
        {
            long adjusted = checked(-milliseconds + 999L);
            return MinusSign + FormatNonNegative(adjusted);
        }

        return FormatNonNegative(milliseconds);
    }

    /// <summary>
    /// Canonical input form M:SS (minutes may exceed 59, ASCII minus),
    /// e.g. 0:00, 15:00, -5:00, 90:00.
    /// </summary>
    public static string FormatMinutesSeconds(long milliseconds)
    {
        long totalSeconds = milliseconds / 1000L;
        string sign = totalSeconds < 0 ? "-" : string.Empty;
        long abs = Math.Abs(totalSeconds);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{sign}{abs / 60L}:{abs % 60L:00}");
    }

    private static string FormatNonNegative(long t)
    {
        long h = t / 3_600_000L;
        long m = (t - h * 3_600_000L) / 60_000L;
        long s = (t - h * 3_600_000L - m * 60_000L) / 1_000L;

        return h > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{h}:{m:00}:{s:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{m:00}:{s:00}");
    }
}
