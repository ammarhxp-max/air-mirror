using AirMirror.Core.Receiver;
using AirMirror.Core.Video;
using AirMirror.Platform;

namespace AirMirror.Core.Session;

/// <summary>Read-only questions about this PC. The real one asks Windows; tests answer from a script.</summary>
public interface ISystemProbe
{
    NetworkInfo? PrimaryNetwork();
    FirewallVerdict Firewall();
    IReadOnlyList<string> BusyPorts();
    /// <summary>Names of required files that are not where they should be. Empty when everything is present.</summary>
    IReadOnlyList<string> MissingFiles();
    bool DecoderAvailable();
}

public enum ActionOutcome { Done, Declined, Failed }

/// <summary>Changes that need administrator rights. Each one is a single named action, never a free-form command.</summary>
public interface IPrivilegedActions
{
    Task<ActionOutcome> SetNetworkCategory(Guid networkId, NetworkCategory category);
    Task<ActionOutcome> AddFirewallRule();
    Task<ActionOutcome> RemoveFirewallRule();
}

/// <summary>Where decoded pictures go. The real one is the viewer window.</summary>
public interface IFrameSink
{
    /// <summary>Called on the receiver's reader thread for every decoded picture; the buffer is only valid during the call.</summary>
    void Present(ReadOnlySpan<byte> bgra, int width, int height);
    void Open();
    void Close();
    /// <summary>Raised when the person closes the viewer window themselves.</summary>
    event Action? ClosedByUser;
}

public interface IClock
{
    Task Delay(TimeSpan time, CancellationToken ct);
}

public sealed class SystemClock : IClock
{
    public Task Delay(TimeSpan time, CancellationToken ct) => Task.Delay(time, ct);
}

public sealed class SessionDependencies
{
    public required ISystemProbe Probe { get; init; }
    public required IPrivilegedActions Privileged { get; init; }
    public required Func<IReceiver> ReceiverFactory { get; init; }
    public required Func<IVideoDecoder> DecoderFactory { get; init; }
    public required IFrameSink Viewer { get; init; }
    public required Settings.SettingsStore Settings { get; init; }
    public required Action<string> Log { get; init; }
    public IClock Clock { get; init; } = new SystemClock();
    public string AppVersion { get; init; } = "0.1.0";
    public string AppName { get; init; } = "Air Mirror";
    /// <summary>How long after mirroring starts to wait for the first readable picture before giving up.</summary>
    public TimeSpan FirstFrameTimeout { get; init; } = TimeSpan.FromSeconds(12);
}
