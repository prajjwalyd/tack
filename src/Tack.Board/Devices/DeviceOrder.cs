using Tack.Board.Drawing;
using Tack.Board.Hosting;
using Tack.Board.Row;
using Tack.Board.Theme;

namespace Tack.Board.Devices;

/// <summary>What the device worker is asked to decode ahead for a reveal: the board's art for the screen's scale, and the thumbnails of the prints near the view.</summary>
static class DeviceOrder
{
    /// <summary>The order for <paramref name="row"/> on <paramref name="frame"/> at <paramref name="place"/>, in <paramref name="theme"/>.</summary>
    public static WorkOrder For(PrintRow row, BoardFrame? frame, BoardTheme theme, BoardPlace place)
    {
        row.Layout(place.LogicalWidth);
        return new WorkOrder([.. ArtFiles(frame, theme, place.Scale).Select(ArtLibrary.PathOf)], PrintViews.Requests(row, PrintViews.AheadShare, place.Scale));
    }

    /// <summary>The wool, the grain, the fibre, the pins, the shadows and the hover's rims.</summary>
    static IEnumerable<string> ArtFiles(BoardFrame? frame, BoardTheme theme, double scale)
    {
        var baked = ArtLibrary.ScaleFor(scale);
        IEnumerable<string> themed = [.. Enum.GetValues<Core.Pinboard.PinColor>().Select(BoardTheme.PinName), "pin-shadow", "brass", "rest", "note", "lift"];
        IEnumerable<string> plain = ["button", "badge"];
        return [.. frame?.Scene.Chrome.ArtFiles ?? [], ArtLibrary.Fibre,
            .. themed.Select(name => ArtLibrary.Baked(theme.Themed(name), baked)), .. plain.Select(name => ArtLibrary.Baked(name, baked))];
    }
}
