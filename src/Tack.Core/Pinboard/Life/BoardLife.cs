namespace Tack.Core.Pinboard.Life;

/// <summary>
/// The composition board's life, as numbers: what it has made and what it
/// must do next. A board costs nothing until it is revealed; then it comes
/// down frame first (its compositor, window and colour visuals at once, its
/// devices made on a worker and its prints drawn when they are ready), folds
/// up on a tuck, stays warm for <see cref="Grace"/>, and then lets go of
/// everything. A lost device is a cold reveal again. Each method is one event
/// and returns what the board must do; the board does it and calls back. UI
/// thread only.
/// </summary>
/// <remarks>
/// <code>
/// Cold ─reveal─▶ FrameFirst ─devices ready─▶ Shown ─tuck─▶ Folding ─folded─▶ Grace ─over─▶ Cold
///                                                             ▲ reveal: Shown, or FrameFirst  └─reveal─▶ Shown, warm
/// </code>
/// Workers are told apart by <see cref="Generation"/>: one that finishes for
/// an older generation (the board was released, or rebuilt, meanwhile) has
/// its devices dropped.
/// </remarks>
public sealed class BoardLife
{
    /// <summary>How long a tucked board keeps everything, so normal use stays warm. Class D: memory, not motion.</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromMinutes(3);

    Devices _devices = Devices.Missing;

    enum Devices
    {
        Missing,
        Making,
        Ready,
    }

    public LifeState State { get; private set; } = LifeState.Cold;

    /// <summary>The generation of the devices being made or in use; a worker reports back with the one it was started for.</summary>
    public int Generation { get; private set; }

    /// <summary>Whether the devices are ready, so the prints can be drawn.</summary>
    public bool HasDevices => _devices == Devices.Ready;

    /// <summary>Whether the board's window is on screen: down, coming down or folding.</summary>
    public bool OnScreen => State is LifeState.FrameFirst or LifeState.Shown or LifeState.Folding;

    /// <summary>The board is asked to come down.</summary>
    public LifeEffects Reveal()
    {
        switch (State)
        {
            case LifeState.Cold:
                State = LifeState.FrameFirst;
                return LifeEffects.MakeFrame | StartDevices() | LifeEffects.Show | LifeEffects.Open;
            case LifeState.Folding:
                State = Down();
                return LifeEffects.Open | RetryDevices();
            case LifeState.Grace:
                State = Down();
                return LifeEffects.StopGrace | RetryDevices() | LifeEffects.Show | LifeEffects.Open;
            default:
                return LifeEffects.None;
        }
    }

    /// <summary>The board is asked to go up.</summary>
    public LifeEffects Tuck()
    {
        if (State is not (LifeState.FrameFirst or LifeState.Shown))
        {
            return LifeEffects.None;
        }
        State = LifeState.Folding;
        return LifeEffects.Fold;
    }

    /// <summary>The fold is over.</summary>
    public LifeEffects Folded()
    {
        if (State != LifeState.Folding)
        {
            return LifeEffects.None;
        }
        State = LifeState.Grace;
        return LifeEffects.Hide | LifeEffects.StartGrace;
    }

    /// <summary>The grace period ended with the board still tucked.</summary>
    public LifeEffects GraceOver()
    {
        if (State != LifeState.Grace)
        {
            return LifeEffects.None;
        }
        State = LifeState.Cold;
        Forget();
        return LifeEffects.Release;
    }

    /// <summary>A worker made the devices for <paramref name="generation"/>.</summary>
    public LifeEffects DevicesReady(int generation)
    {
        if (generation != Generation || _devices != Devices.Making)
        {
            return LifeEffects.DropDevices;
        }
        _devices = Devices.Ready;
        if (State == LifeState.FrameFirst)
        {
            State = LifeState.Shown;
        }
        // Tucked meanwhile, they are drawn all the same, so the next reveal is warm.
        return LifeEffects.DrawPrints;
    }

    /// <summary>A worker could not make the devices for <paramref name="generation"/>: the board stays frame first, and the next reveal tries again.</summary>
    public LifeEffects DevicesFailed(int generation)
    {
        if (generation == Generation && _devices == Devices.Making)
        {
            _devices = Devices.Missing;
        }
        return LifeEffects.None;
    }

    /// <summary>
    /// The device was lost (removed, reset, or a driver update). On screen, the
    /// board is made again from nothing, frame first, where it was; tucked, it
    /// is released, and the next reveal is cold.
    /// </summary>
    public LifeEffects DeviceLost()
    {
        switch (State)
        {
            case LifeState.FrameFirst or LifeState.Shown:
                State = LifeState.FrameFirst;
                Forget();
                return LifeEffects.Release | LifeEffects.MakeFrame | StartDevices() | LifeEffects.Show | LifeEffects.Place;
            case LifeState.Folding:
                State = LifeState.Cold;
                Forget();
                return LifeEffects.Release;
            case LifeState.Grace:
                State = LifeState.Cold;
                Forget();
                return LifeEffects.Release | LifeEffects.StopGrace;
            default:
                return LifeEffects.None;
        }
    }

    /// <summary>Down: shown if the prints can be drawn, else still frame first.</summary>
    LifeState Down() => _devices == Devices.Ready ? LifeState.Shown : LifeState.FrameFirst;

    /// <summary>A new generation of devices, made on a worker.</summary>
    LifeEffects StartDevices()
    {
        Generation++;
        _devices = Devices.Making;
        return LifeEffects.MakeDevices;
    }

    /// <summary>Starts the devices again if an earlier worker failed.</summary>
    LifeEffects RetryDevices() => _devices == Devices.Missing ? StartDevices() : LifeEffects.None;

    /// <summary>Everything is let go: a worker still running belongs to a generation nobody wants.</summary>
    void Forget()
    {
        Generation++;
        _devices = Devices.Missing;
    }
}
