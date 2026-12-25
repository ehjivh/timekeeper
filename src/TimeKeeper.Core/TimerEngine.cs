namespace TimeKeeper.Core;

/// <summary>
/// Deterministic timer state machine and bell-crossing detector matching web/js/timekeeper.js.
/// Uses caller-supplied monotonic millisecond timestamps for deterministic testing.
/// </summary>
public sealed class TimerEngine
{
    private long _startTimestampMs;
    private long? _lastTickTimestampMs;

    public TimerState State { get; private set; } = TimerState.Standby;

    public int Phase { get; private set; }

    public long CurrentTimeMs { get; private set; }

    public long InitialTimeMs { get; private set; }

    public long Bell1Ms { get; private set; } = 15L * 60L * 1000L;

    public long Bell2Ms { get; private set; } = 20L * 60L * 1000L;

    public long Bell3Ms { get; private set; } = 25L * 60L * 1000L;

    public string FormattedTime => TimeFormatter.FormatMilliseconds(CurrentTimeMs);

    public string StatusText => State switch
    {
        TimerState.Standby => "STANDBY",
        TimerState.Running => string.Empty,
        TimerState.Paused => "PAUSED",
        _ => string.Empty
    };

    public TimerEngine()
    {
        CurrentTimeMs = InitialTimeMs;
    }

    public void Standby()
    {
        State = TimerState.Standby;
        Phase = 0;
        CurrentTimeMs = InitialTimeMs;
        _lastTickTimestampMs = null;
    }

    public bool Start(long nowMs)
    {
        if (State == TimerState.Running)
        {
            return false;
        }

        State = TimerState.Running;
        _startTimestampMs = nowMs - CurrentTimeMs;
        _lastTickTimestampMs = nowMs;
        return true;
    }

    public bool Pause(long nowMs)
    {
        if (State != TimerState.Running)
        {
            return false;
        }

        CurrentTimeMs = nowMs - _startTimestampMs;
        State = TimerState.Paused;
        _lastTickTimestampMs = null;
        return true;
    }

    public bool ToggleStartPause(long nowMs)
    {
        return State == TimerState.Running ? Pause(nowMs) : Start(nowMs);
    }

    /// <summary>
    /// Forces the displayed time to a new value without changing state or triggering skipped bells.
    /// </summary>
    public void ForceSetTime(long newTimeMs, long nowMs)
    {
        CurrentTimeMs = newTimeMs;
        _startTimestampMs = nowMs - newTimeMs;
        _lastTickTimestampMs = State == TimerState.Running ? nowMs : null;
    }

    public void SetInitialTime(long initialTimeMs)
    {
        InitialTimeMs = initialTimeMs;
        if (State == TimerState.Standby)
        {
            CurrentTimeMs = initialTimeMs;
        }
    }

    public void SetBellTimes(long bell1Ms, long bell2Ms, long bell3Ms)
    {
        Bell1Ms = bell1Ms;
        Bell2Ms = bell2Ms;
        Bell3Ms = bell3Ms;
    }

    public TickResult Tick(long nowMs)
    {
        if (State != TimerState.Running)
        {
            return new TickResult(CurrentTimeMs, FormattedTime, Array.Empty<BellEvent>());
        }

        CurrentTimeMs = nowMs - _startTimestampMs;

        List<BellEvent>? triggered = null;
        if (_lastTickTimestampMs is long lastMs)
        {
            CheckBell(1, Bell1Ms, lastMs, nowMs, ref triggered);
            CheckBell(2, Bell2Ms, lastMs, nowMs, ref triggered);
            CheckBell(3, Bell3Ms, lastMs, nowMs, ref triggered);
        }

        if (_lastTickTimestampMs is null || nowMs > _lastTickTimestampMs.Value)
        {
            _lastTickTimestampMs = nowMs;
        }

        return new TickResult(
            CurrentTimeMs,
            FormattedTime,
            triggered is null ? Array.Empty<BellEvent>() : triggered);
    }

    private void CheckBell(
        int bellNumber,
        long bellOffsetMs,
        long lastMs,
        long nowMs,
        ref List<BellEvent>? triggered)
    {
        long bellWallMs = _startTimestampMs + bellOffsetMs;
        if (lastMs < bellWallMs && bellWallMs <= nowMs)
        {
            Phase = bellNumber;
            triggered ??= new List<BellEvent>(3);
            triggered.Add(new BellEvent(bellNumber, bellNumber));
        }
    }
}
