using Tack.Board;
using Tack.Board.Hosting;
using Tack.Core.Diagnostics;
using Tack.Services;
using Tack.Services.Pinboard;

namespace Tack;

/// <summary>
/// The composition board as the services' <see cref="IBoardHost"/>: showing
/// the board at a place is revealing it there, and it hides itself once it
/// has folded up, so a tuck asks nothing more of it. Its keyboard window is
/// whatever window the board has now: it makes new ones each time it is made.
/// The board's own pointer leaving goes out through the feed, as the XAML
/// board's click-through poller said it. Made before the board, which needs
/// the services that need this; UI thread only.
/// </summary>
sealed class BoardHost : IBoardHost, IDisposable
{
    CompositionBoard? _board;

    public nint KeyboardWindow => _board?.KeyboardWindow ?? 0;

    /// <summary>The board, once the services it acts through are made; it hears the app through <paramref name="feed"/>.</summary>
    public void Start(CompositionBoard board, BoardFeed feed)
    {
        _board = board;
        board.PointerLeft += feed.RaisePointerLeft;
        board.Measured += line => DevTrace.Write($"board: {line}");
    }

    public void ShowAt(Placement place) => _board?.Reveal(Place(place));

    public void MoveTo(Placement place) => _board?.MoveTo(Place(place));

    /// <summary>Nothing: the board hides its windows itself once it has folded up.</summary>
    public void Hide()
    {
    }

    public void Dispose() => _board?.Dispose();

    static BoardPlace Place(Placement place) => new(place.Position, place.Size, place.MonitorTop, place.Scale);
}
