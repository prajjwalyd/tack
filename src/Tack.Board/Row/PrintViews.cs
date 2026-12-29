using Tack.Board.Devices;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Board.Scene;
using Tack.Board.Theme;
using Tack.Core.Pinboard.Look;
using Windows.UI.Composition;

namespace Tack.Board.Row;

/// <summary>
/// Which prints have visuals: a print has them (and a surface of its own) only
/// while it is near the part of the row in view, so the rest of a long row
/// costs only its places. While the board is down, prints half the board's
/// width past either side get theirs too, and none are dropped; once it has
/// tucked, exactly the prints in view keep theirs, so a warm reveal draws at
/// once. A print waiting for its pin-on or flight gets its visuals wherever it
/// is, hidden. Laid out again, prints glide to their new places. UI thread
/// only.
/// </summary>
sealed class PrintViews(BoardScene scene, Compositor compositor, MotionKit kit)
{
    /// <summary>While the board is down, prints this share of the board's width past either side get their visuals.</summary>
    public const double AheadShare = 0.5;

    readonly TrackStack _stack = new(scene.Track);
    readonly SlotGlides _glides = new(kit.Keyframer);
    readonly Dictionary<PrintItem, double> _placed = [];

    /// <summary>
    /// Every print near the view (<paramref name="share"/> of the board's width
    /// past it, and past where the row is <paramref name="heading"/> while it
    /// glides) gets its visuals, drawn if the devices are ready.
    /// </summary>
    public void Wake(PrintRow row, double share, BoardTheme theme, Painting? painting, double? heading = null)
    {
        foreach (var item in row.Near(share, heading))
        {
            WakeOne(item, theme, painting);
        }
    }

    /// <summary>A print got its visuals (the keyboard's ring goes back on, screen readers see it), or lost them.</summary>
    public event Action<PrintItem, bool>? Changed;

    /// <summary><paramref name="item"/>'s visuals, made now if it has none: a print about to be seen wherever the row is.</summary>
    public PrintVisual WakeOne(PrintItem item, BoardTheme theme, Painting? painting)
    {
        if (item.View is { } made)
        {
            return made;
        }
        var view = new PrintVisual(compositor, kit, _stack);
        item.View = view;
        view.Resize(item.W, item.H);
        view.PlaceAt(item.X, item.Y);
        _placed[item] = item.X;
        view.SetTilt(item.Tilt);
        view.SetKept(item.Print.Kept);
        view.Hidden = item.Hidden;
        Paint(item, theme, painting);
        _stack.Add(view.Slot);
        Changed?.Invoke(item, true);
        return view;
    }

    /// <summary>Tucked: the visuals of prints out of view go, until the row comes near them again; the keyboard's (<paramref name="held"/>) stays. None is left half faded in.</summary>
    public void Rest(PrintRow row, PrintItem? held)
    {
        _glides.Settle();
        var near = row.Near(0).ToHashSet();
        foreach (var item in row.Items.Where(item => item.View is not null && !near.Contains(item) && !item.Hidden && item != held))
        {
            Drop(item);
        }
        foreach (var item in row.Items)
        {
            item.View?.First.Settle();
        }
    }

    /// <summary>Puts every visual in its print's place and size after a layout, gliding over <paramref name="glideMs"/> (null: at once).</summary>
    public void Place(PrintRow row, double? glideMs)
    {
        foreach (var item in row.Items)
        {
            if (item.View is not { } view)
            {
                continue;
            }
            view.Resize(item.W, item.H);
            _glides.Place(item, _placed.GetValueOrDefault(item, item.X), glideMs);
            _placed[item] = item.X;
        }
    }

    /// <summary>A print held off its place (carried along the row) is let go, seen at <paramref name="fromX"/>: it glides to its place over <paramref name="glideMs"/> (null: at once).</summary>
    public void Let(PrintItem item, double fromX, double? glideMs)
    {
        _glides.Let(item, fromX, glideMs);
        _placed[item] = item.X;
    }

    /// <summary>Draws every print with visuals (the devices are ready), or blanks them (they are not).</summary>
    public void PaintAll(PrintRow row, BoardTheme theme, Painting? painting)
    {
        foreach (var item in row.Items.Where(item => item.View is not null))
        {
            Paint(item, theme, painting);
        }
    }

    /// <summary>What the device worker should decode for the prints near the view: each thumbnail at the pixels it is painted with.</summary>
    public static List<PhotoRequest> Requests(PrintRow row, double share, double scale)
    {
        var requests = new List<PhotoRequest>();
        foreach (var item in row.Near(share))
        {
            var print = item.Print;
            if (print.IsNote || print.Thumb is not { } thumb)
            {
                continue;
            }
            var box = PhotoFit.Box(print.Kind, item.W, item.H);
            var pixels = PhotoFit.Pixels(PhotoFit.Drawn(box, thumb, whole: print.IsFile), PaintDetail.Of(scale));
            requests.Add(new PhotoRequest(PhotoFit.Key(print, pixels), thumb.Jpeg, pixels.W, pixels.H));
        }
        return requests;
    }

    /// <summary>A print's visuals go (it left, or went out of view while tucked).</summary>
    public void Drop(PrintItem item)
    {
        _glides.Forget(item);
        _placed.Remove(item);
        if (item.View is not { } view)
        {
            return;
        }
        view.Dispose();
        item.View = null;
        Changed?.Invoke(item, false);
    }

    /// <summary>Every visual goes, with the compositor: the board is released.</summary>
    public static void Forget(IEnumerable<PrintItem> items)
    {
        foreach (var item in items)
        {
            item.View?.Dispose();
            item.View = null;
        }
    }

    /// <summary>Draws <paramref name="item"/>'s face, or blanks it without the devices.</summary>
    public static void Paint(PrintItem item, BoardTheme theme, Painting? painting)
    {
        if (item.View is not { } view)
        {
            return;
        }
        view.Ring.Repaint(theme);
        if (painting is null)
        {
            view.Blank(item.Print, theme);
            return;
        }
        view.Draw(item.Print, item.PinColor, painting);
    }
}
