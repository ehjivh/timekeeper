using System.Globalization;

namespace TimeKeeper.Core;

/// <summary>
/// Parses time input in minutes:seconds form only:
/// optional leading '-' (U+002D) or '−' (U+2212), then M:SS.
/// Minutes may exceed 59 (e.g. 90:00); seconds must be 0-59.
/// Both ':' (U+003A) and '∶' (U+2236) are accepted as separators.
/// </summary>
public static class TimeParser
{
    public static bool TryParseMilliseconds(string? input, out long milliseconds)
    {
        milliseconds = 0;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        string trimmed = input.Trim();
        bool isNegative = false;
        char first = trimmed[0];
        if (first is '-' or TimeFormatter.MinusSign)
        {
            isNegative = true;
            trimmed = trimmed[1..];
            if (trimmed.Length == 0)
            {
                return false;
            }
            if (trimmed[0] is '-' or TimeFormatter.MinusSign)
            {
                return false;
            }
        }

        string[] parts = trimmed.Split([':', '\u2236']);
        if (parts.Length != 2)
        {
            return false;
        }

        try
        {
            if (!long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out long minutes) ||
                !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long seconds) ||
                seconds > 59)
            {
                return false;
            }

            long totalSeconds = checked(minutes * 60L + seconds);
            long totalMs = checked(totalSeconds * 1000L);
            milliseconds = isNegative ? -totalMs : totalMs;
            return true;
        }
        catch (OverflowException)
        {
            milliseconds = 0;
            return false;
        }
    }

    /// <summary>
    /// Normalizes input to canonical M:SS text. Legacy saved values in
    /// seconds-only or H:MM:SS form are converted; anything unparseable
    /// returns <paramref name="fallback"/>.
    /// </summary>
    public static string NormalizeToMinutesSeconds(string? input, string fallback)
    {
        if (TryParseMilliseconds(input, out long ms))
        {
            return TimeFormatter.FormatMinutesSeconds(ms);
        }

        // Legacy forms from earlier versions: SS or H:MM:SS.
        if (!string.IsNullOrWhiteSpace(input))
        {
            string trimmed = input.Trim();
            bool negative = trimmed[0] is '-' or TimeFormatter.MinusSign;
            string body = negative ? trimmed[1..] : trimmed;
            string[] parts = body.Split([':', '\u2236']);
            if (parts.Length is 1 or 3 &&
                parts.All(part => long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
            {
                long[] values = parts.Select(part => long.Parse(part, CultureInfo.InvariantCulture)).ToArray();
                try
                {
                    long totalSeconds = parts.Length == 1
                        ? values[0]
                        : checked(values[0] * 3600L + values[1] * 60L + values[2]);
                    long totalMs = checked(totalSeconds * 1000L);
                    return TimeFormatter.FormatMinutesSeconds(negative ? -totalMs : totalMs);
                }
                catch (OverflowException)
                {
                    return fallback;
                }
            }
        }

        return fallback;
    }

    public static long ParseMilliseconds(string? input)
    {
        return TryParseMilliseconds(input, out long ms) ? ms : 0;
    }
}
