using Microsoft.AspNetCore.Components;
using System;
using System.Threading.Tasks;

namespace Soenneker.Quark;

/// <summary>Controls playback on a browser audio element.</summary>
public interface IAudioInterop : IAsyncDisposable
{
    /// <summary>Reads the current playback state.</summary>
    ValueTask<AudioPlaybackState> Read(ElementReference audio);

    /// <summary>Pauses or resumes playback.</summary>
    ValueTask Toggle(ElementReference audio);

    /// <summary>Moves the playback position in seconds.</summary>
    ValueTask Seek(ElementReference audio, double seconds);

    /// <summary>Sets the volume from zero to one and clears any native mute.</summary>
    ValueTask SetVolume(ElementReference audio, double volume);
}
