namespace AirMirror.Core.Video;

/// <summary>Reads just enough of an H.264 Annex B byte stream to find the picture size. It decodes nothing.</summary>
public static class H264Stream
{
    public const int NalSlice = 1, NalIdr = 5, NalSps = 7, NalPps = 8, NalAud = 9;

    /// <summary>Finds each NAL unit: (type, offset of the first payload byte after the start code, length up to the next start code).</summary>
    public static List<(int Type, int Offset, int Length)> Nals(ReadOnlySpan<byte> d)
    {
        var list = new List<(int, int, int)>();
        int i = 0, n = d.Length, prevStart = -1;
        while (i + 3 <= n)
        {
            if (d[i] == 0 && d[i + 1] == 0 && d[i + 2] == 1)
            {
                if (prevStart >= 0) AddNal(d, list, prevStart, TrimZeros(d, prevStart, i));
                prevStart = i + 3;
                i += 3;
            }
            else i++;
        }
        if (prevStart >= 0) AddNal(d, list, prevStart, n);
        return list;
    }

    private static int TrimZeros(ReadOnlySpan<byte> d, int start, int end)
    {
        while (end > start && d[end - 1] == 0) end--;     // the zero byte of a 4-byte start code belongs to the next NAL
        return end;
    }

    private static void AddNal(ReadOnlySpan<byte> d, List<(int, int, int)> list, int start, int end)
    {
        if (end <= start) return;
        list.Add((d[start] & 0x1F, start, end - start));
    }

    public static bool ContainsKeyframe(ReadOnlySpan<byte> d) => Nals(d).Any(n => n.Type == NalIdr);

    /// <summary>Picture size from the stream's first SPS, after applying the SPS cropping (so 1088 coded rows with 8 cropped give 1080).</summary>
    public static bool TryGetSize(ReadOnlySpan<byte> annexB, out int width, out int height)
    {
        width = height = 0;
        foreach (var (type, off, len) in Nals(annexB))
        {
            if (type != NalSps) continue;
            return TryParseSps(annexB.Slice(off, len), out width, out height);
        }
        return false;
    }

    /// <summary>Parses a SPS NAL (including its one-byte header). Returns false for anything it does not understand.</summary>
    public static bool TryParseSps(ReadOnlySpan<byte> nal, out int width, out int height)
    {
        width = height = 0;
        if (nal.Length < 5) return false;
        byte[] rbsp = RemoveEmulationPrevention(nal.Slice(1));
        var r = new BitReader(rbsp);
        try
        {
            int profile = r.Bits(8);
            r.Bits(8);                       // constraint flags + reserved
            r.Bits(8);                       // level_idc
            r.Ue();                          // sps id
            int chroma = 1;
            if (profile is 100 or 110 or 122 or 244 or 44 or 83 or 86 or 118 or 128 or 138 or 139 or 134 or 135)
            {
                chroma = r.Ue();
                if (chroma == 3) r.Bits(1);  // separate_colour_plane_flag
                r.Ue(); r.Ue();              // bit depths
                r.Bits(1);                   // qpprime_y_zero_transform_bypass
                if (r.Bits(1) == 1)          // seq_scaling_matrix_present
                {
                    int lists = chroma != 3 ? 8 : 12;
                    for (int i = 0; i < lists; i++)
                        if (r.Bits(1) == 1) SkipScalingList(r, i < 6 ? 16 : 64);
                }
            }
            r.Ue();                          // log2_max_frame_num_minus4
            int pocType = r.Ue();
            if (pocType == 0) r.Ue();
            else if (pocType == 1)
            {
                r.Bits(1); r.Se(); r.Se();
                int cycle = r.Ue();
                for (int i = 0; i < cycle; i++) r.Se();
            }
            r.Ue();                          // max_num_ref_frames
            r.Bits(1);                       // gaps_in_frame_num_allowed
            int wMbs = r.Ue() + 1;
            int hMapUnits = r.Ue() + 1;
            int frameMbsOnly = r.Bits(1);
            if (frameMbsOnly == 0) r.Bits(1);
            r.Bits(1);                       // direct_8x8_inference
            int cropL = 0, cropR = 0, cropT = 0, cropB = 0;
            if (r.Bits(1) == 1) { cropL = r.Ue(); cropR = r.Ue(); cropT = r.Ue(); cropB = r.Ue(); }

            int subW = chroma == 3 || chroma == 0 ? 1 : 2;
            int subH = chroma == 1 ? 2 : 1;
            int unitX = chroma == 0 ? 1 : subW;
            int unitY = (chroma == 0 ? 1 : subH) * (2 - frameMbsOnly);
            width = wMbs * 16 - unitX * (cropL + cropR);
            height = (2 - frameMbsOnly) * hMapUnits * 16 - unitY * (cropT + cropB);
            return width > 0 && height > 0 && width <= 8192 && height <= 8192;
        }
        catch (IndexOutOfRangeException) { return false; }
    }

    private static void SkipScalingList(BitReader r, int size)
    {
        int last = 8, next = 8;
        for (int j = 0; j < size; j++)
        {
            if (next != 0) { int delta = r.Se(); next = (last + delta + 256) % 256; }
            last = next == 0 ? last : next;
        }
    }

    private static byte[] RemoveEmulationPrevention(ReadOnlySpan<byte> s)
    {
        var o = new List<byte>(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (i >= 2 && s[i] == 3 && s[i - 1] == 0 && s[i - 2] == 0 && o.Count >= 2 && o[^1] == 0 && o[^2] == 0) continue;
            o.Add(s[i]);
        }
        return o.ToArray();
    }

    private sealed class BitReader(byte[] data)
    {
        private int _pos;       // bit position
        public int Bits(int n)
        {
            int v = 0;
            for (int i = 0; i < n; i++)
            {
                int b = _pos >> 3;
                if (b >= data.Length) throw new IndexOutOfRangeException();
                v = (v << 1) | ((data[b] >> (7 - (_pos & 7))) & 1);
                _pos++;
            }
            return v;
        }
        public int Ue()
        {
            int zeros = 0;
            while (Bits(1) == 0) { zeros++; if (zeros > 31) throw new IndexOutOfRangeException(); }
            return zeros == 0 ? 0 : (int)((1L << zeros) - 1 + Bits(zeros));
        }
        public int Se() { int k = Ue(); return (k & 1) == 1 ? (k + 1) / 2 : -(k / 2); }
    }
}
