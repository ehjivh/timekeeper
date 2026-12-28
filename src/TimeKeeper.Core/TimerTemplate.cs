namespace TimeKeeper.Core;

public sealed class TimerTemplate
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string InitialTime { get; set; } = AppSettings.DefaultInitialTime;
    public string Bell1 { get; set; } = AppSettings.DefaultBell1;
    public string Bell2 { get; set; } = AppSettings.DefaultBell2;
    public string Bell3 { get; set; } = AppSettings.DefaultBell3;
    public string Mode { get; set; } = AppSettings.DefaultTimerMode;
    public string Message { get; set; } = AppSettings.DefaultMessage;

    public TimerTemplate Clone() => new()
    {
        Id = Id,
        Name = Name,
        InitialTime = InitialTime,
        Bell1 = Bell1,
        Bell2 = Bell2,
        Bell3 = Bell3,
        Mode = Mode,
        Message = Message
    };
}

/// <summary>
/// Built-in and user-defined timer templates.
/// </summary>
public static class TemplateCatalog
{
    public const string BuiltInDefaultId = "builtin:default";
    public const string BuiltInStandard15Id = "builtin:standard-15m";
    public const string BuiltInPoster3Id = "builtin:poster-3m";

    private static readonly TimerTemplate[] BuiltInTemplates =
    [
        new TimerTemplate
        {
            Id = BuiltInDefaultId,
            Name = "既定",
            InitialTime = AppSettings.DefaultInitialTime,
            Bell1 = AppSettings.DefaultBell1,
            Bell2 = AppSettings.DefaultBell2,
            Bell3 = AppSettings.DefaultBell3,
            Mode = AppSettings.DefaultTimerMode,
            Message = AppSettings.DefaultMessage
        },
        new TimerTemplate
        {
            Id = BuiltInStandard15Id,
            Name = "通常発表15分",
            InitialTime = "0:00",
            Bell1 = "12:00",
            Bell2 = "14:00",
            Bell3 = "15:00",
            Mode = "countup",
            Message = "通常発表（15分）"
        },
        new TimerTemplate
        {
            Id = BuiltInPoster3Id,
            Name = "ポスター発表3分",
            InitialTime = "3:00",
            Bell1 = "1:00",
            Bell2 = "0:30",
            Bell3 = "0:00",
            Mode = "countdown",
            Message = "ポスター発表（3分）"
        }
    ];

    public static IReadOnlyList<TimerTemplate> GetBuiltInTemplates()
    {
        var result = new List<TimerTemplate>(BuiltInTemplates.Length);
        foreach (TimerTemplate template in BuiltInTemplates)
        {
            result.Add(template.Clone());
        }

        return result;
    }

    public static bool IsBuiltInId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        string trimmed = id.Trim();
        foreach (TimerTemplate template in BuiltInTemplates)
        {
            if (string.Equals(template.Id, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsBuiltInName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string trimmed = name.Trim();
        foreach (TimerTemplate template in BuiltInTemplates)
        {
            if (string.Equals(template.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static IReadOnlyList<TimerTemplate> GetAllTemplates(IEnumerable<TimerTemplate>? userTemplates)
    {
        var result = new List<TimerTemplate>(BuiltInTemplates.Length);
        foreach (TimerTemplate template in BuiltInTemplates)
        {
            result.Add(template.Clone());
        }

        result.AddRange(SanitizeUserTemplates(userTemplates));
        return result;
    }

    public static TimerTemplate? FindById(string? id, IEnumerable<TimerTemplate>? userTemplates)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        foreach (TimerTemplate template in BuiltInTemplates)
        {
            if (string.Equals(template.Id, id, StringComparison.Ordinal))
            {
                return template.Clone();
            }
        }

        if (userTemplates is not null)
        {
            foreach (TimerTemplate? template in userTemplates)
            {
                if (template is not null && string.Equals(template.Id, id, StringComparison.Ordinal))
                {
                    return template.Clone();
                }
            }
        }

        return null;
    }

    public static TimerTemplate SanitizeUserTemplate(TimerTemplate template)
    {
        string rawId = (template.Id ?? string.Empty).Trim();
        string id = string.IsNullOrEmpty(rawId) || IsBuiltInId(rawId)
            ? CreateUserTemplateId()
            : rawId;

        return new TimerTemplate
        {
            Id = id,
            Name = (template.Name ?? string.Empty).Trim(),
            InitialTime = TimeParser.NormalizeToMinutesSeconds(template.InitialTime, AppSettings.DefaultInitialTime),
            Bell1 = TimeParser.NormalizeToMinutesSeconds(template.Bell1, AppSettings.DefaultBell1),
            Bell2 = TimeParser.NormalizeToMinutesSeconds(template.Bell2, AppSettings.DefaultBell2),
            Bell3 = TimeParser.NormalizeToMinutesSeconds(template.Bell3, AppSettings.DefaultBell3),
            Mode = TimerModeHelper.TryParse(template.Mode, out TimerMode parsedMode)
                ? TimerModeHelper.ToKey(parsedMode)
                : AppSettings.DefaultTimerMode,
            Message = template.Message ?? string.Empty
        };
    }

    public static List<TimerTemplate> SanitizeUserTemplates(IEnumerable<TimerTemplate>? templates)
    {
        var result = new List<TimerTemplate>();
        if (templates is null)
        {
            return result;
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (TimerTemplate? template in templates)
        {
            if (template is null)
            {
                continue;
            }

            TimerTemplate sanitized = SanitizeUserTemplate(template);
            if (string.IsNullOrWhiteSpace(sanitized.Name) || IsBuiltInName(sanitized.Name))
            {
                continue;
            }

            while (!seenIds.Add(sanitized.Id))
            {
                sanitized.Id = CreateUserTemplateId();
            }

            result.Add(sanitized);
        }

        return result;
    }

    public static bool TrySaveUserTemplate(
        List<TimerTemplate> userTemplates,
        string? name,
        string initialTime,
        string bell1,
        string bell2,
        string bell3,
        TimerMode mode,
        string message,
        out TimerTemplate? saved,
        out string errorMessage)
    {
        saved = null;
        string trimmedName = (name ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmedName))
        {
            errorMessage = "テンプレート名を入力してください";
            return false;
        }

        if (IsBuiltInName(trimmedName))
        {
            errorMessage = "組み込みテンプレートと同名は使用できません";
            return false;
        }

        string normalizedInitial = TimeParser.NormalizeToMinutesSeconds(initialTime, AppSettings.DefaultInitialTime);
        string normalizedBell1 = TimeParser.NormalizeToMinutesSeconds(bell1, AppSettings.DefaultBell1);
        string normalizedBell2 = TimeParser.NormalizeToMinutesSeconds(bell2, AppSettings.DefaultBell2);
        string normalizedBell3 = TimeParser.NormalizeToMinutesSeconds(bell3, AppSettings.DefaultBell3);
        string modeKey = TimerModeHelper.ToKey(mode);
        string normalizedMessage = message ?? string.Empty;

        TimerTemplate? existing = null;
        foreach (TimerTemplate item in userTemplates)
        {
            if (string.Equals((item.Name ?? string.Empty).Trim(), trimmedName, StringComparison.OrdinalIgnoreCase))
            {
                existing = item;
                break;
            }
        }

        if (existing is not null)
        {
            if (string.IsNullOrWhiteSpace(existing.Id) || IsBuiltInId(existing.Id))
            {
                existing.Id = CreateUserTemplateId();
            }

            existing.Name = trimmedName;
            existing.InitialTime = normalizedInitial;
            existing.Bell1 = normalizedBell1;
            existing.Bell2 = normalizedBell2;
            existing.Bell3 = normalizedBell3;
            existing.Mode = modeKey;
            existing.Message = normalizedMessage;
            saved = existing.Clone();
        }
        else
        {
            var created = new TimerTemplate
            {
                Id = CreateUserTemplateId(),
                Name = trimmedName,
                InitialTime = normalizedInitial,
                Bell1 = normalizedBell1,
                Bell2 = normalizedBell2,
                Bell3 = normalizedBell3,
                Mode = modeKey,
                Message = normalizedMessage
            };
            userTemplates.Add(created);
            saved = created.Clone();
        }

        errorMessage = string.Empty;
        return true;
    }

    public static bool DeleteUserTemplate(List<TimerTemplate> userTemplates, string? templateId)
    {
        if (string.IsNullOrWhiteSpace(templateId) || IsBuiltInId(templateId))
        {
            return false;
        }

        int removed = userTemplates.RemoveAll(
            t => string.Equals(t.Id, templateId, StringComparison.Ordinal));
        return removed > 0;
    }

    private static string CreateUserTemplateId() => $"user:{Guid.NewGuid():N}";
}
