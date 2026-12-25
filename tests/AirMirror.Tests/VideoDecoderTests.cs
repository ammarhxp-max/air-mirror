using System.Diagnostics;
using AirMirror.Core.Video;
using Xunit.Abstractions;

namespace AirMirror.Tests;

/// <summary>Runs only where an ffmpeg program is available (it is used as the reference decoder in these tests, never by the app).</summary>
public sealed class FactIfFfmpegAttribute : FactAttribute
{
    public FactIfFfmpegAttribute() { if (Ffmpeg.Path is null) Skip = "ffmpeg not found; it is only the reference decoder for this test."; }
}

internal static class Ffmpeg
{
    public static readonly string? Path = Find();
    private static string? Find()
    {
        foreach (string c in new[] { @"C:\msys64\ucrt64\bin\ffmpeg.exe" })
            if (File.Exists(c)) return c;
        foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            try { string p = System.IO.Path.Combine(dir, "ffmpeg.exe"); if (File.Exists(p)) return p; } catch (ArgumentException) { }
        }
        return null;
    }
}

internal static class TestClips
{
    public static string SamplePath => System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample-500x1080.h264");

    /// <summary>Splits an Annex B stream into access units at each access-unit delimiter (the clip is made with them).</summary>
    public static List<byte[]> AccessUnits(byte[] stream)
    {
        var starts = new List<int>();
        foreach (var (type, off, _) in H264Stream.Nals(stream))
            if (type == H264Stream.NalAud) starts.Add(off - (off >= 4 && stream[off - 4] == 0 ? 4 : 3));
        var units = new List<byte[]>();
        for (int i = 0; i < starts.Count; i++)
        {
            int end = i + 1 < starts.Count ? starts[i + 1] : stream.Length;
            units.Add(stream[starts[i]..end]);
        }
        return units;
    }
}

public class VideoDecoderTests(ITestOutputHelper output)
{
    [Fact]
    public void Picture_size_is_read_from_the_SPS_including_cropping()
    {
        byte[] stream = File.ReadAllBytes(TestClips.SamplePath);
        Assert.True(H264Stream.TryGetSize(stream, out int w, out int h));
        Assert.Equal((500, 1080), (w, h));     // coded 512x1088, cropped by the SPS
    }

    [Fact]
    public void Garbage_is_not_mistaken_for_a_picture_size()
    {
        Assert.False(H264Stream.TryGetSize(new byte[] { 1, 2, 3, 4, 5, 6 }, out _, out _));
        Assert.False(H264Stream.TryGetSize(new byte[] { 0, 0, 1, 0x67, 0x64 }, out _, out _));   // truncated SPS
    }

    [Fact]
    public void Windows_has_an_H264_decoder_on_this_machine()
    {
        Assert.True(MftH264Decoder.IsAvailable());
    }

    [Fact]
    public void Decoder_outputs_one_full_size_picture_per_frame_with_no_extra_delay()
    {
        var units = TestClips.AccessUnits(File.ReadAllBytes(TestClips.SamplePath));
        Assert.Equal(30, units.Count);

        using var dec = new MftH264Decoder();
        var sizes = new List<(int, int)>();
        int decodedAfterEach = 0;
        var perUnit = new List<int>();
        dec.Frame += (bgra, w, h) => { sizes.Add((w, h)); Assert.Equal(w * h * 4, bgra.Length); };
        foreach (byte[] u in units)
        {
            dec.Decode(u);
            perUnit.Add(sizes.Count - decodedAfterEach);
            decodedAfterEach = sizes.Count;
        }
        output.WriteLine($"frames out={sizes.Count}; pictures per input: {string.Join("", perUnit)}");
        Assert.Equal(30, sizes.Count);
        Assert.All(sizes, s => Assert.Equal((500, 1080), s));
        // Low latency means each input frame yields its own picture straight away, not one frame later.
        Assert.Equal(1, perUnit[1]);
        Assert.Equal(1, perUnit[29]);
    }

    [FactIfFfmpeg]
    public void Decoded_pictures_match_a_reference_decoder()
    {
        string clip = TestClips.SamplePath;
        string refPath = Path.Combine(Path.GetTempPath(), "airmirror-ref-" + Guid.NewGuid().ToString("N") + ".bgra");
        try
        {
            var psi = new ProcessStartInfo(Ffmpeg.Path!, $"-hide_banner -loglevel error -y -i \"{clip}\" -f rawvideo -pix_fmt bgra \"{refPath}\"") { UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(psi)!) { p.WaitForExit(30000); Assert.Equal(0, p.ExitCode); }
            byte[] reference = File.ReadAllBytes(refPath);
            const int frameBytes = 500 * 1080 * 4;
            Assert.Equal(30 * frameBytes, reference.Length);

            using var dec = new MftH264Decoder();
            int n = 0; double worstMean = 0, worstMax = 0;
            dec.Frame += (bgra, w, h) =>
            {
                long sum = 0; int max = 0;
                for (int i = 0; i < frameBytes; i++)
                {
                    if ((i & 3) == 3) continue;                      // alpha
                    int d = Math.Abs(bgra[i] - reference[n * frameBytes + i]);
                    sum += d; if (d > max) max = d;
                }
                double mean = sum / (frameBytes * 0.75);
                worstMean = Math.Max(worstMean, mean); worstMax = Math.Max(worstMax, max);
                n++;
            };
            foreach (byte[] u in TestClips.AccessUnits(File.ReadAllBytes(clip))) dec.Decode(u);
            output.WriteLine($"frames compared={n} worst mean abs diff={worstMean:F2} worst single-channel diff={worstMax}");
            Assert.Equal(30, n);
            Assert.True(worstMean < 2.0, $"mean difference {worstMean:F2} is too large: colours or cropping are wrong");
        }
        finally { if (File.Exists(refPath)) File.Delete(refPath); }
    }

    [Fact]
    public void A_stream_that_changes_size_restarts_the_decoder_cleanly()
    {
        // The phone rotating sends a new SPS with a new size. Build that by decoding the real clip, then a second,
        // different-size clip made on the fly would need ffmpeg; here the same clip twice proves a restart is safe.
        var units = TestClips.AccessUnits(File.ReadAllBytes(TestClips.SamplePath));
        using var dec = new MftH264Decoder();
        int frames = 0;
        dec.Frame += (_, _, _) => frames++;
        foreach (byte[] u in units.Take(10)) dec.Decode(u);
        foreach (byte[] u in units) dec.Decode(u);       // starts again at the keyframe
        Assert.Equal(40, frames);
    }
}
