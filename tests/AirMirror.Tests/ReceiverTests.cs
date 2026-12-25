using System.Text;
using AirMirror.Core.Receiver;

namespace AirMirror.Tests;

public class ReceiverProtocolTests
{
    private static byte[] Frame(byte type, byte[] payload)
    {
        var b = new byte[5 + payload.Length];
        b[0] = type;
        BitConverter.GetBytes(payload.Length).CopyTo(b, 1);     // little endian on every supported machine
        payload.CopyTo(b, 5);
        return b;
    }
    private static byte[] Event(string json) => Frame(ReceiverProtocol.TypeEvent, Encoding.UTF8.GetBytes(json));

    private static (List<byte[]> video, List<ReceiverEvent> events, bool clean) Read(Stream s)
    {
        var v = new List<byte[]>(); var e = new List<ReceiverEvent>();
        bool clean = ReceiverProtocol.ReadAll(s, (buf, len) => v.Add(buf.AsSpan(0, len).ToArray()), e.Add);
        return (v, e, clean);
    }

    /// <summary>Hands the bytes over one at a time, like the worst pipe.</summary>
    private sealed class Trickle(byte[] data) : Stream
    {
        private int _pos;
        public override int Read(byte[] buffer, int offset, int count) { if (_pos >= data.Length || count == 0) return 0; buffer[offset] = data[_pos++]; return 1; }
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => _pos; set => throw new NotSupportedException(); }
        public override void Flush() { } public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }

    [Fact]
    public void Video_and_events_come_out_in_order_with_their_contents()
    {
        var au = new byte[] { 0, 0, 0, 1, 0x65, 1, 2, 3 };
        var all = Event("{\"e\":\"started\",\"port\":7000}").Concat(Frame(ReceiverProtocol.TypeVideo, au)).Concat(Event("{\"e\":\"mirror-stop\"}")).ToArray();
        var (v, e, clean) = Read(new MemoryStream(all));
        Assert.True(clean);
        Assert.Equal(new[] { au }, v);
        Assert.Equal(new[] { ReceiverEventKind.Started, ReceiverEventKind.MirrorStop }, e.Select(x => x.Kind));
        Assert.Equal(7000, e[0].Port);
    }

    [Fact]
    public void Reading_one_byte_at_a_time_gives_the_same_result()
    {
        var au = Enumerable.Range(0, 3000).Select(i => (byte)i).ToArray();
        var all = Event("{\"e\":\"paired\"}").Concat(Frame(ReceiverProtocol.TypeVideo, au)).ToArray();
        var (v, e, clean) = Read(new Trickle(all));
        Assert.True(clean);
        Assert.Equal(au, Assert.Single(v));
        Assert.Equal(ReceiverEventKind.Paired, Assert.Single(e).Kind);
    }

    [Fact]
    public void A_frame_bigger_than_the_read_buffer_is_handled()
    {
        var big = new byte[600_000]; new Random(1).NextBytes(big);
        var (v, _, clean) = Read(new MemoryStream(Frame(ReceiverProtocol.TypeVideo, big)));
        Assert.True(clean);
        Assert.Equal(big, Assert.Single(v));
    }

    [Fact]
    public void A_stream_cut_off_mid_frame_ends_cleanly_without_delivering_the_partial_frame()
    {
        var f = Frame(ReceiverProtocol.TypeVideo, new byte[100]);
        var (v, _, clean) = Read(new MemoryStream(f[..60]));
        Assert.True(clean);
        Assert.Empty(v);
    }

    [Theory]
    [InlineData(0)]            // not a known frame type
    [InlineData(3)]
    [InlineData(255)]
    public void An_unknown_frame_type_marks_the_stream_corrupt(byte type)
    {
        var (_, _, clean) = Read(new MemoryStream(Frame(type, new byte[4])));
        Assert.False(clean);
    }

    [Fact]
    public void An_absurd_length_marks_the_stream_corrupt_instead_of_allocating_it()
    {
        var hdr = new byte[] { ReceiverProtocol.TypeVideo, 0xFF, 0xFF, 0xFF, 0x7F };
        Assert.False(Read(new MemoryStream(hdr)).clean);
        var neg = new byte[] { ReceiverProtocol.TypeVideo, 0xFF, 0xFF, 0xFF, 0xFF };
        Assert.False(Read(new MemoryStream(neg)).clean);
    }

    [Fact]
    public void Text_printed_by_mistake_is_recognised_as_corruption()
    {
        Assert.False(Read(new MemoryStream(Encoding.ASCII.GetBytes("airmirror-receiver 0.1.0\n"))).clean);
    }

    [Theory]
    [InlineData("{\"e\":\"announced\"}", ReceiverEventKind.Announced)]
    [InlineData("{\"e\":\"client\",\"model\":\"iPhone12,1\"}", ReceiverEventKind.Client)]
    [InlineData("{\"e\":\"pair-failed\"}", ReceiverEventKind.PairFailed)]
    [InlineData("{\"e\":\"video\",\"codec\":\"h264\",\"w\":500,\"h\":1080}", ReceiverEventKind.Video)]
    [InlineData("{\"e\":\"mirror-start\"}", ReceiverEventKind.MirrorStart)]
    [InlineData("{\"e\":\"lost\",\"reason\":2}", ReceiverEventKind.Lost)]
    [InlineData("{\"e\":\"recovered\"}", ReceiverEventKind.Recovered)]
    [InlineData("{\"e\":\"stats\",\"fps\":28.5}", ReceiverEventKind.Stats)]
    [InlineData("{\"e\":\"error\",\"code\":-7}", ReceiverEventKind.Error)]
    [InlineData("{\"e\":\"stopping\"}", ReceiverEventKind.Stopping)]
    [InlineData("{\"e\":\"something-new\"}", ReceiverEventKind.Unknown)]
    [InlineData("{\"nope\":1}", ReceiverEventKind.Unknown)]
    [InlineData("not json at all", ReceiverEventKind.Unknown)]
    [InlineData("", ReceiverEventKind.Unknown)]
    public void Every_event_kind_is_understood_and_unknown_ones_are_harmless(string json, ReceiverEventKind kind)
    {
        Assert.Equal(kind, ReceiverProtocol.ParseEvent(Encoding.UTF8.GetBytes(json)).Kind);
    }

    [Fact]
    public void Event_fields_are_carried_across()
    {
        Assert.Equal(("iPhone12,1", 0), (ReceiverProtocol.ParseEvent("{\"e\":\"client\",\"model\":\"iPhone12,1\"}"u8).Model, 0));
        var vid = ReceiverProtocol.ParseEvent("{\"e\":\"video\",\"w\":500,\"h\":1080}"u8);
        Assert.Equal((500, 1080), (vid.Width, vid.Height));
        Assert.Equal(-7, ReceiverProtocol.ParseEvent("{\"e\":\"error\",\"code\":-7}"u8).Code);
        Assert.Equal(28.5, ReceiverProtocol.ParseEvent("{\"e\":\"stats\",\"fps\":28.5}"u8).Fps);
        Assert.Equal("4821", ReceiverProtocol.ParseEvent("{\"e\":\"pin\",\"pin\":\"4821\"}"u8).Pin);
    }

    [Fact]
    public void A_wrongly_typed_field_does_not_throw()
    {
        var e = ReceiverProtocol.ParseEvent("{\"e\":\"stats\",\"fps\":\"fast\"}"u8);
        Assert.Equal(ReceiverEventKind.Stats, e.Kind);
        Assert.Equal(0, e.Fps);
    }

    [Fact]
    public void The_PIN_is_hidden_when_an_event_is_printed()
    {
        var e = new ReceiverEvent(ReceiverEventKind.Pin, Pin: "4821");
        Assert.DoesNotContain("4821", e.ToString());
        Assert.DoesNotContain("4821", $"{e}");
    }
}

public class ReceiverProcessTests
{
    private static string? FindReceiver()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            string p = Path.Combine(d.FullName, "src", "receiver", "out", "airmirror-receiver.exe");
            if (File.Exists(p)) return p;
        }
        return null;
    }

    private sealed class FactIfReceiverBuilt : FactAttribute
    {
        public FactIfReceiverBuilt() { if (FindReceiver() is null) Skip = "the receiver has not been built (run src\\receiver\\build.ps1)"; }
    }

    private static (int exits, int code, List<string> log, int events) RunOnce(params string[] args)
    {
        var log = new List<string>();
        int exits = 0, code = int.MinValue, events = 0;
        using var done = new ManualResetEventSlim();
        using var r = new ReceiverProcess(FindReceiver()!, "Test name", null, m => { lock (log) log.Add(m); }, args);
        r.Event += _ => Interlocked.Increment(ref events);
        r.Exited += c => { Interlocked.Increment(ref exits); code = c; done.Set(); };
        r.Start();
        Assert.True(done.Wait(TimeSpan.FromSeconds(15)), "the receiver process neither finished nor reported it had");
        Thread.Sleep(200);            // let a duplicate report show up if there were going to be one
        r.Stop(); r.Stop();           // stopping an already-finished process, twice, must be harmless
        return (exits, code, log, events);
    }

    [FactIfReceiverBuilt]
    public void The_receiver_program_starts_with_all_its_DLLs_and_reports_its_exit_exactly_once()
    {
        // --version prints and leaves before opening anything, so no port is used and Windows' firewall is not involved.
        var (exits, code, log, events) = RunOnce("--version");
        Assert.Equal(1, exits);
        Assert.Equal(0, code);
        Assert.Equal(0, events);
        lock (log) Assert.Contains(log, l => l.StartsWith("receiver: airmirror-receiver "));
    }

    [FactIfReceiverBuilt]
    public void A_receiver_that_refuses_its_arguments_reports_its_failure_code()
    {
        var (exits, code, _, _) = RunOnce("--no-such-option");
        Assert.Equal(1, exits);
        Assert.Equal(2, code);
    }
}
