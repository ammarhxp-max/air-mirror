using AirMirror.Core.Receiver;
using AirMirror.Core.Session;
using AirMirror.Core.Settings;
using AirMirror.Core.Video;
using AirMirror.Platform;

namespace AirMirror.Tests;

// ---------------------------------------------------------------- stand-ins (clearly not the real things)

internal sealed class FakeProbe : ISystemProbe
{
    public NetworkInfo? Net = new(Guid.NewGuid(), "Test network", NetworkCategory.Public, new[] { Guid.NewGuid() });
    public FirewallVerdict Fw = FirewallVerdict.NoRule;
    public List<string> Busy = new();
    public List<string> Missing = new();
    public bool Decoder = true;
    public NetworkInfo? PrimaryNetwork() => Net;
    public FirewallVerdict Firewall() => Fw;
    public IReadOnlyList<string> BusyPorts() => Busy;
    public IReadOnlyList<string> MissingFiles() => Missing;
    public bool DecoderAvailable() => Decoder;
    public void SetCategory(NetworkCategory c) => Net = Net! with { Category = c };
}

internal sealed class FakePrivileged(FakeProbe probe) : IPrivilegedActions
{
    public ActionOutcome Next = ActionOutcome.Done;
    public List<string> Calls = new();
    public Task<ActionOutcome> SetNetworkCategory(Guid id, NetworkCategory c)
    {
        Calls.Add($"category:{c}");
        if (Next == ActionOutcome.Done) probe.SetCategory(c);
        return Task.FromResult(Next);
    }
    public Task<ActionOutcome> AddFirewallRule() { Calls.Add("addrule"); if (Next == ActionOutcome.Done) probe.Fw = FirewallVerdict.Allowed; return Task.FromResult(Next); }
    public Task<ActionOutcome> RemoveFirewallRule() { Calls.Add("removerule"); if (Next == ActionOutcome.Done) probe.Fw = FirewallVerdict.NoRule; return Task.FromResult(Next); }
}

internal sealed class FakeReceiver : IReceiver
{
    public event Action<ReceiverEvent>? Event;
    public event Action<byte[], int>? Video;
    public event Action<int>? Exited;
    public bool Started, Stopped, Disposed;
    public void Start() => Started = true;
    public void Stop() { Stopped = true; }
    public void Dispose() { Disposed = true; }
    // The test plays the part of the receiver's reader thread.
    public void Emit(ReceiverEvent e) => Event?.Invoke(e);
    public void Push(params byte[] data) => Video?.Invoke(data, data.Length);
    public void Exit(int code) => Exited?.Invoke(code);
}

internal sealed class FakeDecoder : IVideoDecoder
{
    public event FrameHandler? Frame;
    public int Fed;
    public bool Disposed, Throw;
    public bool ProducePictures = true;
    public void Decode(ReadOnlySpan<byte> au)
    {
        Fed++;
        if (Throw) throw new VideoDecodeException("test decoder failure");
        if (ProducePictures) Frame?.Invoke(new byte[16], 2, 2);
    }
    public void Dispose() => Disposed = true;
}

internal sealed class FakeViewer : IFrameSink
{
    public int Presented, Opened, Closed;
    public event Action? ClosedByUser;
    public void Present(ReadOnlySpan<byte> bgra, int width, int height) => Presented++;
    public void Open() => Opened++;
    public void Close() => Closed++;
    public void UserCloses() => ClosedByUser?.Invoke();
}

internal sealed class ManualClock : IClock
{
    private readonly List<TaskCompletionSource> _waiting = new();
    public Task Delay(TimeSpan time, CancellationToken ct)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ct.Register(() => tcs.TrySetCanceled());
        lock (_waiting) _waiting.Add(tcs);
        return tcs.Task;
    }
    public void ElapseAll() { lock (_waiting) { foreach (var t in _waiting) t.TrySetResult(); _waiting.Clear(); } }
}

internal sealed class Rig : IDisposable
{
    public readonly FakeProbe Probe = new();
    public readonly FakePrivileged Priv;
    public readonly FakeViewer Viewer = new();
    public readonly ManualClock Clock = new();
    public readonly List<FakeReceiver> Receivers = new();
    public readonly List<FakeDecoder> Decoders = new();
    public readonly List<string> Log = new();
    public readonly string Folder = Path.Combine(Path.GetTempPath(), "airmirror-test-" + Guid.NewGuid().ToString("N"));
    public readonly SessionController C;
    public const string TestPin = "4821";

    public Rig(bool onboarded = false)
    {
        Directory.CreateDirectory(Folder);
        var store = new SettingsStore(Folder);
        if (onboarded) store.Update(s => s.Onboarded = true);
        Priv = new FakePrivileged(Probe);
        C = new SessionController(new SessionDependencies
        {
            Probe = Probe,
            Privileged = Priv,
            ReceiverFactory = () => { var r = new FakeReceiver(); lock (Receivers) Receivers.Add(r); return r; },
            DecoderFactory = () => { var d = new FakeDecoder(); lock (Decoders) Decoders.Add(d); return d; },
            Viewer = Viewer,
            Settings = store,
            Log = m => { lock (Log) Log.Add(m); },
            Clock = Clock,
            FirstFrameTimeout = TimeSpan.FromSeconds(12),
        });
    }

    public FakeReceiver Receiver => Receivers[^1];
    public FakeDecoder Decoder => Decoders[^1];
    public string Screen => C.State.Screen;

    public async Task Do(string cmd, string? arg = null) { C.Send(new UiCommand { Name = cmd, Arg = arg }); await C.WaitIdleAsync(); }
    public async Task Idle() => await C.WaitIdleAsync();
    public async Task Ev(ReceiverEvent e) { Receiver.Emit(e); await C.WaitIdleAsync(); }
    public async Task ReadyToStart() { Probe.SetCategory(NetworkCategory.Private); Probe.Fw = FirewallVerdict.Allowed; await Idle(); }

    public async Task RunToWaiting()
    {
        await ReadyToStart();
        await Do("start");
        await Ev(new ReceiverEvent(ReceiverEventKind.Started, Port: 7000));
        await Ev(new ReceiverEvent(ReceiverEventKind.Announced));
    }

    public async Task RunToMirroring()
    {
        await RunToWaiting();
        await Ev(new ReceiverEvent(ReceiverEventKind.Client, Model: "iPhone12,1"));
        await Ev(new ReceiverEvent(ReceiverEventKind.Pin, Pin: TestPin));
        await Ev(new ReceiverEvent(ReceiverEventKind.Paired));
        await Ev(new ReceiverEvent(ReceiverEventKind.MirrorStart));
        Receiver.Push(0, 0, 0, 1, 0x65);
        await Idle();
    }

    /// <summary>Lets the pretend clock run until the "Getting ready" screen is left.</summary>
    public async Task LetTimePass()
    {
        for (int i = 0; i < 200 && Screen == "preparing"; i++) { Clock.ElapseAll(); await Task.Delay(10); await Idle(); }
    }

    public void Dispose()
    {
        C.Dispose();
        try { Directory.Delete(Folder, true); } catch (IOException) { }
    }
}

public class SessionControllerTests
{
    // ---------------------------------------------------------------- onboarding

    [Fact]
    public async Task Fresh_install_shows_landing_and_is_not_onboarded()
    {
        using var r = new Rig();
        await r.Idle();
        Assert.Equal("landing", r.Screen);
        Assert.False(r.C.State.Onboarded);
    }

    [Fact]
    public async Task Public_network_blocks_continue_until_switched_with_approval()
    {
        using var r = new Rig();
        await r.Do("getStarted");
        Assert.Equal("net", r.Screen);
        Assert.Equal("public", r.C.State.Network.Category);

        await r.Do("continue");
        Assert.Equal("net", r.Screen);                       // still blocked
        Assert.NotNull(r.C.State.Error);

        r.Priv.Next = ActionOutcome.Declined;
        await r.Do("switchPrivate");
        Assert.Equal("public", r.C.State.Network.Category);  // declined: nothing changed
        Assert.Contains("declined", r.C.State.Error);
        Assert.Empty(new SettingsStore(r.Folder).Load().Changes);

        r.Priv.Next = ActionOutcome.Done;
        await r.Do("switchPrivate");
        Assert.Equal("private", r.C.State.Network.Category);
        Assert.Single(new SettingsStore(r.Folder).Load().Changes);   // recorded so it can be undone

        await r.Do("continue");
        Assert.Equal("fw", r.Screen);
    }

    [Fact]
    public async Task Skipping_the_private_step_is_allowed_but_stays_visible_in_the_checks()
    {
        using var r = new Rig();
        await r.Do("getStarted");
        await r.Do("skipPrivate");
        Assert.Equal("fw", r.Screen);
        Assert.Empty(r.Priv.Calls);
        r.Probe.Fw = FirewallVerdict.Allowed;
        await r.Do("continue"); await r.Do("continue");
        Assert.Equal("verify", r.Screen);
        CheckView net = r.C.State.Checks.Single(c => c.Id == "network");
        Assert.True(net.Ok);
        Assert.Contains("may not be able to connect", net.Detail);
    }

    [Fact]
    public async Task Full_setup_ends_on_landing_with_Start_available_and_remembers_it()
    {
        using var r = new Rig();
        await r.Do("getStarted");
        await r.Do("switchPrivate"); await r.Do("continue");
        await r.Do("addRule"); await r.Do("continue");
        await r.Do("continue");
        Assert.Equal("verify", r.Screen);
        Assert.True(r.C.State.ChecksOk);
        await r.Do("finish");
        Assert.Equal("landing", r.Screen);
        Assert.True(r.C.State.Onboarded);
        Assert.True(new SettingsStore(r.Folder).Load().Onboarded);
    }

    [Fact]
    public async Task Finish_is_refused_when_a_check_fails()
    {
        using var r = new Rig();
        r.Probe.Decoder = false;
        await r.ReadyToStart();
        await r.Do("getStarted"); await r.Do("continue"); await r.Do("continue"); await r.Do("continue");
        Assert.Equal("verify", r.Screen);
        Assert.False(r.C.State.ChecksOk);
        await r.Do("finish");
        Assert.Equal("verify", r.Screen);
        Assert.False(new SettingsStore(r.Folder).Load().Onboarded);
    }

    // ---------------------------------------------------------------- Start refuses to run when something is wrong

    [Theory]
    [InlineData("public", "err-public")]
    [InlineData("domain", "err-domain")]
    public async Task Start_stops_on_the_wrong_network_type_and_never_starts_the_receiver(string category, string expected)
    {
        using var r = new Rig(onboarded: true);
        r.Probe.SetCategory(category == "domain" ? NetworkCategory.Domain : NetworkCategory.Public);
        r.Probe.Fw = FirewallVerdict.Allowed;
        await r.Do("start");
        Assert.Equal(expected, r.Screen);
        Assert.Empty(r.Receivers);
    }

    [Fact]
    public async Task Start_reports_no_network()
    {
        using var r = new Rig(onboarded: true);
        r.Probe.Net = null;
        await r.Do("start");
        Assert.Equal("err-network", r.Screen);
        Assert.Empty(r.Receivers);
    }

    [Theory]
    [InlineData(FirewallVerdict.NoRule)]
    [InlineData(FirewallVerdict.Blocked)]
    public async Task Start_stops_when_the_firewall_rule_is_missing_or_overridden_by_a_block(FirewallVerdict v)
    {
        using var r = new Rig(onboarded: true);
        r.Probe.SetCategory(NetworkCategory.Private);
        r.Probe.Fw = v;
        await r.Do("start");
        Assert.Equal("err-firewall", r.Screen);
        Assert.Equal(v == FirewallVerdict.Blocked ? "blocked" : "none", r.C.State.Firewall);
        Assert.Empty(r.Receivers);
    }

    [Fact]
    public async Task Start_stops_when_ports_are_taken_and_names_them()
    {
        using var r = new Rig(onboarded: true);
        await r.ReadyToStart();
        r.Probe.Busy = new List<string> { "TCP 7000" };
        await r.Do("start");
        Assert.Equal("err-ports", r.Screen);
        Assert.Equal(new[] { "TCP 7000" }, r.C.State.BusyPorts);
    }

    [Fact]
    public async Task Start_stops_when_files_or_the_decoder_are_missing()
    {
        using var r = new Rig(onboarded: true);
        await r.ReadyToStart();
        r.Probe.Missing = new List<string> { "airmirror-receiver.exe" };
        await r.Do("start");
        Assert.Equal("err-missing", r.Screen);
        Assert.Contains("airmirror-receiver.exe", r.C.State.Missing);

        r.Probe.Missing = new List<string>(); r.Probe.Decoder = false;
        await r.Do("start");
        Assert.Equal("err-missing", r.Screen);
    }

    [Fact]
    public async Task Public_error_can_be_fixed_in_place_and_then_starts()
    {
        using var r = new Rig(onboarded: true);
        r.Probe.Fw = FirewallVerdict.Allowed;
        await r.Do("start");
        Assert.Equal("err-public", r.Screen);
        await r.Do("fixPublic");
        Assert.Equal("starting", r.Screen);
        Assert.Single(r.Receivers);
    }

    // ---------------------------------------------------------------- the live states follow real events only

    [Fact]
    public async Task Each_running_screen_appears_only_when_its_signal_arrives()
    {
        using var r = new Rig(onboarded: true);
        await r.ReadyToStart();
        await r.Do("start");
        Assert.Equal("starting", r.Screen);
        Assert.True(r.Receiver.Started);

        await r.Ev(new ReceiverEvent(ReceiverEventKind.Started, Port: 7000));
        Assert.Equal("starting", r.Screen);                   // started is not yet visible on the network

        await r.Ev(new ReceiverEvent(ReceiverEventKind.Announced));
        Assert.Equal("waiting", r.Screen);

        await r.Ev(new ReceiverEvent(ReceiverEventKind.Pin, Pin: Rig.TestPin));
        Assert.Equal("pin", r.Screen);
        Assert.Equal(Rig.TestPin, r.C.State.Pin);

        await r.Ev(new ReceiverEvent(ReceiverEventKind.Paired));
        Assert.Equal("connecting", r.Screen);
        Assert.Null(r.C.State.Pin);                           // the PIN is dropped as soon as it has been used

        await r.Ev(new ReceiverEvent(ReceiverEventKind.MirrorStart));
        Assert.Equal("connecting", r.Screen);                 // mirroring has begun, but no picture yet
        Assert.Equal(0, r.Viewer.Opened);

        r.Receiver.Push(0, 0, 0, 1, 0x65);
        await r.Idle();
        Assert.Equal("mirroring", r.Screen);                  // only a decoded picture earns this screen
        Assert.Equal(1, r.Viewer.Opened);
        Assert.True(r.Viewer.Presented > 0);
    }

    [Fact]
    public async Task Wrong_pin_goes_back_to_waiting_with_an_explanation()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToWaiting();
        await r.Ev(new ReceiverEvent(ReceiverEventKind.Pin, Pin: Rig.TestPin));
        await r.Ev(new ReceiverEvent(ReceiverEventKind.PairFailed));
        Assert.Equal("waiting", r.Screen);
        Assert.Contains("PIN didn't match", r.C.State.Note);
        Assert.Null(r.C.State.Pin);
        Assert.Empty(r.Decoders);                             // nothing was decoded for a failed pairing
    }

    [Fact]
    public async Task Video_before_mirroring_starts_is_ignored()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToWaiting();
        r.Receiver.Push(1, 2, 3);
        await r.Idle();
        Assert.Empty(r.Decoders);
        Assert.Equal("waiting", r.Screen);
    }

    [Fact]
    public async Task Lost_connection_shows_lost_then_returns_to_waiting_when_the_receiver_recovers()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToMirroring();
        Assert.Equal("mirroring", r.Screen);

        await r.Ev(new ReceiverEvent(ReceiverEventKind.Lost, Code: 1));
        Assert.Equal("lost", r.Screen);
        Assert.True(r.Decoder.Disposed);
        Assert.True(r.Viewer.Closed > 0);

        await r.Ev(new ReceiverEvent(ReceiverEventKind.Recovered));
        Assert.Equal("waiting", r.Screen);
        Assert.Contains("reconnect", r.C.State.Note);
    }

    [Fact]
    public async Task The_iPhone_stopping_mirroring_returns_to_waiting_with_a_note()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToMirroring();
        await r.Ev(new ReceiverEvent(ReceiverEventKind.MirrorStop));
        Assert.Equal("waiting", r.Screen);
        Assert.Equal("Your iPhone stopped mirroring.", r.C.State.Note);
        Assert.True(r.Viewer.Closed > 0);
    }

    [Fact]
    public async Task A_second_connection_gets_a_fresh_decoder_so_it_starts_on_its_own_keyframe()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToMirroring();
        await r.Ev(new ReceiverEvent(ReceiverEventKind.MirrorStop));
        await r.Ev(new ReceiverEvent(ReceiverEventKind.MirrorStart));
        Assert.Equal(2, r.Decoders.Count);
        Assert.True(r.Decoders[0].Disposed);
        Assert.False(r.Decoders[1].Disposed);
    }

    [Fact]
    public async Task No_readable_picture_within_the_timeout_is_reported_as_a_stream_problem_not_silently_waited_on()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToWaiting();
        await r.Ev(new ReceiverEvent(ReceiverEventKind.Paired));
        await r.Ev(new ReceiverEvent(ReceiverEventKind.MirrorStart));
        r.Decoder.ProducePictures = false;
        r.Receiver.Push(1, 2, 3);
        await r.Idle();
        Assert.Equal("connecting", r.Screen);
        r.Clock.ElapseAll();
        await Task.Delay(100);
        await r.Idle();
        Assert.Equal("err-stream", r.Screen);
        Assert.True(r.Receivers[0].Stopped);
    }

    [Fact]
    public async Task A_decoder_failure_is_reported_as_a_stream_problem()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToWaiting();
        await r.Ev(new ReceiverEvent(ReceiverEventKind.MirrorStart));
        r.Decoder.Throw = true;
        r.Receiver.Push(9, 9, 9);
        await r.Idle();
        Assert.Equal("err-stream", r.Screen);
        Assert.True(r.Receiver.Stopped);
    }

    [Fact]
    public async Task Receiver_dying_by_itself_is_an_error_but_a_requested_stop_is_not()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToWaiting();
        r.Receiver.Exit(1);
        await r.Idle();
        Assert.Equal("err-receiver", r.Screen);

        using var q = new Rig(onboarded: true);
        await q.RunToWaiting();
        await q.Do("stop");
        q.Receiver.Exit(0);
        await q.Idle();
        Assert.Equal("landing", q.Screen);
        Assert.True(q.Receiver.Stopped);
        Assert.True(q.Receiver.Disposed);
    }

    [Fact]
    public async Task Receiver_error_code_for_a_busy_port_maps_to_the_ports_screen()
    {
        using var r = new Rig(onboarded: true);
        await r.ReadyToStart();
        await r.Do("start");
        await r.Ev(new ReceiverEvent(ReceiverEventKind.Error, Code: -7));
        Assert.Equal("err-ports", r.Screen);
        Assert.True(r.Receiver.Stopped);
    }

    [Fact]
    public async Task Disconnect_stops_everything_and_closes_the_viewer()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToMirroring();
        await r.Do("stop");
        Assert.Equal("landing", r.Screen);
        Assert.True(r.Receiver.Stopped);
        Assert.True(r.Decoder.Disposed);
        Assert.True(r.Viewer.Closed > 0);
    }

    [Fact]
    public async Task Closing_the_viewer_window_disconnects()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToMirroring();
        r.Viewer.UserCloses();
        await r.Idle(); await r.Idle();
        Assert.Equal("landing", r.Screen);
        Assert.True(r.Receiver.Stopped);
    }

    // ---------------------------------------------------------------- sleep and network changes

    [Fact]
    public async Task Waking_from_sleep_restarts_the_receiver_and_rechecks_everything()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToWaiting();
        r.C.NotifySystemResumed();
        await r.Idle();
        Assert.True(r.Receivers[0].Stopped);
        Assert.Equal(2, r.Receivers.Count);
        Assert.Equal("starting", r.Screen);
    }

    // Windows lists a network as Public for a few seconds after waking, until it has recognised it.
    [Fact]
    public async Task Waking_while_Windows_has_not_yet_recognised_the_network_waits_instead_of_warning()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToWaiting();
        r.Probe.SetCategory(NetworkCategory.Public);
        r.C.NotifySystemResumed();
        await r.Idle();
        Assert.Equal("preparing", r.Screen);
        r.Probe.SetCategory(NetworkCategory.Private);
        await r.LetTimePass();
        Assert.Equal("starting", r.Screen);
        Assert.Equal(2, r.Receivers.Count);
    }

    [Fact]
    public async Task Pressing_Start_just_after_waking_also_waits_for_the_network()
    {
        using var r = new Rig(onboarded: true);
        await r.ReadyToStart();
        r.Probe.SetCategory(NetworkCategory.Public);
        r.C.NotifySystemResumed();
        await r.Do("start");
        Assert.Equal("preparing", r.Screen);
        r.Probe.SetCategory(NetworkCategory.Private);
        await r.LetTimePass();
        Assert.Equal("starting", r.Screen);
        Assert.Single(r.Receivers);
    }

    [Fact]
    public async Task Stop_while_waiting_for_the_network_cancels_the_restart()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToWaiting();
        r.Probe.SetCategory(NetworkCategory.Public);
        r.C.NotifySystemResumed();
        await r.Do("stop");
        r.Probe.SetCategory(NetworkCategory.Private);
        for (int i = 0; i < 5; i++) { r.Clock.ElapseAll(); await Task.Delay(10); await r.Idle(); }
        Assert.Equal("landing", r.Screen);
        Assert.Single(r.Receivers);
    }

    [Fact]
    public async Task Resume_while_stopped_does_nothing()
    {
        using var r = new Rig(onboarded: true);
        await r.Idle();
        r.C.NotifySystemResumed();
        await r.Idle();
        Assert.Empty(r.Receivers);
        Assert.Equal("landing", r.Screen);
    }

    [Fact]
    public async Task A_network_that_becomes_Public_while_waiting_leads_to_the_Public_screen()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToWaiting();
        r.Probe.SetCategory(NetworkCategory.Public);
        r.C.NotifyNetworkChanged();
        await r.Idle();
        Assert.Equal("preparing", r.Screen);
        await r.LetTimePass();
        Assert.Equal("err-public", r.Screen);
        Assert.True(r.Receivers[0].Stopped);
        Assert.Single(r.Receivers);
    }

    [Fact]
    public async Task A_network_change_during_mirroring_is_left_to_the_receiver_to_report()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToMirroring();
        r.C.NotifyNetworkChanged();
        await r.Idle();
        Assert.Equal("mirroring", r.Screen);
        Assert.False(r.Receiver.Stopped);
    }

    // ---------------------------------------------------------------- undo / reset

    [Fact]
    public async Task Undo_restores_the_network_and_forgets_the_record()
    {
        using var r = new Rig();
        await r.Do("getStarted"); await r.Do("switchPrivate"); await r.Do("continue"); await r.Do("addRule");
        Assert.Equal(2, r.C.State.Changes.Count);
        string netId = r.C.State.Changes.First(c => c.Title.Contains("network")).Id;

        r.Priv.Next = ActionOutcome.Declined;
        await r.Do("undo", netId);
        Assert.Equal("private", r.C.State.Network.Category);
        Assert.Equal(2, r.C.State.Changes.Count);             // declined: record kept

        r.Priv.Next = ActionOutcome.Done;
        await r.Do("undo", netId);
        Assert.Equal("public", r.C.State.Network.Category);
        Assert.Single(r.C.State.Changes);

        await r.Do("undo", r.C.State.Changes[0].Id);
        Assert.Empty(r.C.State.Changes);
        Assert.Equal("none", r.C.State.Firewall);
    }

    // ---------------------------------------------------------------- privacy

    [Fact]
    public async Task The_PIN_and_device_model_never_reach_the_log_or_diagnostics()
    {
        using var r = new Rig(onboarded: true);
        await r.RunToMirroring();
        string diag = r.C.BuildDiagnostics();
        string log = string.Join("\n", r.Log);
        Assert.DoesNotContain(Rig.TestPin, log);
        Assert.DoesNotContain(Rig.TestPin, diag);
        Assert.DoesNotContain("iPhone12", log);
        Assert.DoesNotContain("Test network", diag);          // the network's name stays out of diagnostics too
        Assert.Null(r.C.State.Pin);
        Assert.DoesNotContain(Rig.TestPin, r.C.CurrentJson);
    }

    [Fact]
    public async Task Unknown_commands_are_ignored()
    {
        using var r = new Rig();
        await r.Do("format-c-drive");
        Assert.Equal("landing", r.Screen);
        Assert.Empty(r.Priv.Calls);
        Assert.Empty(r.Receivers);
    }
}
