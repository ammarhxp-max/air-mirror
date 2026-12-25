using System.Runtime.InteropServices;
using Vortice.MediaFoundation;

namespace AirMirror.Core.Video;

public delegate void FrameHandler(ReadOnlySpan<byte> bgra, int width, int height);

public sealed class VideoDecodeException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Decodes the iPhone's H.264 with the H.264 decoder that ships inside Windows (a Media Foundation transform),
/// in this process. Nothing extra is installed or bundled. It is missing only on "N" editions of Windows without
/// the Media Feature Pack, which <see cref="IsAvailable"/> reports so the app can say so.
/// </summary>
public sealed unsafe class MftH264Decoder : IVideoDecoder
{
    private static readonly Guid ClsidH264Decoder = new("62CE7E72-4C71-4D20-B15D-452831A87D9D");
    private static readonly Guid SubtypeH264 = new("34363248-0000-0010-8000-00AA00389B71");
    private static readonly Guid SubtypeNv12 = new("3231564E-0000-0010-8000-00AA00389B71");
    private static readonly Guid MfLowLatency = new("9C27891A-ED7A-40E1-88E8-B22727A024EE");
    private static readonly Guid MtYuvMatrix = new("3E23D450-2C75-4D25-A00E-B91670D12327");
    private static readonly Guid MtDefaultStride = new("644B4E48-1E02-4516-B0EB-C01CA9D49AC6");
    private static readonly Guid MtMinimumDisplayAperture = new("D54529D9-EC81-45F1-B9E2-AE1B2F5F7E51");
    private static readonly Guid MtVideoNominalRange = new("C21B8EE5-B956-4071-8DAF-325EDF5CAB11");
    private const int MfENeedMoreInput = unchecked((int)0xC00D6D72);
    private const int MfEStreamChange = unchecked((int)0xC00D6D61);
    private const int MfENotAccepting = unchecked((int)0xC00D36B5);
    private const int ProvidesSamplesFlag = 0x100;      // MFT_OUTPUT_STREAM_PROVIDES_SAMPLES

    private static int s_startups;
    private IMFTransform? _mft;
    private int _inW, _inH;                  // picture size taken from the stream's SPS
    private int _outStride, _outCodedH, _cropX, _cropY, _outW, _outH;
    private YuvMatrix _matrix = YuvMatrix.Bt709;
    private bool _providesSamples;
    private long _sampleTime;
    private byte[] _bgra = Array.Empty<byte>();
    private bool _disposed;

    public event FrameHandler? Frame;
    public int FramesDecoded { get; private set; }

    /// <summary>True if Windows has its H.264 decoder. Creates and discards one instance to find out.</summary>
    public static bool IsAvailable()
    {
        try
        {
            MediaFactory.MFStartup(false).CheckError();
            try
            {
                object? o = Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidH264Decoder)!);
                if (o is null) return false;
                Marshal.ReleaseComObject(o);
                return true;
            }
            finally { MediaFactory.MFShutdown(); }
        }
        catch (Exception) { return false; }
    }

    public MftH264Decoder()
    {
        if (Interlocked.Increment(ref s_startups) == 1) MediaFactory.MFStartup(false).CheckError();
    }

    /// <summary>Feeds one access unit (one frame, Annex B with start codes). Decoded pictures arrive through <see cref="Frame"/>.</summary>
    public void Decode(ReadOnlySpan<byte> accessUnit)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (H264Stream.TryGetSize(accessUnit, out int w, out int h) && (w != _inW || h != _inH))
        {
            ResetTransform();
            _inW = w; _inH = h;
            CreateTransform(w, h);
        }
        if (_mft is null) return;                         // nothing can be decoded before the first SPS

        try
        {
            IMFSample sample = MediaFactory.MFCreateSample();
            IMFMediaBuffer buf = MediaFactory.MFCreateMemoryBuffer(accessUnit.Length);
            buf.Lock(out IntPtr p, out _, out _);
            accessUnit.CopyTo(new Span<byte>((void*)p, accessUnit.Length));
            buf.Unlock();
            buf.CurrentLength = accessUnit.Length;
            sample.AddBuffer(buf);
            sample.SampleTime = _sampleTime;
            sample.SampleDuration = 166_666;              // nominal 60 fps; the decoder does not pace on it
            _sampleTime += 166_666;

            try { _mft.ProcessInput(0, sample, 0); }
            catch (SharpGen.Runtime.SharpGenException ex) when (ex.ResultCode.Code == MfENotAccepting)
            {
                Drain();
                _mft.ProcessInput(0, sample, 0);
            }
            sample.Dispose(); buf.Dispose();
            Drain();
        }
        catch (SharpGen.Runtime.SharpGenException ex)
        {
            throw new VideoDecodeException($"Windows' H.264 decoder rejected the video (0x{ex.ResultCode.Code:X8}).", ex);
        }
    }

    private void CreateTransform(int w, int h)
    {
        object? o = Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidH264Decoder)!)
                    ?? throw new VideoDecodeException("Windows' H.264 decoder is not available.");
        // GetIUnknownForObject returns an owned reference: hand it to a SharpGen wrapper (which releases it on
        // Dispose) and ask that wrapper for the IMFTransform interface, since an IUnknown pointer is not one.
        IntPtr unk = Marshal.GetIUnknownForObject(o);
        try
        {
            using var wrapper = new SharpGen.Runtime.ComObject(unk);
            _mft = wrapper.QueryInterface<IMFTransform>();
        }
        finally { Marshal.ReleaseComObject(o); }

        _mft.Attributes.Set(MfLowLatency, true);          // output each picture as soon as it is decoded

        IMFMediaType inType = MediaFactory.MFCreateMediaType();
        inType.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video);
        inType.Set(MediaTypeAttributeKeys.Subtype, SubtypeH264);
        MediaFactory.MFSetAttributeSize(inType, MediaTypeAttributeKeys.FrameSize, (uint)w, (uint)h);
        inType.Set(MediaTypeAttributeKeys.InterlaceMode, 2u);   // progressive
        _mft.SetInputType(0, inType, 0);
        inType.Dispose();

        SelectNv12Output();
        _mft.ProcessMessage(TMessageType.MessageNotifyBeginStreaming, UIntPtr.Zero);
        _mft.ProcessMessage(TMessageType.MessageNotifyStartOfStream, UIntPtr.Zero);
    }

    private void SelectNv12Output()
    {
        for (int i = 0; ; i++)
        {
            IMFMediaType t;
            try { t = _mft!.GetOutputAvailableType(0, i); }
            catch (SharpGen.Runtime.SharpGenException) { throw new VideoDecodeException("Windows' H.264 decoder offers no NV12 output."); }
            if (t.GetGUID(MediaTypeAttributeKeys.Subtype) != SubtypeNv12) { t.Dispose(); continue; }
            _mft!.SetOutputType(0, t, 0);

            MediaFactory.MFGetAttributeSize(t, MediaTypeAttributeKeys.FrameSize, out uint fw, out uint fh);
            _outCodedH = (int)fh;
            _outStride = t.GetUInt32(MtDefaultStride) is uint s && s != 0 ? (int)s : (int)fw;
            _outW = _inW; _outH = _inH; _cropX = 0; _cropY = 0;
            if (t.Count > 0 && TryGetAperture(t, out int ox, out int oy, out int aw, out int ah)) { _cropX = ox; _cropY = oy; _outW = aw; _outH = ah; }
            uint matrix = TryGetUInt(t, MtYuvMatrix);
            _matrix = matrix == 2 ? YuvMatrix.Bt601 : matrix == 1 || _inH >= 720 ? YuvMatrix.Bt709 : YuvMatrix.Bt601;
            t.Dispose();

            OutputStreamInfo info = _mft.GetOutputStreamInfo(0);
            _providesSamples = ((int)info.Flags & ProvidesSamplesFlag) != 0;
            _outSampleSize = (int)info.Size;
            return;
        }
    }

    private int _outSampleSize;

    private static uint TryGetUInt(IMFMediaType t, Guid key)
    {
        try { return t.GetUInt32(key); } catch (SharpGen.Runtime.SharpGenException) { return 0; }
    }

    private static bool TryGetAperture(IMFMediaType t, out int x, out int y, out int w, out int h)
    {
        x = y = w = h = 0;
        try
        {
            byte[] blob = t.GetBlob(MtMinimumDisplayAperture);   // MFVideoArea: MFOffset{x,y} (each 16.16) then SIZE{cx,cy}
            if (blob.Length < 16) return false;
            x = BitConverter.ToInt16(blob, 2); y = BitConverter.ToInt16(blob, 6);
            w = BitConverter.ToInt32(blob, 8); h = BitConverter.ToInt32(blob, 12);
            return w > 0 && h > 0;
        }
        catch (SharpGen.Runtime.SharpGenException) { return false; }
    }

    private void Drain()
    {
        while (_mft is not null)
        {
            IMFSample? own = null;
            var odb = new OutputDataBuffer { StreamID = 0, Sample = null };
            if (!_providesSamples)
            {
                own = MediaFactory.MFCreateSample();
                IMFMediaBuffer b = MediaFactory.MFCreateMemoryBuffer(Math.Max(_outSampleSize, _outStride * _outCodedH * 3 / 2));
                own.AddBuffer(b); b.Dispose();
                odb.Sample = own;
            }
            ProcessOutputStatus status;
            SharpGen.Runtime.Result r = _mft.ProcessOutput(ProcessOutputFlags.None, 1, ref odb, out status);
            if (r.Code == MfENeedMoreInput) { own?.Dispose(); return; }
            if (r.Code == MfEStreamChange)
            {
                own?.Dispose();
                SelectNv12Output();
                continue;
            }
            if (r.Failure) { own?.Dispose(); throw new VideoDecodeException($"Windows' H.264 decoder failed (0x{r.Code:X8}).", null); }

            IMFSample? outSample = odb.Sample;
            if (outSample is not null)
            {
                Emit(outSample);
                outSample.Dispose();
            }
            odb.Events?.Dispose();
        }
    }

    private void Emit(IMFSample sample)
    {
        IMFMediaBuffer cb = sample.ConvertToContiguousBuffer();
        cb.Lock(out IntPtr src, out _, out int len);
        try
        {
            int need = _outW * _outH * 4;
            if (_bgra.Length < need) _bgra = new byte[need];
            fixed (byte* dst = _bgra)
                Nv12Converter.ToBgra((byte*)src, _outStride, _outCodedH, _cropX, _cropY, _outW, _outH, _matrix, dst, _outW * 4);
        }
        finally { cb.Unlock(); cb.Dispose(); }
        FramesDecoded++;
        Frame?.Invoke(_bgra.AsSpan(0, _outW * _outH * 4), _outW, _outH);
    }

    private void ResetTransform()
    {
        if (_mft is null) return;
        _mft.Dispose();
        _mft = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ResetTransform();
        if (Interlocked.Decrement(ref s_startups) == 0) MediaFactory.MFShutdown();
    }
}
