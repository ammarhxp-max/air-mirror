namespace AirMirror.Core.Video;

public enum YuvMatrix { Bt601, Bt709 }

/// <summary>Converts the decoder's NV12 output to the BGRA that WPF displays. Limited range (16-235), which is what phones send.</summary>
public static unsafe class Nv12Converter
{
    /// <param name="src">Start of the NV12 buffer: a Y plane of <paramref name="stride"/> * <paramref name="codedHeight"/> bytes, then interleaved UV.</param>
    public static void ToBgra(byte* src, int stride, int codedHeight, int cropX, int cropY, int width, int height, YuvMatrix matrix, byte* dst, int dstStride)
    {
        byte* yPlane = src;
        byte* uvPlane = src + (long)stride * codedHeight;
        int rv, gu, gv, bu;
        if (matrix == YuvMatrix.Bt709) { rv = 459; gu = 55; gv = 136; bu = 541; }
        else { rv = 409; gu = 100; gv = 208; bu = 516; }

        for (int y = 0; y < height; y++)
        {
            byte* yr = yPlane + (long)(cropY + y) * stride + cropX;
            byte* uv = uvPlane + (long)((cropY + y) >> 1) * stride + (cropX & ~1);
            byte* o = dst + (long)y * dstStride;
            for (int x = 0; x < width; x++)
            {
                int c = 298 * (yr[x] - 16) + 128;
                int d = uv[(x & ~1)] - 128;
                int e = uv[(x & ~1) + 1] - 128;
                int r = (c + rv * e) >> 8;
                int g = (c - gu * d - gv * e) >> 8;
                int b = (c + bu * d) >> 8;
                o[0] = Clamp(b); o[1] = Clamp(g); o[2] = Clamp(r); o[3] = 255;
                o += 4;
            }
        }
    }

    private static byte Clamp(int v) => (byte)(v < 0 ? 0 : v > 255 ? 255 : v);
}
