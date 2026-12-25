namespace AirMirror.Core.Video;

public interface IVideoDecoder : IDisposable
{
    /// <summary>Raised once per decoded picture, on the calling thread, with BGRA pixels valid only during the call.</summary>
    event FrameHandler? Frame;
    /// <summary>Feeds one access unit (one frame, Annex B). Throws <see cref="VideoDecodeException"/> if it cannot be decoded.</summary>
    void Decode(ReadOnlySpan<byte> accessUnit);
}
