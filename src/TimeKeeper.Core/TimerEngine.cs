namespace TimeKeeper.Core;

/// <summary>
/// Deterministic timer state machine and bell-crossing detector matching web/js/timekeeper.js,
/// supporting both CountUp and CountDown modes.
/// Uses caller-supplied monotonic millisecond timestamps for deterministic testing.
/// </summary>
public sealed class TimerEngine
{
    private long _referenceWallMs;
    private long _referenceTimeMs;
    private long? _lastTickTimeMs;

    public TimerMode Mode { get; private set; } = TimerMode.CountUp;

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

    public void SetMode(TimerMode mode)
    {
        if (Mode == mode)
        {
            return;
        }

        Mode = mode;
        Standby();
    }

    public void Standby()
    {
        State = TimerState.Standby;
        Phase = 0;
        CurrentTimeMs = InitialTimeMs;
        _lastTickTimeMs = null;
    }

    public bool Start(long nowMs)
    {
        if (State == TimerState.Running)
        {
            return false;
        }

        State = TimerState.Running;
        _referenceWallMs = nowMs;
        _referenceTimeMs = CurrentTimeMs;
        _lastTickTimeMs = CurrentTimeMs;
        return true;
    }

    public bool Pause(long nowMs)
    {
        if (State != TimerState.Running)
        {
            return false;
        }

        CurrentTimeMs = ComputeCurrentTimeMs(nowMs);
        State = TimerState.Paused;
        _lastTickTimeMs = null;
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
        _referenceWallMs = nowMs;
        _referenceTimeMs = newTimeMs;
        _lastTickTimeMs = State == TimerState.Running ? newTimeMs : null;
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

        long newTimeMs = ComputeCurrentTimeMs(nowMs);
        CurrentTimeMs = newTimeMs;

        List<BellEvent>? triggered = null;
        if (_lastTickTimeMs is long prevTimeMs)
        {
            CheckBell(1, Bell1Ms, prevTimeMs, newTimeMs, ref triggered);
            CheckBell(2, Bell2Ms, prevTimeMs, newTimeMs, ref triggered);
            CheckBell(3, Bell3Ms, prevTimeMs, newTimeMs, ref triggered);
        }

        if (_lastTickTimeMs is null ||
            (Mode == TimerMode.CountDown ? newTimeMs < _lastTickTimeMs.Value : newTimeMs > _lastTickTimeMs.Value))
        {
            _lastTickTimeMs = newTimeMs;
        }

        return new TickResult(
            CurrentTimeMs,
            FormattedTime,
            triggered is null ? Array.Empty<BellEvent>() : triggered);
    }

    private long ComputeCurrentTimeMs(long nowMs)
    {
        long delta = nowMs - _referenceWallMs;
        return Mode == TimerMode.CountDown
            ? _referenceTimeMs - delta
            : _referenceTimeMs + delta;
    }

    private void CheckBell(
        int bellNumber,
        long bellMs,
        long prevTimeMs,
        long newTimeMs,
        ref List<BellEvent>? triggered)
    {
        bool crossed = Mode == TimerMode.CountDown
            ? newTimeMs <= bellMs && bellMs < prevTimeMs
            : prevTimeMs < bellMs && bellMs <= newTimeMs;

        if (crossed)
        {
            Phase = bellNumber;
            triggered ??= new List<BellEvent>(3);
            triggered.Add(new BellEvent(bellNumber, bellNumber));
        }
    }
}
