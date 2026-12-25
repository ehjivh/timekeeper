namespace TimeKeeper.Core;

public enum ThemeId
{
    Default,
    Example,
    Traffic
}

public readonly record struct ThemePalette(
    string BackgroundHex,
    string TimeTextHex,
    string StateTextHex,
    string MessageTextHex);

/// <summary>
/// Theme definitions matching web/css/timekeeper.css and web/theme/*.css.
/// </summary>
public static class ThemeDefinition
{
    private const string Black = "#000000";
    private const string White = "#FFFFFF";
    private const string Orange = "#FFA500";
    private const string Yellow = "#FFFF00";
    private const string Red = "#FF0000";
    private const string ForestGreen = "#228B22";
    private const string DarkOrange = "#FF8C00";
    private const string FireBrick = "#B22222";

    public static ThemeId ParseThemeId(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return ThemeId.Default;
        }

        return key.Trim().ToLowerInvariant() switch
        {
            "example" => ThemeId.Example,
            "traffic" => ThemeId.Traffic,
            "default" => ThemeId.Default,
            _ => ThemeId.Default
        };
    }

    public static bool TryParseThemeId(string? key, out ThemeId themeId)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            themeId = ThemeId.Default;
            return false;
        }

        switch (key.Trim().ToLowerInvariant())
        {
            case "default":
                themeId = ThemeId.Default;
                return true;
            case "example":
                themeId = ThemeId.Example;
                return true;
            case "traffic":
                themeId = ThemeId.Traffic;
                return true;
            default:
                themeId = ThemeId.Default;
                return false;
        }
    }

    public static string ToKey(ThemeId theme) => theme switch
    {
        ThemeId.Example => "example",
        ThemeId.Traffic => "traffic",
        _ => "default"
    };

    public static string GetDisplayName(ThemeId theme) => theme switch
    {
        ThemeId.Example => "例",
        ThemeId.Traffic => "信号機",
        _ => "標準"
    };

    public static ThemePalette GetPalette(ThemeId theme, int phase)
    {
        int clampedPhase = Math.Clamp(phase, 0, 3);

        return theme switch
        {
            ThemeId.Example => clampedPhase switch
            {
                2 => new ThemePalette(Black, Yellow, Orange, White),
                3 => new ThemePalette(Red, White, Orange, White),
                _ => new ThemePalette(Black, White, Orange, White)
            },
            ThemeId.Traffic => clampedPhase switch
            {
                0 => new ThemePalette(ForestGreen, White, Orange, White),
                1 => new ThemePalette(DarkOrange, White, Orange, White),
                2 => new ThemePalette(FireBrick, White, Orange, White),
                _ => new ThemePalette(Red, White, Orange, White)
            },
            _ => new ThemePalette(Black, White, Orange, White)
        };
    }
}
