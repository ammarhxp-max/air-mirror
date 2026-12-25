using System.ComponentModel;
using AirMirror.Core.Video;
using AirMirror.Platform;

namespace AirMirror.Core.Session;

/// <summary>The real read-only checks. Nothing here changes anything on the PC.</summary>
public sealed class WindowsSystemProbe : ISystemProbe
{
    /// <summary>Everything the receiver needs next to it. The three DLLs are what the receiver program was linked against.</summary>
    public static readonly string[] RequiredReceiverFiles =
    {
        AppPaths.ReceiverExeName, "libcrypto-4-x64.dll", "libplist-2.0.dll", "libwinpthread-1.dll",
    };

    private readonly string _baseDir;
    public WindowsSystemProbe(string baseDir) => _baseDir = baseDir;

    public NetworkInfo? PrimaryNetwork() => NetworkProfiles.GetPrimary();

    public FirewallVerdict Firewall() => FirewallRules.Check(AppPaths.ReceiverExe(_baseDir), out _);

    public IReadOnlyList<string> BusyPorts() => ReceiverPorts.Busy();

    public IReadOnlyList<string> MissingFiles()
    {
        var missing = new List<string>();
        foreach (string f in RequiredReceiverFiles)
            if (!File.Exists(Path.Combine(_baseDir, AppPaths.ReceiverFolder, f))) missing.Add(Path.Combine(AppPaths.ReceiverFolder, f));
        if (!File.Exists(AppPaths.HelperExe(_baseDir))) missing.Add(AppPaths.HelperExeName);
        return missing;
    }

    public bool DecoderAvailable() => MftH264Decoder.IsAvailable();
}

/// <summary>
/// Asks the elevated helper to do one of three named things. Windows shows its own approval prompt each time;
/// if the person declines, nothing is changed and that is reported as such.
/// </summary>
public sealed class ElevatedActions : IPrivilegedActions
{
    private readonly string _helper;
    private readonly Func<string, string[], int> _run;
    private readonly Action<string> _log;

    public ElevatedActions(string baseDir, Action<string> log, Func<string, string[], int>? runner = null)
    {
        _helper = AppPaths.HelperExe(baseDir);
        _log = log;
        _run = runner ?? ((exe, args) => Elevation.RunHelper(exe, args));
    }

    public Task<ActionOutcome> SetNetworkCategory(Guid networkId, NetworkCategory category) =>
        Run(new HelperCommand(HelperVerb.SetCategory, networkId, category));

    public Task<ActionOutcome> AddFirewallRule() => Run(new HelperCommand(HelperVerb.AddFirewallRule));

    public Task<ActionOutcome> RemoveFirewallRule() => Run(new HelperCommand(HelperVerb.RemoveFirewallRule));

    private Task<ActionOutcome> Run(HelperCommand cmd) => Task.Run(() =>
    {
        try
        {
            int code = _run(_helper, HelperProtocol.ToArguments(cmd));
            _log($"administrator action {cmd.Verb}: exit {code}");
            return code switch
            {
                Elevation.ExitOk => ActionOutcome.Done,
                Elevation.Declined => ActionOutcome.Declined,
                _ => ActionOutcome.Failed,
            };
        }
        catch (Exception ex) when (ex is FileNotFoundException or Win32Exception or InvalidOperationException)
        {
            _log($"administrator action {cmd.Verb} could not start: {ex.GetType().Name}");
            return ActionOutcome.Failed;
        }
    });
}
