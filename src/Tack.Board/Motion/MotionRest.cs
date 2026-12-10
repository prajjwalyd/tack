using Tack.Board.Prints;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;

namespace Tack.Board.Motion;

/// <summary>
/// Puts every layer the print motions move back at rest, once a tuck has
/// cancelled the motions where they were, as the XAML board's: nothing is
/// left half arrived, half pressed or mid-swing for the next reveal.
/// </summary>
static class MotionRest
{
    public static void Put(PrintItem item, Keyframer keyframer)
    {
        if (item.View is not { } view)
        {
            return;
        }
        view.Arriving = false;
        foreach (var layer in new Visual[] { view.Hang.Drop, view.Pin.Visual })
        {
            keyframer.Set(layer, Channel.Opacity, 1);
            keyframer.Set(layer, Channel.X, 0);
            keyframer.Set(layer, Channel.Y, 0);
            keyframer.Set(layer, Channel.Scale, 1);
        }
        foreach (var layer in view.Hang.All)
        {
            keyframer.Set(layer, Channel.Rotation, 0);
        }
        keyframer.Set(view.Pin.Shadow, Channel.Opacity, PinVisual.ShadowOpacity);
        keyframer.Set(view.Pin.Shadow, Channel.Scale, 1);
        keyframer.Set(view.Pin.Glint, Channel.Opacity, 0);
        keyframer.Set(view.Pin.Glint, Channel.X, -PinVisual.GlintTravel);
        keyframer.Set(view.Badge.Visual, Channel.Opacity, 0);
        keyframer.Set(view.Badge.Visual, Channel.Scale, 1);
        keyframer.Set(view.Shade, Channel.Opacity, 0);
        keyframer.Set(view.Shade, Channel.Y, 0);
        keyframer.Set(view.Shade, Channel.Scale, 1);
        keyframer.Set(view.Paper, Channel.Opacity, 1);
        keyframer.Set(view.Sheen.Cover, Channel.Opacity, 0);
        // A keep press cut short flips its look now.
        view.SetKept(item.Print.Kept);
    }
}
