using System.IO;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Windows.Threading;
using AirMirror.Core.Receiver;
using AirMirror.Core.Session;
using AirMirror.Core.Settings;
using AirMirror.Core.Video;
using AirMirror.Platform;
using Microsoft.Win32;

namespace AirMirror.App;

/// <summary>Wires the real pieces together: Windows checks, the elevated helper, the receiver program, the decoder and the viewer.</summary>
internal sealed class AppHost : IDisposable
{
    /// <summary>The name shown to people and to the iPhone. A working title: change it here and in the ui folder.</summary>
    public const string AppName = "Air Mirror";

    public AppLog Log { get; }
    public SettingsStore Settings { get; }
    public ViewerSink Viewer { get; }
    public SessionController Controller { get; }
    public string DataFolder { get; }

    private readonly ChildProcessJob _job = new();
    private readonly Timer _netDebounce;

    public AppHost(Dispatcher ui, string dataFolder, string baseDir)
    {
        DataFolder = dataFolder;
        Directory.CreateDirectory(dataFolder);
        Log = new AppLog(dataFolder);
        Settings = new SettingsStore(dataFolder);
        Viewer = new ViewerSink(ui, Log.Write);

        string receiverExe = AppPaths.ReceiverExe(baseDir);
        Controller = new SessionController(new SessionDependencies
        {
            Probe = new WindowsSystemProbe(baseDir),
            Privileged = new ElevatedActions(baseDir, Log.Write),
            ReceiverFactory = () => new ReceiverProcess(receiverExe, AppName, _job, Log.Write),
            DecoderFactory = () => new MftH264Decoder(),
            Viewer = Viewer,
            Settings = Settings,
            Log = Log.Write,
            AppName = AppName,
            AppVersion = Version(),
        })
        {
            LogTail = () => Log.Tail(200),
        };

        _netDebounce = new Timer(_ => Controller.NotifyNetworkChanged(), null, Timeout.Infinite, Timeout.Infinite);
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;
    }

    private static string Version()
    {
        string? v = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(v)) return "0.1.0";
        int plus = v.IndexOf('+');
        return plus > 0 ? v[..plus] : v;
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) { Log.Write("power: resumed"); Controller.NotifySystemResumed(); }
    }

    // Wi-Fi often fires several change events in a burst; act once, after things settle.
    private void OnNetworkChanged(object? sender, EventArgs e) => _netDebounce.Change(2000, Timeout.Infinite);

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
        _netDebounce.Dispose();
        Controller.Dispose();         // stops the receiver
        Viewer.Close();
        _job.Dispose();
    }
}
