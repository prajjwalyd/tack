using Tack.Board.Devices;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Board.Scene;
using Tack.Board.Theme;
using Windows.UI.Composition;

namespace Tack.Board.Row;

/// <summary>
/// Which prints have visuals, as the XAML board's views near the view: a
/// print has them (and a surface of its own) only while it is near the part
/// of the row in view, so the rest of a long row costs only its places.
/// While the board is down, prints half the board's width past either side
/// get theirs too, and none are dropped; once it has tucked, exactly the
/// prints in view keep theirs, so a warm reveal draws at once. UI thread only.
/// </summary>
sealed class PrintViews(BoardScene scene, Compositor compositor, MotionKit kit)
{
    /// <summary>While the board is down, prints this share of the board's width past either side get their visuals.</summary>
    public const double AheadShare = 0.5;

    /// <summary>
    /// Every print near the view (<paramref name="share"/> of the board's width
    /// past it, and past where the row is <paramref name="heading"/> while it
    /// glides) gets its visuals, blank or drawn.
    /// </summary>
    public void Wake(PrintRow row, double share, BoardTheme theme, Painting? painting, double? heading = null)
    {
        foreach (var item in row.Near(share, heading))
        {
            if (item.View is not null)
            {
                continue;
            }
            var view = new PrintVisual(compositor, kit);
            item.View = view;
            view.Resize(item.W, item.H);
            view.PlaceAt(item.X, item.Y);
            view.SetTilt(item.Tilt);
            view.SetKept(item.Print.Kept);
            Paint(item, theme, painting);
            scene.Track.Children.InsertAtTop(view.Slot);
        }
    }

    /// <summary>Tucked: the visuals of prints out of view go, until the row comes near them again.</summary>
    public void Rest(PrintRow row)
    {
        var near = row.Near(0).ToHashSet();
        foreach (var item in row.Items.Where(item => item.View is not null && !near.Contains(item)))
        {
            Drop(item);
        }
    }

    /// <summary>Puts every visual in its print's place and size, after a layout.</summary>
    public void Place(PrintRow row)
    {
        foreach (var item in row.Items)
        {
            if (item.View is { } view)
            {
                view.Resize(item.W, item.H);
                view.PlaceAt(item.X, item.Y);
                view.SetKept(item.Print.Kept, animate: true);
            }
        }
    }

    /// <summary>Draws every print with visuals (the devices are ready), or blanks them (they are not).</summary>
    public void PaintAll(PrintRow row, BoardTheme theme, Painting? painting)
    {
        foreach (var item in row.Items.Where(item => item.View is not null))
        {
            Paint(item, theme, painting);
        }
    }

    /// <summary>What the device worker should decode for the prints near the view: each thumbnail at the pixels it covers.</summary>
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
            var pixels = PhotoFit.Pixels(PhotoFit.Drawn(box, thumb, whole: print.IsFile), scale);
            requests.Add(new PhotoRequest(PhotoFit.Key(print, pixels), thumb.Jpeg, pixels.W, pixels.H));
        }
        return requests;
    }

    /// <summary>A print's visuals go (it left, or went out of view while tucked).</summary>
    public void Drop(PrintItem item)
    {
        if (item.View is not { } view)
        {
            return;
        }
        scene.Track.Children.Remove(view.Slot);
        view.Dispose();
        item.View = null;
    }

    /// <summary>Every visual goes, with the compositor: the board is released.</summary>
    public static void Forget(PrintRow row)
    {
        foreach (var item in row.Items)
        {
            item.View?.Dispose();
            item.View = null;
        }
    }

    static void Paint(PrintItem item, BoardTheme theme, Painting? painting)
    {
        if (item.View is not { } view)
        {
            return;
        }
        if (painting is null)
        {
            view.Blank(item.Print, theme);
            return;
        }
        view.Draw(item.Print, item.PinColor, painting);
    }
}
