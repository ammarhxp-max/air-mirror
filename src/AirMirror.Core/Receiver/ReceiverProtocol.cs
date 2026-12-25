using System.Text.Json;

namespace AirMirror.Core.Receiver;

public enum ReceiverEventKind
{
    Unknown, Started, Announced, Client, Pin, Paired, PairFailed, Video, MirrorStart, MirrorStop,
    Lost, Recovered, Stats, Error, Stopping,
}

/// <summary>One thing the receiver program reported. Only the fields that kind carries are set.</summary>
public sealed record ReceiverEvent(
    ReceiverEventKind Kind,
    string? Pin = null,
    string? Model = null,
    int Width = 0,
    int Height = 0,
    int Code = 0,
    double Fps = 0,
    int Port = 0)
{
    /// <summary>Never print the PIN into a log.</summary>
    public override string ToString() => Kind == ReceiverEventKind.Pin ? "Pin(****)" : $"{Kind}";
}

/// <summary>
/// The receiver's stdout: binary frames of [type: 1 byte][length: 4 bytes little endian][payload].
/// Type 1 is one H.264 access unit, type 2 is one JSON event. See src/receiver/airmirror-receiver.c.
/// </summary>
public static class ReceiverProtocol
{
    public const byte TypeVideo = 1, TypeEvent = 2;
    public const int MaxPayload = 16 * 1024 * 1024;     // anything larger is a corrupt stream, not a frame

    /// <summary>Reads frames until the stream ends. Returns false if the stream was corrupt, true on a clean end.</summary>
    public static bool ReadAll(Stream s, Action<byte[], int> onVideo, Action<ReceiverEvent> onEvent)
    {
        var hdr = new byte[5];
        var buf = new byte[256 * 1024];
        while (true)
        {
            if (!ReadExactly(s, hdr, 5)) return true;
            byte type = hdr[0];
            int len = hdr[1] | (hdr[2] << 8) | (hdr[3] << 16) | (hdr[4] << 24);
            if (len < 0 || len > MaxPayload || (type != TypeVideo && type != TypeEvent)) return false;
            if (buf.Length < len) buf = new byte[Math.Max(len, buf.Length * 2)];
            if (!ReadExactly(s, buf, len)) return true;
            if (type == TypeVideo) onVideo(buf, len);
            else onEvent(ParseEvent(buf.AsSpan(0, len)));
        }
    }

    private static bool ReadExactly(Stream s, byte[] buf, int count)
    {
        int got = 0;
        while (got < count)
        {
            int n = s.Read(buf, got, count - got);
            if (n <= 0) return false;
            got += n;
        }
        return true;
    }

    public static ReceiverEvent ParseEvent(ReadOnlySpan<byte> json)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json.ToArray());
            JsonElement r = doc.RootElement;
            string name = r.TryGetProperty("e", out JsonElement e) ? e.GetString() ?? "" : "";
            string? Str(string k) => r.TryGetProperty(k, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            int Int(string k) => r.TryGetProperty(k, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
            double Dbl(string k) => r.TryGetProperty(k, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
            return name switch
            {
                "started" => new ReceiverEvent(ReceiverEventKind.Started, Port: Int("port")),
                "announced" => new ReceiverEvent(ReceiverEventKind.Announced),
                "client" => new ReceiverEvent(ReceiverEventKind.Client, Model: Str("model")),
                "pin" => new ReceiverEvent(ReceiverEventKind.Pin, Pin: Str("pin")),
                "paired" => new ReceiverEvent(ReceiverEventKind.Paired),
                "pair-failed" => new ReceiverEvent(ReceiverEventKind.PairFailed),
                "video" => new ReceiverEvent(ReceiverEventKind.Video, Width: Int("w"), Height: Int("h")),
                "mirror-start" => new ReceiverEvent(ReceiverEventKind.MirrorStart),
                "mirror-stop" => new ReceiverEvent(ReceiverEventKind.MirrorStop),
                "lost" => new ReceiverEvent(ReceiverEventKind.Lost, Code: Int("reason")),
                "recovered" => new ReceiverEvent(ReceiverEventKind.Recovered),
                "stats" => new ReceiverEvent(ReceiverEventKind.Stats, Fps: Dbl("fps")),
                "error" => new ReceiverEvent(ReceiverEventKind.Error, Code: Int("code")),
                "stopping" => new ReceiverEvent(ReceiverEventKind.Stopping),
                _ => new ReceiverEvent(ReceiverEventKind.Unknown),
            };
        }
        catch (JsonException) { return new ReceiverEvent(ReceiverEventKind.Unknown); }
    }
}
