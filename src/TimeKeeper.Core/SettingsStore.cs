using System.Text;
using System.Text.Json;

namespace TimeKeeper.Core;

/// <summary>
/// Persists AppSettings as JSON under ApplicationData/TimeKeeper/settings.json.
/// Falls back to defaults on missing, corrupt, or unreadable files without throwing.
/// </summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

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
            AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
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

            string json = JsonSerializer.Serialize(sanitized, JsonOptions);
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
        return new AppSettings
        {
            InitialTime = TimeParser.TryParseMilliseconds(settings.InitialTime, out _)
                ? settings.InitialTime.Trim()
                : AppSettings.DefaultInitialTime,
            Bell1 = TimeParser.TryParseMilliseconds(settings.Bell1, out _)
                ? settings.Bell1.Trim()
                : AppSettings.DefaultBell1,
            Bell2 = TimeParser.TryParseMilliseconds(settings.Bell2, out _)
                ? settings.Bell2.Trim()
                : AppSettings.DefaultBell2,
            Bell3 = TimeParser.TryParseMilliseconds(settings.Bell3, out _)
                ? settings.Bell3.Trim()
                : AppSettings.DefaultBell3,
            Message = settings.Message ?? AppSettings.DefaultMessage,
            Theme = ThemeDefinition.TryParseThemeId(settings.Theme, out ThemeId themeId)
                ? ThemeDefinition.ToKey(themeId)
                : AppSettings.DefaultTheme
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
