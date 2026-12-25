using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Channels;
using AirMirror.Core.Receiver;
using AirMirror.Core.Settings;
using AirMirror.Core.Video;
using AirMirror.Platform;

namespace AirMirror.Core.Session;

/// <summary>
/// Owns what the window shows. Every screen is chosen from a real signal (a Windows check, a receiver event, a
/// decoded picture), never from a timer standing in for progress. All work runs one item at a time on one queue,
/// so state is only ever changed from one thread.
/// </summary>
public sealed class SessionController : IDisposable
{
    private readonly SessionDependencies _d;
    private readonly UiState _s = new();
    private readonly Channel<Func<Task>> _queue = Channel.CreateUnbounded<Func<Task>>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Task _loop;
    private readonly object _decoderLock = new();
    private readonly CancellationTokenSource _lifetime = new();

    private IReceiver? _receiver;
    private IVideoDecoder? _decoder;          // guarded by _decoderLock; created and used on the receiver's reader thread
    private int _frameSignalled;
    private bool _stopRequested;
    private bool _firstFrameShown;
    private CancellationTokenSource? _frameTimeout;
    private CancellationTokenSource? _settle;   // set while waiting for Windows to recognise the network
    private long? _wokeAt;                      // Environment.TickCount64 at the last wake from sleep

    // Right after the PC wakes or joins a network, Windows lists it as Public until it has recognised it
    // (about 12 seconds on the PC this was found on). Wait this long before believing "Public".
    private const int SettleSeconds = 30;
    private volatile string _json = "{}";

    public event Action<UiState, string>? StateChanged;
    /// <summary>Optional: returns the tail of the app log for the diagnostics file.</summary>
    public Func<string>? LogTail { get; set; }

    public SessionController(SessionDependencies deps)
    {
        _d = deps;
        _d.Viewer.ClosedByUser += OnViewerClosedByUser;
        _s.AppName = deps.AppName;
        _s.Version = deps.AppVersion;
        _loop = Task.Run(RunLoop);
        Post(() => { Initialize(); return Task.CompletedTask; });
    }

    /// <summary>The state to draw right now, as JSON. Safe to read from any thread.</summary>
    public string CurrentJson => _json;
    /// <summary>The live state object. Read it only after <see cref="WaitIdleAsync"/> or from a StateChanged handler.</summary>
    public UiState State => _s;

    public void Send(UiCommand command) => Post(() => HandleCommand(command));
    public void NotifySystemResumed() => Post(() =>
    {
        _wokeAt = Environment.TickCount64;
        return RestartIfRunning("the PC woke from sleep");
    });
    public void NotifyNetworkChanged() => Post(() => OnNetworkChanged());

    /// <summary>Completes when every item queued so far has finished.</summary>
    public Task WaitIdleAsync()
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() => { tcs.TrySetResult(); return Task.CompletedTask; });
        return tcs.Task;
    }

    // ------------------------------------------------------------------ queue

    private void Post(Func<Task> work) => _queue.Writer.TryWrite(work);
    private void Post(Action work) => Post(() => { work(); return Task.CompletedTask; });

    private async Task RunLoop()
    {
        await foreach (Func<Task> work in _queue.Reader.ReadAllAsync())
        {
            try { await work(); }
            catch (Exception ex)
            {
                _d.Log($"unexpected error: {ex.GetType().Name}: {ex.Message}");
                _s.Error = "Something went wrong. Try again, or save diagnostics from the Network changes panel.";
                _s.Busy = null;
            }
            Publish();
        }
    }

    private void Publish()
    {
        RefreshChangeList();
        string json = _s.ToJson();
        _json = json;
        StateChanged?.Invoke(_s, json);
    }

    private void SetScreen(string screen)
    {
        if (_s.Screen != screen) _d.Log($"screen: {_s.Screen} -> {screen}");
        _s.Screen = screen;
    }

    // ------------------------------------------------------------------ start-up

    private void Initialize()
    {
        _s.Onboarded = _d.Settings.Load().Onboarded;
        RefreshNetwork();
        _d.Log($"started; onboarded={_s.Onboarded}");
    }

    private void RefreshNetwork()
    {
        NetworkInfo? n = SafeProbe(() => _d.Probe.PrimaryNetwork(), null);
        _s.Network = n is null
            ? new NetworkView { Found = false }
            : new NetworkView { Found = true, Name = n.Name, Category = n.Category.ToString().ToLowerInvariant() };
        FirewallVerdict fw = SafeProbe(() => _d.Probe.Firewall(), FirewallVerdict.NoRule);
        _s.Firewall = fw switch { FirewallVerdict.Allowed => "allowed", FirewallVerdict.Blocked => "blocked", _ => "none" };
    }

    private T SafeProbe<T>(Func<T> f, T fallback)
    {
        try { return f(); }
        catch (Exception ex) { _d.Log($"system check failed: {ex.GetType().Name}: {ex.Message}"); return fallback; }
    }

    // ------------------------------------------------------------------ commands

    private async Task HandleCommand(UiCommand c)
    {
        if (_s.Busy is not null) return;                  // an approval is in progress; ignore stray clicks
        _s.Error = null;
        switch (c.Name)
        {
            case "getStarted":
            case "setupAgain":
                GoTo("net"); break;
            case "back": Back(); break;
            case "continue": Continue(); break;
            case "switchPrivate": await SwitchPrivate(); break;
            case "skipPrivate": _s.NetworkSkipped = true; if (_s.Screen == "err-public") await Start(); else GoTo("fw"); break;
            case "addRule": await AddRule(); break;
            case "recheck": RefreshChecks(); break;
            case "finish": Finish(); break;
            case "start":
                if (_wokeAt is long woke && Environment.TickCount64 - woke < SettleSeconds * 1000) await StartWhenNetworkSettles();
                else await Start();
                break;
            case "stop": await StopAll(); break;
            case "undo": await Undo(c.Arg); break;
            case "fixPublic": if (await SwitchPrivate() && _s.Network.Category == "private") await Start(); break;
            case "fixFirewall": if (await AddRule() && _s.Firewall == "allowed") await Start(); break;
            case "dismissError": break;
            default: _d.Log($"ignored unknown command '{c.Name}'"); break;
        }
    }

    private void GoTo(string screen)
    {
        CancelSettle();
        RefreshNetwork();
        SetScreen(screen);
        _s.Note = null;
        if (screen == "verify") RefreshChecks();
    }

    private void Back()
    {
        switch (_s.Screen)
        {
            case "net": SetScreen("landing"); break;
            case "fw": GoTo("net"); break;
            case "phone": GoTo("fw"); break;
            case "verify": GoTo("phone"); break;
        }
    }

    private void Continue()
    {
        RefreshNetwork();
        switch (_s.Screen)
        {
            case "net":
                if (_s.Network.Category == "private" || _s.NetworkSkipped) GoTo("fw");
                else _s.Error = "This network is still Public. Switch it to Private, or choose “Continue anyway”.";
                break;
            case "fw":
                if (_s.Firewall == "allowed") GoTo("phone");
                else _s.Error = _s.Firewall == "blocked" ? "A firewall rule is blocking Air Mirror. Remove it in Windows Security, then check again." : "The firewall rule is not in place yet.";
                break;
            case "phone": GoTo("verify"); break;
        }
    }

    private async Task<bool> SwitchPrivate()
    {
        NetworkInfo? n = SafeProbe(() => _d.Probe.PrimaryNetwork(), null);
        if (n is null) { _s.Error = "No network connection was found. Connect to Wi-Fi and try again."; return false; }
        if (n.Category == NetworkCategory.Private) { RefreshNetwork(); return true; }
        if (n.Category != NetworkCategory.Public) { _s.Error = "This network is managed by your organization, so Air Mirror won't change it."; return false; }

        _s.Busy = "Waiting for Windows approval…";
        Publish();
        ActionOutcome r = await _d.Privileged.SetNetworkCategory(n.NetworkId, NetworkCategory.Private);
        _s.Busy = null;
        RefreshNetwork();
        if (r == ActionOutcome.Declined) { _s.Error = "You declined the Windows prompt, so nothing was changed."; return false; }
        if (r != ActionOutcome.Done || _s.Network.Category != "private") { _s.Error = "Windows did not make the change. The network is still " + _s.Network.Category + "."; return false; }

        _d.Settings.Update(s => s.Changes.Add(new ChangeRecord { Kind = "network-category", NetworkId = n.NetworkId, NetworkName = n.Name, From = NetworkCategory.Public, To = NetworkCategory.Private }));
        _d.Log("network switched to Private with approval");
        return true;
    }

    private async Task<bool> AddRule()
    {
        _s.Busy = "Waiting for Windows approval…";
        Publish();
        ActionOutcome r = await _d.Privileged.AddFirewallRule();
        _s.Busy = null;
        RefreshNetwork();
        if (r == ActionOutcome.Declined) { _s.Error = "You declined the Windows prompt, so nothing was changed."; return false; }
        if (r != ActionOutcome.Done || _s.Firewall != "allowed") { _s.Error = "Windows did not add the rule. Check that no other rule blocks Air Mirror."; return false; }
        _d.Settings.Update(s => { s.Changes.RemoveAll(x => x.Kind == "firewall-rule"); s.Changes.Add(new ChangeRecord { Kind = "firewall-rule" }); });
        _d.Log("firewall rule added with approval");
        return true;
    }

    private void RefreshChecks()
    {
        RefreshNetwork();
        var checks = new List<CheckView>();
        bool priv = _s.Network.Category == "private";
        checks.Add(new CheckView
        {
            Id = "network",
            Title = "Network is Private",
            Ok = priv || _s.NetworkSkipped,
            Detail = !_s.Network.Found ? "No network connection found." : priv ? "Wi-Fi or Ethernet is set to Private." : _s.NetworkSkipped ? "Still " + _s.Network.Category + ". You chose to continue anyway; your iPhone may not be able to connect." : "Windows says " + _s.Network.Category + ". Go back to step 1.",
        });
        checks.Add(new CheckView
        {
            Id = "firewall",
            Title = "Firewall rule is in place",
            Ok = _s.Firewall == "allowed",
            Detail = _s.Firewall == "allowed" ? "Private networks, local network only." : _s.Firewall == "blocked" ? "Another rule blocks Air Mirror." : "No Air Mirror rule found. Go back to step 2.",
        });
        IReadOnlyList<string> missing = SafeProbe(() => _d.Probe.MissingFiles(), new List<string> { "unknown" });
        checks.Add(new CheckView { Id = "files", Title = "Air Mirror's files are complete", Ok = missing.Count == 0, Detail = missing.Count == 0 ? "Receiver and helper found." : "Missing: " + string.Join(", ", missing) });
        bool dec = SafeProbe(() => _d.Probe.DecoderAvailable(), false);
        checks.Add(new CheckView { Id = "decoder", Title = "Windows can decode the video", Ok = dec, Detail = dec ? "Windows' built-in H.264 decoder is present." : "Windows' H.264 decoder is missing (Media Feature Pack on N editions)." });
        IReadOnlyList<string> busy = SafeProbe(() => _d.Probe.BusyPorts(), new List<string>());
        checks.Add(new CheckView { Id = "ports", Title = "The receiver's ports are free", Ok = busy.Count == 0, Detail = busy.Count == 0 ? "Nothing else is using them." : "In use by another program: " + string.Join(", ", busy) });
        _s.Checks = checks;
        _s.ChecksOk = checks.All(c => c.Ok);
    }

    private void Finish()
    {
        RefreshChecks();
        if (!_s.ChecksOk) { _s.Error = "Some checks did not pass yet."; return; }
        _d.Settings.Update(s => s.Onboarded = true);
        _s.Onboarded = true;
        SetScreen("landing");
    }

    // ------------------------------------------------------------------ running

    private async Task Start()
    {
        CancelSettle();
        if (_receiver is not null) return;
        SetScreen("preparing"); _s.Note = null; _s.Pin = null; _s.Fps = 0;
        Publish();

        var gathered = await Task.Run(() => new
        {
            Missing = SafeProbe(() => _d.Probe.MissingFiles(), new List<string> { "unknown" }),
            Decoder = SafeProbe(() => _d.Probe.DecoderAvailable(), false),
            Net = SafeProbe(() => _d.Probe.PrimaryNetwork(), null),
            Fw = SafeProbe(() => _d.Probe.Firewall(), FirewallVerdict.NoRule),
            Busy = SafeProbe(() => _d.Probe.BusyPorts(), new List<string>()),
        });
        RefreshNetwork();

        if (gathered.Missing.Count > 0) { _s.Missing = gathered.Missing.ToList(); SetScreen("err-missing"); return; }
        if (!gathered.Decoder) { _s.Missing = new List<string> { "Windows' H.264 video decoder" }; SetScreen("err-missing"); return; }
        if (gathered.Net is null) { SetScreen("err-network"); return; }
        if (gathered.Net.Category == NetworkCategory.Domain) { SetScreen("err-domain"); return; }
        if (gathered.Net.Category != NetworkCategory.Private && !_s.NetworkSkipped) { SetScreen("err-public"); return; }
        if (gathered.Fw != FirewallVerdict.Allowed) { SetScreen("err-firewall"); return; }
        if (gathered.Busy.Count > 0) { _s.BusyPorts = gathered.Busy.ToList(); SetScreen("err-ports"); return; }
        _s.Missing = new(); _s.BusyPorts = new();

        StartReceiver();
    }

    private void StartReceiver()
    {
        SetScreen("starting");
        _stopRequested = false;
        _firstFrameShown = false;
        Interlocked.Exchange(ref _frameSignalled, 0);

        IReceiver r = _d.ReceiverFactory();
        r.Event += ev => OnReceiverEvent(r, ev);
        r.Video += (buf, len) => OnVideo(r, buf, len);
        r.Exited += code => Post(() => OnReceiverExited(r, code));
        _receiver = r;
        try { r.Start(); }
        catch (Exception ex)
        {
            _d.Log($"receiver failed to start: {ex.GetType().Name}: {ex.Message}");
            _receiver = null;
            r.Dispose();
            SetScreen("err-receiver");
        }
    }

    // Called on the receiver's reader thread. Events and video arrive in order on that one thread, so creating
    // the decoder here (before the next video packet is read) guarantees the keyframe is not missed.
    private void OnReceiverEvent(IReceiver from, ReceiverEvent ev)
    {
        if (!ReferenceEquals(from, _receiver)) return;
        if (ev.Kind == ReceiverEventKind.MirrorStart)
        {
            lock (_decoderLock)
            {
                DisposeDecoderLocked();
                Interlocked.Exchange(ref _frameSignalled, 0);
                IVideoDecoder dec = _d.DecoderFactory();
                dec.Frame += OnFrame;
                _decoder = dec;
            }
        }
        else if (ev.Kind is ReceiverEventKind.MirrorStop or ReceiverEventKind.Lost)
        {
            lock (_decoderLock) DisposeDecoderLocked();
        }
        Post(() => { HandleReceiverEvent(from, ev); return Task.CompletedTask; });
    }

    private void OnFrame(ReadOnlySpan<byte> bgra, int w, int h)
    {
        _d.Viewer.Present(bgra, w, h);
        if (Interlocked.Exchange(ref _frameSignalled, 1) == 0) Post(() => { OnFirstFrame(); return Task.CompletedTask; });
    }

    private void OnVideo(IReceiver from, byte[] buf, int len)
    {
        if (!ReferenceEquals(from, _receiver)) return;
        lock (_decoderLock)
        {
            if (_decoder is null) return;
            try { _decoder.Decode(buf.AsSpan(0, len)); }
            catch (VideoDecodeException ex)
            {
                DisposeDecoderLocked();
                Post(() => StreamFailed(from, ex.Message));
            }
        }
    }

    private void DisposeDecoderLocked()
    {
        _decoder?.Dispose();
        _decoder = null;
    }

    private void HandleReceiverEvent(IReceiver from, ReceiverEvent ev)
    {
        if (!ReferenceEquals(from, _receiver)) return;
        _d.Log($"receiver event: {ev}");
        string s = _s.Screen;
        switch (ev.Kind)
        {
            case ReceiverEventKind.Announced:
                if (s == "starting") SetScreen("waiting");
                break;
            case ReceiverEventKind.Pin:
                if (s is "starting" or "waiting" or "pin" && !string.IsNullOrEmpty(ev.Pin)) { _s.Pin = ev.Pin; _s.Note = null; SetScreen("pin"); }
                break;
            case ReceiverEventKind.PairFailed:
                if (s is "pin" or "waiting") { _s.Pin = null; _s.Note = "That PIN didn't match. Choose “Air Mirror” on your iPhone to try again."; SetScreen("waiting"); }
                break;
            case ReceiverEventKind.Paired:
                _s.Pin = null; _s.Note = null; SetScreen("connecting");
                break;
            case ReceiverEventKind.MirrorStart:
                _s.Pin = null; _s.Note = null; _firstFrameShown = false;
                SetScreen("connecting");
                ArmFirstFrameTimeout(from);
                break;
            case ReceiverEventKind.MirrorStop:
                CancelFirstFrameTimeout();
                _d.Viewer.Close();
                if (s is "mirroring" or "connecting" or "pin")
                {
                    _s.Note = _firstFrameShown ? "Your iPhone stopped mirroring." : "Mirroring ended before a picture arrived.";
                    SetScreen("waiting");
                }
                _firstFrameShown = false; _s.Fps = 0;
                break;
            case ReceiverEventKind.Lost:
                CancelFirstFrameTimeout();
                _d.Viewer.Close();
                _s.Pin = null; _s.Fps = 0; _firstFrameShown = false;
                if (s is "mirroring" or "connecting" or "pin" or "waiting") SetScreen("lost");
                break;
            case ReceiverEventKind.Recovered:
                if (s == "lost") { _s.Note = "The connection dropped. Waiting for your iPhone to reconnect."; SetScreen("waiting"); }
                break;
            case ReceiverEventKind.Stats:
                _s.Fps = ev.Fps;
                break;
            case ReceiverEventKind.Error:
                _d.Log($"receiver reported error code {ev.Code}");
                StopReceiverNow(from);
                SetScreen(ev.Code == -7 ? "err-ports" : "err-receiver");
                break;
        }
    }

    private void OnFirstFrame()
    {
        if (_s.Screen != "connecting" || _receiver is null) return;
        _firstFrameShown = true;
        CancelFirstFrameTimeout();
        _d.Viewer.Open();
        SetScreen("mirroring");
        _d.Log("first picture shown");
    }

    private void ArmFirstFrameTimeout(IReceiver from)
    {
        CancelFirstFrameTimeout();
        var cts = new CancellationTokenSource();
        _frameTimeout = cts;
        _ = Task.Run(async () =>
        {
            try { await _d.Clock.Delay(_d.FirstFrameTimeout, cts.Token); }
            catch (OperationCanceledException) { return; }
            Post(() =>
            {
                if (!_firstFrameShown && ReferenceEquals(from, _receiver) && _s.Screen == "connecting") StreamFailed(from, "no readable picture arrived");
                return Task.CompletedTask;
            });
        });
    }

    private void CancelFirstFrameTimeout()
    {
        _frameTimeout?.Cancel();
        _frameTimeout = null;
    }

    private void StreamFailed(IReceiver from, string why)
    {
        if (!ReferenceEquals(from, _receiver)) return;
        _d.Log($"stream failed: {why}");
        StopReceiverNow(from);
        _s.Pin = null;
        SetScreen("err-stream");
    }

    private void OnReceiverExited(IReceiver from, int code)
    {
        if (!ReferenceEquals(from, _receiver)) return;
        _receiver = null;
        CancelFirstFrameTimeout();
        lock (_decoderLock) DisposeDecoderLocked();
        _d.Viewer.Close();
        from.Dispose();
        if (_stopRequested) return;
        _d.Log($"receiver ended unexpectedly (exit code {code})");
        _s.Pin = null;
        if (_s.Screen is "starting" or "waiting" or "pin" or "connecting" or "mirroring" or "lost") SetScreen("err-receiver");
    }

    /// <summary>Ends the receiver now, from inside the queue.</summary>
    private void StopReceiverNow(IReceiver r)
    {
        _stopRequested = true;
        if (ReferenceEquals(r, _receiver)) _receiver = null;
        CancelFirstFrameTimeout();
        lock (_decoderLock) DisposeDecoderLocked();
        _d.Viewer.Close();
        try { r.Stop(); } catch (Exception ex) { _d.Log($"stopping the receiver: {ex.Message}"); }
        r.Dispose();
    }

    private async Task StopAll()
    {
        CancelSettle();
        IReceiver? r = _receiver;
        if (r is not null) await Task.Run(() => StopReceiverNow(r));
        _s.Pin = null; _s.Note = null; _s.Fps = 0;
        SetScreen("landing");
    }

    private async Task RestartIfRunning(string why)
    {
        IReceiver? r = _receiver;
        if (r is null) return;
        _d.Log($"restarting the receiver because {why}");
        await Task.Run(() => StopReceiverNow(r));
        await StartWhenNetworkSettles();
    }

    /// <summary>
    /// Starts at once if Windows already knows the network. Otherwise shows "Getting ready" and looks again every
    /// second, for up to <see cref="SettleSeconds"/>, then lets Start report whatever is true by then. The waiting
    /// happens off the queue, so Stop keeps working.
    /// </summary>
    private async Task StartWhenNetworkSettles()
    {
        CancelSettle();
        bool anyCategory = _s.NetworkSkipped;                 // "Try anyway" was chosen: any connection will do
        bool Settled() => SafeProbe(() => _d.Probe.PrimaryNetwork(), null) is { } n
            && (anyCategory || n.Category is NetworkCategory.Private or NetworkCategory.Domain);

        if (Settled()) { await Start(); return; }

        var cts = new CancellationTokenSource();
        _settle = cts;
        SetScreen("preparing");
        _s.Pin = null; _s.Fps = 0;
        _s.Note = "Waiting for Windows to recognise your network\u2026";
        _d.Log("waiting for Windows to recognise the network");
        _ = Task.Run(async () =>
        {
            try
            {
                for (int i = 0; i < SettleSeconds; i++)
                {
                    await _d.Clock.Delay(TimeSpan.FromSeconds(1), cts.Token);
                    if (Settled()) break;
                }
            }
            catch (OperationCanceledException) { return; }
            Post(async () => { if (ReferenceEquals(_settle, cts)) await Start(); });
        });
    }

    private void CancelSettle()
    {
        _settle?.Cancel();
        _settle = null;
    }

    private async Task OnNetworkChanged()
    {
        if (_receiver is null) return;
        if (_s.Screen is "mirroring" or "connecting") return;       // a real drop is reported by the receiver itself
        await RestartIfRunning("the network changed");
    }

    private void OnViewerClosedByUser()
    {
        Post(async () => { if (_receiver is not null || _s.Screen == "mirroring") { _d.Log("viewer closed by the person: disconnecting"); await StopAll(); } });
    }

    // ------------------------------------------------------------------ undo

    private void RefreshChangeList()
    {
        AppSettings st = _d.Settings.Load();
        var list = new List<ChangeView>();
        foreach (ChangeRecord c in st.Changes)
        {
            if (c.Kind == "network-category")
                list.Add(new ChangeView { Id = c.Id, Title = "Wi-Fi network type", Detail = $"Changed from {c.From} to {c.To}{(string.IsNullOrEmpty(c.NetworkName) ? "" : " for “" + c.NetworkName + "”")}", Button = "Restore " + c.From });
            else if (c.Kind == "firewall-rule")
                list.Add(new ChangeView { Id = c.Id, Title = "Firewall rule", Detail = "Air Mirror receiver · Private networks, local network only", Button = "Remove rule" });
        }
        _s.Changes = list;
    }

    private async Task Undo(string? id)
    {
        ChangeRecord? rec = _d.Settings.Load().Changes.FirstOrDefault(c => c.Id == id);
        if (rec is null) return;
        _s.Busy = "Waiting for Windows approval…";
        Publish();
        ActionOutcome r;
        if (rec.Kind == "network-category") r = await _d.Privileged.SetNetworkCategory(rec.NetworkId, rec.From);
        else r = await _d.Privileged.RemoveFirewallRule();
        _s.Busy = null;
        if (r == ActionOutcome.Declined) { _s.Error = "You declined the Windows prompt, so nothing was changed."; return; }
        if (r != ActionOutcome.Done)
        {
            _s.Error = rec.Kind == "network-category" ? "That network isn't connected right now. Connect to it, then try again." : "Windows did not remove the rule.";
            return;
        }
        _d.Settings.Update(s => s.Changes.RemoveAll(c => c.Id == id));
        _d.Log($"undid {rec.Kind}");
        RefreshNetwork();
    }

    // ------------------------------------------------------------------ diagnostics

    /// <summary>
    /// A plain-text report for troubleshooting. It holds versions and check results only: no PIN, no device name,
    /// no network name, no addresses.
    /// </summary>
    public Task<string> BuildDiagnosticsAsync()
    {
        // Runs on the controller's own queue, so it never reads state while a command is changing it.
        var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            try { tcs.TrySetResult(BuildDiagnostics()); }
            catch (Exception ex) { tcs.TrySetException(ex); }
        });
        return tcs.Task;
    }

    public string BuildDiagnostics()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{_d.AppName} {_d.AppVersion} diagnostics");
        sb.AppendLine($"Created: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
        sb.AppendLine($"Windows: {RuntimeInformation.OSDescription}");
        sb.AppendLine($".NET: {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"Screen: {_s.Screen}");
        sb.AppendLine($"Network category: {_s.Network.Category}; firewall rule: {_s.Firewall}");
        RefreshChecks();
        foreach (CheckView c in _s.Checks) sb.AppendLine($"Check - {c.Title}: {(c.Ok ? "ok" : "NOT ok")} ({c.Detail})");
        sb.AppendLine();
        sb.AppendLine("Recent log (no PINs, device names or addresses are written to it):");
        sb.AppendLine(LogTail?.Invoke() ?? "(no log)");
        return sb.ToString();
    }

    public void Dispose()
    {
        _queue.Writer.TryComplete();
        _lifetime.Cancel();
        CancelSettle();
        CancelFirstFrameTimeout();
        IReceiver? r = _receiver;
        _receiver = null;
        _stopRequested = true;
        if (r is not null) { try { r.Stop(); } catch (Exception) { } r.Dispose(); }
        lock (_decoderLock) DisposeDecoderLocked();
        try { _d.Viewer.Close(); } catch (Exception) { }
        try { _loop.Wait(2000); } catch (Exception) { }
    }
}
