using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Avalonia.Platform;

namespace TimeKeeper.Services;

/// <summary>
/// Plays embedded chime WAV resources without extra NuGet dependencies.
/// Extracts assets to a per-process temporary directory and plays via:
/// - Windows: winmm.dll mciSendStringW on a dedicated STA/worker thread
/// - macOS: /usr/bin/afplay child process
/// All failures are swallowed so playback errors never crash the app.
/// </summary>
public sealed class ChimePlayer : IDisposable
{
    private const int ChimeCount = 3;

    private readonly string _tempDir;
    private readonly string?[] _chimePaths = new string?[ChimeCount];
    private readonly BlockingCollection<int>? _windowsQueue;
    private readonly Thread? _windowsWorker;
    private bool _disposed;

    public ChimePlayer()
    {
        _tempDir = Path.Combine(
            Path.GetTempPath(),
            "TimeKeeper",
            $"audio-{Environment.ProcessId}");

        ExtractAssets();

        if (OperatingSystem.IsWindows())
        {
            _windowsQueue = new BlockingCollection<int>(new ConcurrentQueue<int>());
            _windowsWorker = new Thread(RunWindowsMciLoop)
            {
                IsBackground = true,
                Name = "TimeKeeper-MCI-Audio"
            };
            _windowsWorker.Start();
        }
    }

    public void Play(int chimeNumber)
    {
        if (_disposed || chimeNumber is < 1 or > ChimeCount)
        {
            return;
        }

        string? path = _chimePaths[chimeNumber - 1];
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                _windowsQueue?.TryAdd(chimeNumber);
            }
            else if (OperatingSystem.IsMacOS())
            {
                PlayMacOs(path);
            }
        }
        catch
        {
            // Playback errors must never crash the timer.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            if (_windowsQueue is not null)
            {
                _windowsQueue.CompleteAdding();
                _windowsWorker?.Join(500);
                _windowsQueue.Dispose();
            }
        }
        catch
        {
            // Best-effort shutdown.
        }

        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Best-effort temp cleanup.
        }
    }

    private void ExtractAssets()
    {
        try
        {
            Directory.CreateDirectory(_tempDir);
            for (int i = 1; i <= ChimeCount; i++)
            {
                try
                {
                    var uri = new Uri($"avares://TimeKeeper/Assets/chime{i}.wav");
                    using Stream source = AssetLoader.Open(uri);
                    string targetPath = Path.Combine(_tempDir, $"chime{i}.wav");
                    using FileStream destination = File.Create(targetPath);
                    source.CopyTo(destination);
                    _chimePaths[i - 1] = targetPath;
                }
                catch (Exception ex)
                {
                    _chimePaths[i - 1] = null;
                    LogAudioError($"extract chime{i} failed: {ex.GetType().Name} {ex.Message}");
                }
            }
        }
        catch
        {
            // Ignore extraction failures so the app stays usable silently.
        }
    }

    private void RunWindowsMciLoop()
    {
        if (_windowsQueue is null)
        {
            return;
        }

        try
        {
            foreach (int chimeNumber in _windowsQueue.GetConsumingEnumerable())
            {
                try
                {
                    string? path = _chimePaths[chimeNumber - 1];
                    if (string.IsNullOrEmpty(path))
                    {
                        continue;
                    }

                    string alias = $"tk_chime{chimeNumber}";
                    _ = MciSendString($"close {alias}", null, 0, IntPtr.Zero);
                    // "wait" is required: without it the open completes
                    // asynchronously and the following play can be issued
                    // before the device is ready, failing silently.
                    int openResult = MciSendString(
                        $"open \"{path}\" type waveaudio alias {alias} wait",
                        null, 0, IntPtr.Zero);
                    if (openResult != 0)
                    {
                        LogMciError("open", openResult);
                        continue;
                    }

                    int playResult = MciSendString($"play {alias} from 0", null, 0, IntPtr.Zero);
                    if (playResult != 0)
                    {
                        LogMciError("play", playResult);
                    }
                }
                catch
                {
                    // Ignore per-playback failures.
                }
            }
        }
        catch
        {
            // Exit worker loop cleanly.
        }
        finally
        {
            for (int i = 1; i <= ChimeCount; i++)
            {
                try
                {
                    _ = MciSendString($"close tk_chime{i}", null, 0, IntPtr.Zero);
                }
                catch
                {
                    // Ignore close errors.
                }
            }
        }
    }

    private static void PlayMacOs(string path)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "/usr/bin/afplay",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add(path);

        var process = new Process
        {
            StartInfo = psi,
            EnableRaisingEvents = true
        };
        process.Exited += (_, _) =>
        {
            try
            {
                process.Dispose();
            }
            catch
            {
                // Ignore disposal errors.
            }
        };

        if (!process.Start())
        {
            process.Dispose();
        }
    }

    private static void LogMciError(string operation, int errorCode)
    {
        var message = new StringBuilder(256);
        _ = MciGetErrorString(errorCode, message, message.Capacity);
        LogAudioError($"MCI {operation} failed: {errorCode} {message}");
    }

    private static void LogAudioError(string detail)
    {
        try
        {
            string logDir = Path.Combine(Path.GetTempPath(), "TimeKeeper");
            Directory.CreateDirectory(logDir);
            File.AppendAllText(
                Path.Combine(logDir, "audio.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {detail}{Environment.NewLine}");
        }
        catch
        {
            // Logging must never crash the timer.
        }
    }

    [DllImport("winmm.dll", EntryPoint = "mciGetErrorStringW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MciGetErrorString(
        int errorCode,
        StringBuilder errorText,
        int errorTextLength);

    [DllImport("winmm.dll", EntryPoint = "mciSendStringW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MciSendString(
        string command,
        StringBuilder? returnValue,
        int returnLength,
        IntPtr callback);
}
