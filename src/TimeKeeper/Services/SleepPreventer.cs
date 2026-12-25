using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TimeKeeper.Services;

/// <summary>
/// Prevents display and system sleep while the timer is running:
/// - Windows: SetThreadExecutionState
/// - macOS: /usr/bin/caffeinate -d -i -w &lt;pid&gt;
/// All failures are ignored so the timer never stops or crashes.
/// </summary>
public sealed class SleepPreventer : IDisposable
{
    private const uint EsContinuous = 0x80000000u;
    private const uint EsSystemRequired = 0x00000001u;
    private const uint EsDisplayRequired = 0x00000002u;

    private bool _active;
    private Process? _caffeinateProcess;

    public void SetActive(bool active)
    {
        if (_active == active)
        {
            return;
        }

        _active = active;

        try
        {
            if (OperatingSystem.IsWindows())
            {
                uint flags = active
                    ? EsContinuous | EsDisplayRequired | EsSystemRequired
                    : EsContinuous;
                _ = SetThreadExecutionState(flags);
            }
            else if (OperatingSystem.IsMacOS())
            {
                if (active)
                {
                    StartCaffeinate();
                }
                else
                {
                    StopCaffeinate();
                }
            }
        }
        catch
        {
            // Sleep prevention is best-effort and must never break the timer.
        }
    }

    public void Dispose()
    {
        SetActive(false);
        StopCaffeinate();
    }

    private void StartCaffeinate()
    {
        StopCaffeinate();

        var psi = new ProcessStartInfo
        {
            FileName = "/usr/bin/caffeinate",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("-d");
        psi.ArgumentList.Add("-i");
        psi.ArgumentList.Add("-w");
        psi.ArgumentList.Add(Environment.ProcessId.ToString());

        var process = new Process { StartInfo = psi };
        if (process.Start())
        {
            _caffeinateProcess = process;
        }
        else
        {
            process.Dispose();
        }
    }

    private void StopCaffeinate()
    {
        Process? process = _caffeinateProcess;
        _caffeinateProcess = null;
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Ignore kill failures.
        }
        finally
        {
            try
            {
                process.Dispose();
            }
            catch
            {
                // Ignore disposal errors.
            }
        }
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint SetThreadExecutionState(uint esFlags);
}
