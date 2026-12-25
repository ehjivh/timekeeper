namespace TimeKeeper.Core;

public readonly record struct DisplayMetrics(
    double TimeFontSize,
    double StateFontSize,
    double MessageFontSize);

/// <summary>
/// Computes responsive font sizes matching the HTML resize_display() concept.
/// </summary>
public static class DisplayLayoutCalculator
{
    public static DisplayMetrics Calculate(double width, double height, int timeCharCount)
    {
        double safeWidth = double.IsFinite(width) ? Math.Max(100.0, width) : 100.0;
        double safeHeight = double.IsFinite(height) ? Math.Max(100.0, height) : 100.0;
        int chars = Math.Max(5, timeCharCount);

        double rawTime = Math.Min(safeHeight * 0.55, safeWidth * 1.65 / chars);
        double timeSize = Math.Clamp(rawTime, 24.0, 600.0);
        double subSize = Math.Clamp(timeSize / 6.0, 14.0, 72.0);

        return new DisplayMetrics(timeSize, subSize, subSize);
    }
}
