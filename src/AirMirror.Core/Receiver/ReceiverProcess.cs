using System.Diagnostics;
using AirMirror.Platform;

namespace AirMirror.Core.Receiver;

/// <summary>What the controller needs from the receiver. The real one is a child process; tests use a stand-in.</summary>
public interface IReceiver : IDisposable
{
    event Action<ReceiverEvent>? Event;
    /// <summary>One H.264 access unit. Called on the receiver's reader thread; the buffer is only valid during the call.</summary>
    event Action<byte[], int>? Video;
    /// <summary>The program ended. The argument is its exit code (or -1 if it had to be ended).</summary>
    event Action<int>? Exited;
    void Start();
    /// <summary>Asks it to stop (closes its stdin), then ends it if it has not stopped within a few seconds.</summary>
    void Stop();
}

/// <summary>Runs airmirror-receiver.exe as a child process and turns its stdout into events and video.</summary>
public sealed class ReceiverProcess : IReceiver
{
    private readonly string _exe, _deviceName;
    private readonly ChildProcessJob? _job;
    private readonly Action<string> _log;
    private Process? _proc;
    private int _exitReported;

    public event Action<ReceiverEvent>? Event;
    public event Action<byte[], int>? Video;
    public event Action<int>? Exited;

    private readonly string[] _extraArgs;

    /// <param name="extraArguments">Normally none. Tests pass "--version" to exercise the process handling without opening any ports.</param>
    public ReceiverProcess(string exePath, string deviceName, ChildProcessJob? job, Action<string> log, IEnumerable<string>? extraArguments = null)
    {
        _exe = exePath; _deviceName = deviceName; _job = job; _log = log;
        _extraArgs = extraArguments?.ToArray() ?? Array.Empty<string>();
    }

    public void Start()
    {
        var psi = new ProcessStartInfo(_exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(_exe)!,     // its DLLs sit next to it
        };
        psi.ArgumentList.Add("--name");
        psi.ArgumentList.Add(_deviceName);
        foreach (string a in _extraArgs) psi.ArgumentList.Add(a);
        _proc = Process.Start(psi) ?? throw new InvalidOperationException("The receiver could not be started.");
        try { _job?.Assign(_proc); } catch (Exception ex) { _log($"could not attach the receiver to the job object: {ex.Message}"); }

        var reader = new Thread(ReadStdout) { IsBackground = true, Name = "receiver-stdout" };
        reader.Start();
        var err = new Thread(ReadStderr) { IsBackground = true, Name = "receiver-stderr" };
        err.Start();
    }

    private void ReadStdout()
    {
        Process p = _proc!;
        bool clean = true;
        try
        {
            clean = ReceiverProtocol.ReadAll(p.StandardOutput.BaseStream,
                (buf, len) => Video?.Invoke(buf, len),
                ev => { Event?.Invoke(ev); });
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        if (!clean) _log("the receiver sent data that did not follow its protocol; ending it");
        if (!clean) { try { p.Kill(); } catch (InvalidOperationException) { } }
        try { p.WaitForExit(2000); } catch (InvalidOperationException) { }
        ReportExit(p.HasExited ? p.ExitCode : -1);
    }

    private void ReadStderr()
    {
        try
        {
            string? line;
            while ((line = _proc!.StandardError.ReadLine()) is not null) _log("receiver: " + line);
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
    }

    private void ReportExit(int code)
    {
        if (Interlocked.Exchange(ref _exitReported, 1) == 0) Exited?.Invoke(code);
    }

    public void Stop()
    {
        Process? p = _proc;
        if (p is null) return;
        try { p.StandardInput.Close(); } catch (Exception ex) when (ex is IOException or InvalidOperationException) { }
        try
        {
            if (!p.WaitForExit(3000)) { _log("the receiver did not stop in time; ending it"); p.Kill(); p.WaitForExit(2000); }
        }
        catch (InvalidOperationException) { }
    }

    public void Dispose()
    {
        Stop();
        _proc?.Dispose();
        _proc = null;
    }
}
