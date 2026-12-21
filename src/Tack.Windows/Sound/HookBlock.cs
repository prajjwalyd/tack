namespace Tack.Windows.Sound;

/// <summary>
/// The native memory behind <see cref="MixerHooks"/>: XAudio2's two callback
/// objects, each a pointer to its table of functions, and what they count,
/// read and written by XAudio2's thread and the mixer's.
/// </summary>
unsafe struct HookBlock
{
    /// <summary>The engine's callback object starts here.</summary>
    public void** EngineTable;

    /// <summary>The voices' callback object starts here.</summary>
    public void** VoiceTable;

    /// <summary>Sounds handed to a voice and not yet ended.</summary>
    public int Playing;

    /// <summary>The engine's passes since the last sound ended.</summary>
    public int Quiet;

    /// <summary>The <see cref="MixerHooks"/> these belong to, as a GC handle.</summary>
    public nint Owner;
}
