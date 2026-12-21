using Tack.Board.Hosting;
using Tack.Core.Geometry;
using Tack.Core.Prints;
using Tack.Core.Reveal;
using Tack.Core.Threading;
using Tack.Services;
using Tack.Services.Pinboard;
using Tack.Windows.Display;
using Tack.Windows.Edge;
using Tack.Windows.Imaging;

namespace Tack.Board.Harness;

/// <summary>
/// What the harness's commands make the fake app say through the feed, each
/// as the app would: reveal and tuck (the host showing the window, then the
/// feed), a new snip flying in from the middle of the screen (with the
/// one-time tip, if asked), an unpin (a fall, or a quiet fade for a file gone),
/// a notice, a keep or a copy of the first print, and an empty board. UI thread only.
/// </summary>
sealed class HarnessScenes(CompositionBoard board, FakeActions app, BoardLook look, IUiQueue ui, double size)
{
    /// <summary>The snip's width on screen, logical px: a screenshot of a modest size.</summary>
    const double SnipW = 480;

    static readonly string[] s_notices = [Notices.AlreadyPinned, Notices.BadImage, Notices.TooMany, Notices.NoPlace];

    int _snips;
    int _notices;

    bool Down => board.State is Core.Pinboard.Life.LifeState.FrameFirst or Core.Pinboard.Life.LifeState.Shown;

    /// <summary>The board comes down under the pointer, or at <paramref name="at"/>.</summary>
    public void Reveal(RevealReason reason, BoardPlace? at = null)
    {
        var place = at ?? Place();
        board.Reveal(reason == RevealReason.Edge ? FromEdge(place) : place);
        app.Feed.RaiseRevealed(reason, look.MotionScale);
    }

    /// <summary>As the app comes down from the edge: with the way from the middle strip of that monitor's edge to the board.</summary>
    static BoardPlace FromEdge(BoardPlace place)
    {
        var strip = EdgeZone.Of(Monitors.At(place.Position.X, place.Position.Y).Bounds, EdgeZone.Thickness);
        return place with { Approach = EdgeApproach.Of(strip, place.Position, place.Size, place.Scale) };
    }

    /// <summary>Under the pointer, at the board's size: as the app places it.</summary>
    BoardPlace Place()
    {
        var place = BoardPlace.UnderPointer();
        return place with { Scale = place.Scale * size };
    }

    public void Tuck() => app.Feed.RaiseTucking();

    /// <summary>A new capture: pinned live with its flight, and the board brought down for it if it is up.</summary>
    public async Task SnipAsync(bool tip)
    {
        var seed = 500 + _snips++;
        var picture = SyntheticPictures.Make(seed);
        var thumb = await Thumbs.FromPictureAsync(picture);
        var jpeg = await PictureEncoder.JpegAsync(picture, Math.Max(picture.Width, picture.Height), 90);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var pinned = new Core.Prints.Board().Pin($"C:\\Captures\\snip-{seed}.png", thumb, Origin.Capture, new Arrival.Restored(now, null), now);
        if (pinned is not PinOutcome.New(var made, _))
        {
            return;
        }
        // A board of its own numbers its prints from 1, as the synthetic board did: this one needs an id of its own.
        var print = made with { Id = $"snip-{seed}" };
        var window = Place().LogicalWidth;
        var from = new LogicalRect((window - SnipW) / 2, 320, SnipW, SnipW * picture.Height / picture.Width);
        var flight = new Flight(from, jpeg, Found: true, tip, look.MotionScale);
        ui.Post(() =>
        {
            // As the app does: the print is pinned first, and the board comes down for it after.
            app.Add(print, flight);
            if (!Down)
            {
                ui.Post(() => Reveal(RevealReason.New));
            }
        });
    }

    /// <summary>The first unkept print is unpinned: a fall, or a quiet fade.</summary>
    public void Remove(Removal how)
    {
        if ((app.Prints.FirstOrDefault(print => !print.Kept) ?? app.Prints.FirstOrDefault()) is { } print)
        {
            app.Remove(print.Id, how);
        }
    }

    public void Notice() => app.Feed.RaiseNotice(s_notices[_notices++ % s_notices.Length]);

    /// <summary>The first unkept print is kept (or, all kept, the first let go of): the keep press.</summary>
    public void Keep()
    {
        if (app.Prints.FirstOrDefault(print => !print.Kept) is { } unkept)
        {
            app.SetKept(unkept.Id, true);
        }
        else if (app.Prints.FirstOrDefault() is { } kept)
        {
            app.SetKept(kept.Id, false);
        }
    }

    /// <summary>The last unkept print is kept: it moves up to the kept ones, lifting on the way.</summary>
    public void Reorder()
    {
        if (app.Prints.LastOrDefault(print => !print.Kept) is { } unkept)
        {
            app.SetKept(unkept.Id, true);
        }
    }

    /// <summary>The first print is copied: the check stamps on (the clipboard is never touched).</summary>
    public void Copy()
    {
        if (app.Prints.FirstOrDefault() is { } print)
        {
            _ = app.CopyAsync(print.Id);
        }
    }

    /// <summary>The broom, as a click on it: every unkept print falls and the notice offers Undo.</summary>
    public void Clear() => app.Clear();

    /// <summary>Undo, as a click on the notice's: the cleared prints hang back.</summary>
    public void Undo() => HarnessLog.Write(board.Undo() ? "undo pressed" : "undo: none offered");

    /// <summary>Every print goes quietly: the empty board's card shows.</summary>
    public void Empty()
    {
        foreach (var print in app.Prints.ToArray())
        {
            app.Remove(print.Id, Removal.Quiet);
        }
    }
}
