using System.Runtime.InteropServices;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio.XAudio2;

namespace Tack.Windows.Sound;

/// <summary>
/// What XAudio2 tells the mixer from its own thread, through two callback
/// objects in native memory: a voice's sound has ended, one of the engine's
/// 10 ms passes has ended, or the engine has failed (its output lost). It
/// counts the sounds still playing and the passes since the last one ended,
/// and once <see cref="QuietPasses"/> have gone by with none, says the engine
/// may stop: so the engine runs only while there is something to hear, with
/// no timer. Its two actions are called on XAudio2's thread, which must not
/// call the engine back.
/// </summary>
sealed unsafe class MixerHooks : IDisposable
{
    /// <summary>
    /// Passes with nothing playing before the engine may stop: the end of the
    /// last sound is in the output's buffer until then, and a stop would hold
    /// it back for the next start.
    /// </summary>
    public const int QuietPasses = 10;

    static readonly void** s_engineTable = EngineTable();
    static readonly void** s_voiceTable = VoiceTable();

    readonly HookBlock* _block;
    readonly GCHandle _self;
    readonly Action _quiet;
    readonly Action<HRESULT> _failed;

    /// <param name="quiet">Nothing has played for <see cref="QuietPasses"/>.</param>
    /// <param name="failed">The engine has stopped for good: its output is gone, or XAudio2 failed.</param>
    public MixerHooks(Action quiet, Action<HRESULT> failed)
    {
        _quiet = quiet;
        _failed = failed;
        _self = GCHandle.Alloc(this);
        _block = (HookBlock*)NativeMemory.AllocZeroed((nuint)sizeof(HookBlock));
        _block->EngineTable = s_engineTable;
        _block->VoiceTable = s_voiceTable;
        _block->Owner = GCHandle.ToIntPtr(_self);
    }

    /// <summary>For the engine's RegisterForCallbacks.</summary>
    public IXAudio2EngineCallback* Engine => (IXAudio2EngineCallback*)&_block->EngineTable;

    /// <summary>For each source voice.</summary>
    public IXAudio2VoiceCallback* Voice => (IXAudio2VoiceCallback*)&_block->VoiceTable;

    /// <summary>Nothing has played for <see cref="QuietPasses"/>: the engine may stop.</summary>
    public bool Quiet => Volatile.Read(ref _block->Playing) == 0 && Volatile.Read(ref _block->Quiet) >= QuietPasses;

    /// <summary>A sound was handed to a voice; its voice will say when it has ended.</summary>
    public void Started() => Interlocked.Increment(ref _block->Playing);

    /// <summary>Only once the engine has gone, so nothing calls back.</summary>
    public void Dispose()
    {
        _self.Free();
        NativeMemory.Free(_block);
    }

    static void** EngineTable()
    {
        var table = (void**)NativeMemory.Alloc((nuint)(3 * sizeof(void*)));
        table[0] = (delegate* unmanaged<void*, void>)&Nothing;
        table[1] = (delegate* unmanaged<void*, void>)&PassEnded;
        table[2] = (delegate* unmanaged<void*, HRESULT, void>)&Failed;
        return table;
    }

    static void** VoiceTable()
    {
        var table = (void**)NativeMemory.Alloc((nuint)(7 * sizeof(void*)));
        table[0] = (delegate* unmanaged<void*, uint, void>)&Nothing;
        table[1] = (delegate* unmanaged<void*, void>)&Nothing;
        table[2] = (delegate* unmanaged<void*, void>)&StreamEnded;
        table[3] = (delegate* unmanaged<void*, void*, void>)&Nothing;
        table[4] = (delegate* unmanaged<void*, void*, void>)&Nothing;
        table[5] = (delegate* unmanaged<void*, void*, void>)&Nothing;
        table[6] = (delegate* unmanaged<void*, void*, HRESULT, void>)&Nothing;
        return table;
    }

    static MixerHooks Of(HookBlock* block) => (MixerHooks)GCHandle.FromIntPtr(block->Owner).Target!;

    [UnmanagedCallersOnly]
    static void PassEnded(void* engine)
    {
        var block = (HookBlock*)engine;
        if (Volatile.Read(ref block->Playing) > 0)
        {
            block->Quiet = 0;
        }
        else if (++block->Quiet == QuietPasses)
        {
            Of(block)._quiet();
        }
    }

    /// <summary>The voices' object is the block's second pointer.</summary>
    [UnmanagedCallersOnly]
    static void StreamEnded(void* voice) => Interlocked.Decrement(ref ((HookBlock*)((void**)voice - 1))->Playing);

    [UnmanagedCallersOnly]
    static void Failed(void* engine, HRESULT error) => Of((HookBlock*)engine)._failed(error);

    [UnmanagedCallersOnly]
    static void Nothing(void* self)
    {
    }

    [UnmanagedCallersOnly]
    static void Nothing(void* self, uint bytes)
    {
    }

    [UnmanagedCallersOnly]
    static void Nothing(void* self, void* context)
    {
    }

    [UnmanagedCallersOnly]
    static void Nothing(void* self, void* context, HRESULT error)
    {
    }
}
