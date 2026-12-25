using System.Globalization;

namespace TimeKeeper.Core;

/// <summary>
/// Validates and normalizes 3-part (X.Y.Z) or 4-part (X.Y.Z.W) versions for MSIX (4-part UInt16).
/// </summary>
public static class VersionHelper
{
    public static bool TryNormalizeForMsix(
        string? version,
        out string msixVersion,
        out string displayVersion)
    {
        msixVersion = string.Empty;
        displayVersion = string.Empty;

        if (string.IsNullOrWhiteSpace(version))
        {
            return false;
        }

        string trimmed = version.Trim();
        string[] parts = trimmed.Split('.');
        if (parts.Length is not (3 or 4))
        {
            return false;
        }

        ushort[] values = new ushort[4];
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            if (part.Length == 0)
            {
                return false;
            }

            if (!ushort.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out values[i]))
            {
                return false;
            }

            foreach (char c in part)
            {
                if (!char.IsAsciiDigit(c))
                {
                    return false;
                }
            }
        }

        displayVersion = parts.Length == 3
            ? string.Create(CultureInfo.InvariantCulture, $"{values[0]}.{values[1]}.{values[2]}")
            : string.Create(CultureInfo.InvariantCulture, $"{values[0]}.{values[1]}.{values[2]}.{values[3]}");

        msixVersion = string.Create(
            CultureInfo.InvariantCulture,
            $"{values[0]}.{values[1]}.{values[2]}.{values[3]}");
        return true;
    }
}
