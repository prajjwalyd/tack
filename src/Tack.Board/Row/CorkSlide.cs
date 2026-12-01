using System.Numerics;
using Tack.Board.Motion;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;

namespace Tack.Board.Row;

/// <summary>
/// The cork growing or shrinking to a new width, as the XAML board's: the
/// board takes its new width at once, and the cork is drawn squeezed or
/// stretched back to the old one, about its top centre, then eased to its
/// own size on the layout spring. So the layout itself is never animated,
/// only the picture of it.
/// </summary>
sealed class CorkSlide(Visual cork, Keyframer keyframer)
{
    bool _slid;

    /// <summary>The board went from <paramref name="from"/> to <paramref name="to"/> wide: slides over <paramref name="ms"/>, or settles at once for null.</summary>
    public void Resize(double from, double to, double? ms)
    {
        cork.CenterPoint = new Vector3((float)(to / 2), 0, 0);
        if (ms is not { } duration || from <= 0 || to <= 0 || from == to)
        {
            Settle();
            return;
        }
        var motion = new Timeline(duration)
            .Key(0, new Pose { ScaleX = from / to }, Spring.Layout.Easing)
            .Key(1, new Pose { ScaleX = 1 })
            .Sample();
        keyframer.Play(motion, cork);
        _slid = true;
    }

    /// <summary>The cork at its own size now, if a slide may have left it otherwise (a tuck, an instant layout).</summary>
    public void Settle()
    {
        if (_slid)
        {
            keyframer.Set(cork, Channel.ScaleX, 1);
            _slid = false;
        }
    }
}
