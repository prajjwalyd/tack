using Tack.Board;
using Tack.Board.Hosting;
using Tack.Core.Diagnostics;
using Tack.Services;
using Tack.Services.Pinboard;

namespace Tack;

/// <summary>
/// The composition board as the services' <see cref="IBoardHost"/>: showing
/// the board at a place is revealing it there; a tuck reaches it through the
/// feed, and it hides itself once it has folded up. Its keyboard window is
/// whatever window the board has now: it makes new ones each time it is made.
/// Made before the board, which needs the services that need this; UI thread only.
/// </summary>
sealed class BoardHost : IBoardHost, IDisposable
{
    CompositionBoard? _board;

    public nint KeyboardWindow => _board?.KeyboardWindow ?? 0;

    public bool Reduced => _board?.Reduced ?? false;

    /// <summary>
    /// The board, once the services it acts through are made. The pointer
    /// reaching the board marks it visited, leaving it has the edge poller look
    /// again, and a press beside it on the pointer's way from the edge tucks
    /// it, as a click elsewhere does.
    /// </summary>
    public void Start(CompositionBoard board, Reveal reveal)
    {
        _board = board;
        board.PointerArrived += reveal.Visited;
        board.PointerLeft += reveal.WakePoller;
        board.PressedBeside += reveal.Tuck;
        board.Measured += line => DevTrace.Write($"board: {line}");
    }

    public void ShowAt(Placement place) => _board?.Reveal(Place(place));

    public void MoveTo(Placement place) => _board?.MoveTo(Place(place));

    public void Dispose() => _board?.Dispose();

    static BoardPlace Place(Placement place) => new(place.Position, place.Size, place.Scale) { Approach = place.Approach };
}
