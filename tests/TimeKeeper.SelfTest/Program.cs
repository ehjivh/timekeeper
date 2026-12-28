using TimeKeeper.Core;

namespace TimeKeeper.SelfTest;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    public static int Main()
    {
        Run("TimeParser_ValidFormats", TestTimeParserValid);
        Run("TimeParser_InvalidFormats", TestTimeParserInvalid);
        Run("TimeFormatter_RulesAndMinusSign", TestTimeFormatter);
        Run("TimerEngine_StateTransitions", TestTimerEngineStates);
        Run("TimerEngine_BellCrossingAndPhase", TestTimerEngineBells);
        Run("TimerEngine_PauseResumeNoDoubleRing", TestTimerEnginePauseNoDoubleRing);
        Run("TimerEngine_ForceSetTimeSkipsBells", TestTimerEngineForceSetTime);
        Run("TimerEngine_CountdownNegativeBells", TestTimerEngineCountdown);
        Run("TimerEngine_IdenticalBellTimes", TestTimerEngineIdenticalBells);
        Run("ThemeDefinition_PalettesAndFallback", TestThemes);
        Run("SettingsStore_RoundTripAndRecovery", TestSettingsStore);
        Run("DisplayLayoutCalculator_ResponsiveScaling", TestDisplayLayout);
        Run("VersionHelper_MsixNormalization", TestVersionHelper);

        Console.WriteLine();
        Console.WriteLine($"Summary: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message}: expected <{expected}>, actual <{actual}>");
        }
    }

    private static void AssertTrue(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void AssertFalse(bool condition, string message)
    {
        if (condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void TestTimeParserValid()
    {
        AssertTrue(TimeParser.TryParseMilliseconds("0:00", out long ms), "0:00");
        AssertEqual(0L, ms, "0:00");

        AssertTrue(TimeParser.TryParseMilliseconds("90:00", out ms), "90:00");
        AssertEqual(5_400_000L, ms, "90:00");

        AssertTrue(TimeParser.TryParseMilliseconds("15:00", out ms), "15:00");
        AssertEqual(900_000L, ms, "15:00");

        AssertEqual("90:00", TimeParser.NormalizeToMinutesSeconds("1:30:00", "0:00"), "legacy H:MM:SS");
        AssertEqual("0:45", TimeParser.NormalizeToMinutesSeconds("45", "0:00"), "legacy seconds");
        AssertEqual("15:00", TimeParser.NormalizeToMinutesSeconds("15:00", "0:00"), "canonical");

        AssertTrue(TimeParser.TryParseMilliseconds("-5:00", out ms), "-5:00");
        AssertEqual(-300_000L, ms, "-5:00");

        AssertTrue(TimeParser.TryParseMilliseconds("\u221210:30", out ms), "U+2212 minus");
        AssertEqual(-630_000L, ms, "U+2212 minus");

        AssertTrue(TimeParser.TryParseMilliseconds("  65\u223610  ", out ms), "ratio colon and whitespace");
        AssertEqual(3_910_000L, ms, "ratio colon and whitespace");

        AssertTrue(TimeParser.TryParseMilliseconds("-0:00", out ms), "-0:00");
        AssertEqual(0L, ms, "-0:00");
    }

    private static void TestTimeParserInvalid()
    {
        string?[] invalidInputs =
        [
            null,
            "",
            "   ",
            "-",
            "\u2212",
            "--1:00",
            "abc",
            "1:2:3:4",
            "45",
            "1:02:03",
            "15:60",
            ":30",
            "12:",
            "1::2",
            "1:-2"
        ];

        foreach (string? input in invalidInputs)
        {
            AssertFalse(TimeParser.TryParseMilliseconds(input, out _), $"Should reject <{input}>");
        }
    }

    private static void TestTimeFormatter()
    {
        AssertEqual('\u2212', TimeFormatter.MinusSign, "MinusSign must be U+2212");
        AssertEqual("00:00", TimeFormatter.FormatMilliseconds(0), "0ms");
        AssertEqual("00:00", TimeFormatter.FormatMilliseconds(999), "999ms");
        AssertEqual("00:01", TimeFormatter.FormatMilliseconds(1_000), "1000ms");
        AssertEqual("\u221200:01", TimeFormatter.FormatMilliseconds(-1), "-1ms");
        AssertEqual("\u221200:01", TimeFormatter.FormatMilliseconds(-500), "-500ms");
        AssertEqual("\u221200:01", TimeFormatter.FormatMilliseconds(-1_000), "-1000ms");
        AssertEqual("\u221200:02", TimeFormatter.FormatMilliseconds(-1_001), "-1001ms");
        AssertEqual("59:59", TimeFormatter.FormatMilliseconds(3_599_000), "3599s");
        AssertEqual("1:00:00", TimeFormatter.FormatMilliseconds(3_600_000), "3600s");
        AssertEqual("\u22121:00:00", TimeFormatter.FormatMilliseconds(-3_600_000), "-3600s");
        AssertEqual("\u22121:00:01", TimeFormatter.FormatMilliseconds(-3_600_001), "-3600.001s");
    }

    private static void TestTimerEngineStates()
    {
        var engine = new TimerEngine();
        AssertEqual(TimerState.Standby, engine.State, "Initial state");
        AssertEqual("STANDBY", engine.StatusText, "Standby status");
        AssertEqual(0, engine.Phase, "Initial phase");

        AssertFalse(engine.Pause(1_000), "Pause ignored in Standby");
        AssertEqual(TimerState.Standby, engine.State, "State remains Standby");

        AssertTrue(engine.ToggleStartPause(1_000), "Toggle from Standby starts");
        AssertEqual(TimerState.Running, engine.State, "Running after toggle");
        AssertEqual(string.Empty, engine.StatusText, "Empty status while running");

        AssertFalse(engine.Start(1_500), "Start ignored when Running");
        AssertTrue(engine.ToggleStartPause(2_000), "Toggle from Running pauses");
        AssertEqual(TimerState.Paused, engine.State, "Paused state");
        AssertEqual("PAUSED", engine.StatusText, "Paused status");
        AssertEqual(1_000L, engine.CurrentTimeMs, "Elapsed preserved on pause");

        AssertTrue(engine.ToggleStartPause(5_000), "Toggle from Paused resumes");
        AssertEqual(TimerState.Running, engine.State, "Resumed running");
        TickResult r = engine.Tick(6_000);
        AssertEqual(2_000L, r.ElapsedMilliseconds, "Time advances after resume");

        engine.Standby();
        AssertEqual(TimerState.Standby, engine.State, "Returned to Standby");
        AssertEqual(0, engine.Phase, "Phase reset to 0");
        AssertEqual(0L, engine.CurrentTimeMs, "Time reset to initial");
    }

    private static void TestTimerEngineBells()
    {
        var engine = new TimerEngine();
        engine.SetBellTimes(10_000, 20_000, 30_000);
        engine.Start(1_000);

        TickResult r = engine.Tick(10_999);
        AssertEqual(0, r.TriggeredBells.Count, "Before bell 1");
        AssertEqual(0, engine.Phase, "Phase 0");

        r = engine.Tick(11_000);
        AssertEqual(1, r.TriggeredBells.Count, "Bell 1 triggered");
        AssertEqual(1, r.TriggeredBells[0].BellNumber, "Bell number 1");
        AssertEqual(1, engine.Phase, "Phase 1");

        r = engine.Tick(21_050);
        AssertEqual(1, r.TriggeredBells.Count, "Bell 2 triggered");
        AssertEqual(2, r.TriggeredBells[0].BellNumber, "Bell number 2");
        AssertEqual(2, engine.Phase, "Phase 2");

        r = engine.Tick(31_000);
        AssertEqual(1, r.TriggeredBells.Count, "Bell 3 triggered");
        AssertEqual(3, r.TriggeredBells[0].BellNumber, "Bell number 3");
        AssertEqual(3, engine.Phase, "Phase 3");

        r = engine.Tick(32_000);
        AssertEqual(0, r.TriggeredBells.Count, "No duplicate after bell 3");
    }

    private static void TestTimerEnginePauseNoDoubleRing()
    {
        var engine = new TimerEngine();
        engine.SetBellTimes(10_000, 20_000, 30_000);
        engine.Start(0);

        TickResult r = engine.Tick(10_000);
        AssertEqual(1, r.TriggeredBells.Count, "Bell 1 rings at exact timestamp");

        AssertTrue(engine.Pause(10_000), "Pause at exact bell timestamp");
        AssertTrue(engine.Start(50_000), "Resume later");

        r = engine.Tick(50_000);
        AssertEqual(0, r.TriggeredBells.Count, "No double ring on exact resume");

        r = engine.Tick(50_100);
        AssertEqual(0, r.TriggeredBells.Count, "No double ring after resume");
    }

    private static void TestTimerEngineForceSetTime()
    {
        var engine = new TimerEngine();
        engine.SetBellTimes(10_000, 20_000, 30_000);
        engine.Start(0);

        engine.ForceSetTime(25_000, 1_000);
        TickResult r = engine.Tick(1_100);
        AssertEqual(0, r.TriggeredBells.Count, "Skipped bells 1 and 2 must not ring");
        AssertEqual(0, engine.Phase, "Phase unchanged when skipping bells");
        AssertEqual(25_100L, r.ElapsedMilliseconds, "Elapsed matches forced time");

        r = engine.Tick(6_000);
        AssertEqual(1, r.TriggeredBells.Count, "Bell 3 still rings when crossed");
        AssertEqual(3, r.TriggeredBells[0].BellNumber, "Bell number 3");
    }

    private static void TestTimerEngineCountdown()
    {
        var engine = new TimerEngine();
        engine.SetInitialTime(-15_000);
        engine.SetBellTimes(-10_000, -5_000, 0);
        engine.Standby();

        AssertEqual(-15_000L, engine.CurrentTimeMs, "Countdown initial time");
        AssertEqual("\u221200:15", engine.FormattedTime, "Countdown initial display");

        engine.Start(0);
        TickResult r = engine.Tick(5_000);
        AssertEqual(1, r.TriggeredBells.Count, "Countdown bell 1");
        AssertEqual(1, engine.Phase, "Countdown phase 1");
        AssertEqual("\u221200:10", r.FormattedTime, "Countdown bell 1 display");

        r = engine.Tick(14_500);
        AssertEqual(1, r.TriggeredBells.Count, "Countdown bell 2");
        AssertEqual("\u221200:01", r.FormattedTime, "Rounding up at -0.5s");

        r = engine.Tick(15_000);
        AssertEqual(1, r.TriggeredBells.Count, "Countdown bell 3 at 0:00");
        AssertEqual("00:00", r.FormattedTime, "Display 00:00 at zero");
    }

    private static void TestTimerEngineIdenticalBells()
    {
        var engine = new TimerEngine();
        engine.SetBellTimes(5_000, 5_000, 10_000);
        engine.Start(0);

        TickResult r = engine.Tick(5_000);
        AssertEqual(2, r.TriggeredBells.Count, "Both bells at 5s trigger");
        AssertEqual(2, engine.Phase, "Phase advances to 2");
    }

    private static void TestThemes()
    {
        AssertEqual(ThemeId.Default, ThemeDefinition.ParseThemeId("unknown"), "Unknown fallback");
        AssertEqual("#000000", ThemeDefinition.GetPalette(ThemeId.Default, 0).BackgroundHex, "Default bg");
        AssertEqual("#FFFFFF", ThemeDefinition.GetPalette(ThemeId.Default, 3).TimeTextHex, "Default fg");

        AssertEqual("#FFFFFF", ThemeDefinition.GetPalette(ThemeId.Example, 1).TimeTextHex, "Example p1");
        AssertEqual("#FFFF00", ThemeDefinition.GetPalette(ThemeId.Example, 2).TimeTextHex, "Example p2 yellow");
        AssertEqual("#FF0000", ThemeDefinition.GetPalette(ThemeId.Example, 3).BackgroundHex, "Example p3 red bg");

        AssertEqual("#228B22", ThemeDefinition.GetPalette(ThemeId.Traffic, 0).BackgroundHex, "Traffic p0 ForestGreen");
        AssertEqual("#FF8C00", ThemeDefinition.GetPalette(ThemeId.Traffic, 1).BackgroundHex, "Traffic p1 DarkOrange");
        AssertEqual("#B22222", ThemeDefinition.GetPalette(ThemeId.Traffic, 2).BackgroundHex, "Traffic p2 FireBrick");
        AssertEqual("#FF0000", ThemeDefinition.GetPalette(ThemeId.Traffic, 3).BackgroundHex, "Traffic p3 Red");
    }

    private static void TestSettingsStore()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tk-selftest-{Guid.NewGuid():N}");
        try
        {
            string settingsPath = Path.Combine(tempDir, "settings.json");
            var store = new SettingsStore(settingsPath);

            AppSettings missing = store.Load();
            AssertEqual("0:00", missing.InitialTime, "Default initial time");
            AssertEqual("15:00", missing.Bell1, "Default bell 1");
            AssertEqual("20:00", missing.Bell2, "Default bell 2");
            AssertEqual("25:00", missing.Bell3, "Default bell 3");
            AssertEqual("クリックしてメッセージを編集", missing.Message, "Default message");
            AssertEqual("default", missing.Theme, "Default theme");

            store.Save(new AppSettings
            {
                InitialTime = "-15:00",
                Bell1 = "-10:00",
                Bell2 = "-5:00",
                Bell3 = "0:00",
                Message = "",
                Theme = "traffic"
            });

            AppSettings loaded = store.Load();
            AssertEqual("-15:00", loaded.InitialTime, "Round-trip initial time");
            AssertEqual("", loaded.Message, "Empty message preserved");
            AssertEqual("traffic", loaded.Theme, "Round-trip theme");

            File.WriteAllText(settingsPath, "{not valid json!!!");
            AppSettings corrupt = store.Load();
            AssertEqual("0:00", corrupt.InitialTime, "Corrupt fallback initial time");
            AssertEqual("default", corrupt.Theme, "Corrupt fallback theme");

            File.WriteAllText(settingsPath, "{\"InitialTime\":\"bad\",\"Bell1\":\"1:00\",\"Theme\":\"nope\"}");
            AppSettings sanitized = store.Load();
            AssertEqual("0:00", sanitized.InitialTime, "Invalid time sanitized");
            AssertEqual("1:00", sanitized.Bell1, "Valid bell preserved");
            AssertEqual("default", sanitized.Theme, "Invalid theme sanitized");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static void TestDisplayLayout()
    {
        DisplayMetrics small = DisplayLayoutCalculator.Calculate(640, 400, 5);
        DisplayMetrics large = DisplayLayoutCalculator.Calculate(1920, 1080, 5);
        AssertTrue(large.TimeFontSize > small.TimeFontSize, "Larger window yields larger font");

        DisplayMetrics shortText = DisplayLayoutCalculator.Calculate(1000, 800, 5);
        DisplayMetrics longText = DisplayLayoutCalculator.Calculate(1000, 800, 8);
        AssertTrue(longText.TimeFontSize < shortText.TimeFontSize, "Longer string shrinks font");
    }

    private static void TestVersionHelper()
    {
        AssertTrue(VersionHelper.TryNormalizeForMsix("1.0.0", out string msix, out string display), "1.0.0");
        AssertEqual("1.0.0.0", msix, "1.0.0 -> 1.0.0.0");
        AssertEqual("1.0.0", display, "display 1.0.0");

        AssertTrue(VersionHelper.TryNormalizeForMsix("1.2.3.4", out msix, out display), "1.2.3.4");
        AssertEqual("1.2.3.4", msix, "1.2.3.4 -> 1.2.3.4");
        AssertEqual("1.2.3.4", display, "display 1.2.3.4");

        AssertFalse(VersionHelper.TryNormalizeForMsix("v1.0.0", out _, out _), "Reject leading v");
        AssertFalse(VersionHelper.TryNormalizeForMsix("1.2", out _, out _), "Reject 2-part");
        AssertFalse(VersionHelper.TryNormalizeForMsix("1.2.3.4.5", out _, out _), "Reject 5-part");
        AssertFalse(VersionHelper.TryNormalizeForMsix("1.0.70000", out _, out _), "Reject > UInt16");
        AssertFalse(VersionHelper.TryNormalizeForMsix("1.0.0-beta", out _, out _), "Reject prerelease");
    }
}
