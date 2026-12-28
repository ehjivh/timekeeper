namespace TimeKeeper.Core;

public enum ThemeId
{
    Default,
    Example,
    Traffic
}

public enum AppearanceMode
{
    Dark,
    Light,
    System
}

public readonly record struct ThemePalette(
    string BackgroundHex,
    string TimeTextHex,
    string StateTextHex,
    string MessageTextHex);

/// <summary>
/// Theme definitions matching web/css/timekeeper.css and web/theme/*.css,
/// plus independent dark/light appearance mode for the default theme.
/// </summary>
public static class ThemeDefinition
{
    private const string Black = "#000000";
    private const string White = "#FFFFFF";
    private const string DarkText = "#111111";
    private const string Orange = "#FFA500";
    private const string LightModeOrange = "#D96B00";
    private const string Yellow = "#FFFF00";
    private const string Red = "#FF0000";
    private const string ForestGreen = "#228B22";
    private const string DarkOrange = "#FF8C00";
    private const string FireBrick = "#B22222";

    public static AppearanceMode ParseAppearanceMode(string? key)
    {
        return TryParseAppearanceMode(key, out AppearanceMode mode) ? mode : AppearanceMode.Dark;
    }

    public static bool TryParseAppearanceMode(string? key, out AppearanceMode mode)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            mode = AppearanceMode.Dark;
            return false;
        }

        switch (key.Trim().ToLowerInvariant())
        {
            case "dark":
                mode = AppearanceMode.Dark;
                return true;
            case "light":
                mode = AppearanceMode.Light;
                return true;
            case "system":
                mode = AppearanceMode.System;
                return true;
            default:
                mode = AppearanceMode.Dark;
                return false;
        }
    }

    public static string ToKey(AppearanceMode appearance) => appearance switch
    {
        AppearanceMode.Light => "light",
        AppearanceMode.System => "system",
        _ => "dark"
    };

    public static string GetDisplayName(AppearanceMode appearance) => appearance switch
    {
        AppearanceMode.Light => "ライト",
        AppearanceMode.System => "システムに合わせる",
        _ => "ダーク"
    };

    public static bool IsLightDisplayBackground(ThemeId theme, AppearanceMode appearance)
    {
        return theme == ThemeId.Default && appearance == AppearanceMode.Light;
    }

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
        return GetPalette(theme, phase, AppearanceMode.Dark);
    }

    public static ThemePalette GetPalette(ThemeId theme, int phase, AppearanceMode appearance)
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
            _ => appearance == AppearanceMode.Light
                ? new ThemePalette(White, DarkText, LightModeOrange, DarkText)
                : new ThemePalette(Black, White, Orange, White)
        };
    }
}
