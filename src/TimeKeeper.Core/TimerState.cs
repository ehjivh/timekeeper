namespace TimeKeeper.Core;

public enum TimerState
{
    Standby,
    Running,
    Paused
}

public readonly record struct BellEvent(int BellNumber, int NewPhase);

public readonly record struct TickResult(
    long ElapsedMilliseconds,
    string FormattedTime,
    IReadOnlyList<BellEvent> TriggeredBells);
