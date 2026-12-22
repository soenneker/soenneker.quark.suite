namespace Soenneker.Quark;

/// <summary>Playback values reported by the browser.</summary>
public sealed class AudioPlaybackState
{
    public bool Playing { get; set; }
    public double Duration { get; set; }
    public double Position { get; set; }
    public double Volume { get; set; } = 1;
}
