using System.Globalization;

namespace TimeKeeper.Core;

/// <summary>
/// Parses time strings matching the HTML version rules:
/// optional leading '-' (U+002D) or '−' (U+2212), followed by SS, MM:SS, or H:MM:SS.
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
        if (parts.Length is < 1 or > 3)
        {
            return false;
        }

        try
        {
            long seconds = 0;
            long minutes = 0;
            long hours = 0;

            int reverseIndex = 0;
            for (int i = parts.Length - 1; i >= 0; i--, reverseIndex++)
            {
                string part = parts[i];
                if (part.Length == 0)
                {
                    return false;
                }

                if (!long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out long value))
                {
                    return false;
                }

                switch (reverseIndex)
                {
                    case 0:
                        seconds = value;
                        break;
                    case 1:
                        minutes = value;
                        break;
                    case 2:
                        hours = value;
                        break;
                }
            }

            long totalSeconds = checked(hours * 3600L + minutes * 60L + seconds);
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

    public static long ParseMilliseconds(string? input)
    {
        return TryParseMilliseconds(input, out long ms) ? ms : 0;
    }
}
