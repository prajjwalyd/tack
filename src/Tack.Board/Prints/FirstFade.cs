using Tack.Board.Motion;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// The first drawing of what needs the devices: when the board comes down
/// before they are ready, a print (or the felt's wool, the frame's grain and
/// the corner buttons) stays out of sight, and fades in once it is drawn. All of it
/// fades alike, so the board never changes at a stroke. Without devices at
/// all, prints show as blank cards, so the board does not look empty.
/// </summary>
sealed class FirstFade(MotionKit kit, params Visual[] layers)
{
    bool _undrawn;

    /// <summary>Nothing is drawn yet.</summary>
    public void Undrawn()
    {
        _undrawn = true;
        Put(kit.Undrawable ? 1 : 0);
    }

    /// <summary>It is drawn: the first time, it fades in while the board is down; drawn again, nothing changes.</summary>
    public void Drawn()
    {
        if (!_undrawn)
        {
            return;
        }
        _undrawn = false;
        if (!kit.Revealed)
        {
            Settle();
            return;
        }
        foreach (var layer in layers)
        {
            kit.Keyframer.Transition(layer, Channel.Opacity, 1, BoardMotions.FirstFade(kit.Clock), CubicBezier.EaseInOut);
        }
    }

    /// <summary>The board has tucked and stopped its motions: what is drawn is not left half faded.</summary>
    public void Settle()
    {
        if (!_undrawn)
        {
            Put(1);
        }
    }

    void Put(double opacity)
    {
        foreach (var layer in layers)
        {
            kit.Keyframer.Set(layer, Channel.Opacity, opacity);
        }
    }
}
