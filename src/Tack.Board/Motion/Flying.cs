using Tack.Board.Devices;
using Tack.Board.Prints;
using Tack.Core.Threading;
using Tack.Services.Pinboard;
using Windows.UI.Composition;

namespace Tack.Board.Motion;

/// <summary>One flight under way: waiting on its picture (and the board's devices), then in the air until the print takes over.</summary>
sealed class Flying(PrintItem item, Flight flight)
{
    public PrintItem Item { get; } = item;

    public Flight Flight { get; } = flight;

    /// <summary>The sharp picture, once decoded off the UI thread; owned here until it is uploaded or dropped.</summary>
    public Decoded? Picture { get; set; }

    /// <summary>Its picture is being decoded.</summary>
    public bool Decoding { get; set; }

    /// <summary>The wait on the picture is over: it flies with whatever it has.</summary>
    public bool Waited { get; set; }

    /// <summary>It took off (or was found unable to): a late picture no longer matters.</summary>
    public bool Started { get; set; }

    /// <summary>Ended early: the print left, or the board tucked.</summary>
    public bool Aborted { get; set; }

    public FlightStandIn? StandIn { get; set; }

    /// <summary>The picture the stand-in shows, let go of when it lands.</summary>
    public CompositionDrawingSurface? Surface { get; set; }

    /// <summary>Its timers: the wait on the picture, the touch, the tock, the hand-over.</summary>
    public List<IUiTimer> Timers { get; } = [];

    /// <summary>The stand-in's motions.</summary>
    public List<Playing> Motions { get; } = [];
}
