using Microsoft.UI.Xaml;
using Tack.Core.Geometry;
using Tack.Core.Settings;
using Tack.Link;
using Tack.Windows.Windowing;
using Windows.Graphics;

namespace Tack.Settings;

/// <summary>
/// Puts the Settings window under the board, on the monitor the board is down
/// on or will come down on (Tack says which), per
/// <see cref="SettingsPlacement"/>, clear of a board of the size it is drawn at. The frame is the same size in logical px;
/// on another monitor it is drawn at that monitor's scale.
/// </summary>
static class SettingsPlacer
{
    public static void Place(Window window, nint handle, BoardMonitor on, int boardSize)
    {
        var app = window.AppWindow;
        var own = WindowScale.Of(handle);
        int Frame(int outer, int inner) =>
            (int)Math.Round(Math.Max(outer - inner, 0) / own * on.Scale, MidpointRounding.AwayFromZero);
        var chrome = (Frame(app.Size.Width, app.ClientSize.Width), Frame(app.Size.Height, app.ClientSize.Height));
        var at = SettingsPlacement.For(new Rect(on.X, on.Y, on.Width, on.Height), on.Scale, chrome, BoardSizes.Scale(boardSize));
        // Move, size, move: crossing to a monitor with another DPI makes the
        // window resize itself on the way, which the size then corrects.
        var position = new PointInt32(at.X, at.Y);
        app.Move(position);
        app.Resize(new SizeInt32(at.W, at.H));
        app.Move(position);
    }
}
