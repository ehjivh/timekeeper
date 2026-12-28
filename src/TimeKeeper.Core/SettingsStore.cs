using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TimeKeeper.Core;

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(AppSettings))]
internal partial class AppSettingsJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Persists AppSettings as JSON under ApplicationData/TimeKeeper/settings.json.
/// Falls back to defaults on missing, corrupt, or unreadable files without throwing.
/// </summary>
public sealed class SettingsStore
{
    public string FilePath { get; }

    public SettingsStore()
        : this(GetDefaultFilePath())
    {
    }

    public SettingsStore(string filePath)
    {
        FilePath = filePath;
    }

    public static string GetDefaultFilePath()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "TimeKeeper", "settings.json");
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return AppSettings.CreateDefault();
            }

            string json = File.ReadAllText(FilePath, Encoding.UTF8);
            AppSettings? loaded = JsonSerializer.Deserialize(json, AppSettingsJsonContext.Default.AppSettings);
            if (loaded is null)
            {
                return AppSettings.CreateDefault();
            }

            return Sanitize(loaded);
        }
        catch
        {
            return AppSettings.CreateDefault();
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            AppSettings sanitized = Sanitize(settings);
            string? directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonSerializer.Serialize(sanitized, AppSettingsJsonContext.Default.AppSettings);
            string tempPath = FilePath + ".tmp";
            File.WriteAllText(tempPath, json, Encoding.UTF8);

            try
            {
                File.Move(tempPath, FilePath, overwrite: true);
            }
            catch
            {
                File.WriteAllText(FilePath, json, Encoding.UTF8);
                TryDelete(tempPath);
            }
        }
        catch
        {
            // Ignore persistence failures so the timer remains usable.
        }
    }

    private static AppSettings Sanitize(AppSettings settings)
    {
        List<TimerTemplate> sanitizedUserTemplates = TemplateCatalog.SanitizeUserTemplates(settings.UserTemplates);
        string? selectedTemplateId = TemplateCatalog.FindById(settings.SelectedTemplateId, sanitizedUserTemplates)?.Id;

        return new AppSettings
        {
            InitialTime = TimeParser.NormalizeToMinutesSeconds(settings.InitialTime, AppSettings.DefaultInitialTime),
            Bell1 = TimeParser.NormalizeToMinutesSeconds(settings.Bell1, AppSettings.DefaultBell1),
            Bell2 = TimeParser.NormalizeToMinutesSeconds(settings.Bell2, AppSettings.DefaultBell2),
            Bell3 = TimeParser.NormalizeToMinutesSeconds(settings.Bell3, AppSettings.DefaultBell3),
            Message = settings.Message ?? AppSettings.DefaultMessage,
            Theme = ThemeDefinition.TryParseThemeId(settings.Theme, out ThemeId themeId)
                ? ThemeDefinition.ToKey(themeId)
                : AppSettings.DefaultTheme,
            Appearance = ThemeDefinition.TryParseAppearanceMode(settings.Appearance, out AppearanceMode appearanceMode)
                ? ThemeDefinition.ToKey(appearanceMode)
                : AppSettings.DefaultAppearance,
            TimerMode = TimerModeHelper.TryParse(settings.TimerMode, out TimerMode timerMode)
                ? TimerModeHelper.ToKey(timerMode)
                : AppSettings.DefaultTimerMode,
            DualScreenEnabled = settings.DualScreenEnabled,
            SelectedTemplateId = selectedTemplateId,
            UserTemplates = sanitizedUserTemplates
        };
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup.
        }
    }
}
