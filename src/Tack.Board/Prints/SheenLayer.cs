using System.Numerics;
using Tack.Board.Chrome;
using Tack.Board.Drawing;
using Windows.UI;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// A photo's sheen, as the XAML board's: a diagonal band of light over the
/// photo (never the paper border), larger than the photo and moved by the
/// pointer while the print is hovered, clipped to the photo's box. Hidden at
/// rest; a note has none.
/// </summary>
sealed class SheenLayer
{
    /// <summary>The band is this much larger than the photo, and the pointer moves it this share of its size.</summary>
    const double SheenSize = 1.6;
    const double SheenTravel = 0.16;
    const double SheenAngle = 118;

    readonly CompositionLinearGradientBrush _band;
    readonly RectangleClip _clip;
    double _w;
    double _h;

    public SheenLayer(Compositor compositor)
    {
        Box = compositor.CreateContainerVisual();
        _clip = compositor.CreateRectangleClip();
        Box.Clip = _clip;
        _band = AngledGradient.Make(compositor, SheenAngle, 1, 1);
        Gradients.SetStops(_band, [(0.28, White(0)), (0.40, White(0.07)), (0.49, White(0.26)), (0.56, White(0.10)), (0.68, White(0))]);
        Band = compositor.CreateSpriteVisual();
        Band.Brush = _band;
        Band.Opacity = 0;
        Motion.Keyframer.EnableTranslation(Band);
        Box.Children.InsertAtTop(Band);
    }

    /// <summary>The photo's box, clipping the band.</summary>
    public ContainerVisual Box { get; }

    /// <summary>The band: its opacity, and its translation following the pointer.</summary>
    public SpriteVisual Band { get; }

    /// <summary>Over the photo at <paramref name="photo"/> (none for a note), in the card's px.</summary>
    public void Place(RectF? photo)
    {
        Box.IsVisible = photo is not null;
        if (photo is not { } box)
        {
            return;
        }
        (_w, _h) = (box.W, box.H);
        Box.Offset = new Vector3(box.X, box.Y, 0);
        Box.Size = new Vector2(box.W, box.H);
        (_clip.Right, _clip.Bottom) = (box.W, box.H);
        var size = new Vector2((float)(_w * SheenSize), (float)(_h * SheenSize));
        Band.Size = size;
        Band.Offset = new Vector3((float)(-_w * (SheenSize - 1) / 2), (float)(-_h * (SheenSize - 1) / 2), 0);
        AngledGradient.Aim(_band, SheenAngle, size.X, size.Y);
    }

    /// <summary>Where the band sits for the pointer at (<paramref name="nx"/>, <paramref name="ny"/>), each -1 to 1 across the print.</summary>
    public (double X, double Y) At(double nx, double ny) => (nx * SheenTravel * SheenSize * _w, ny * SheenTravel * SheenSize * _h);

    static Color White(double a) => Color.FromArgb((byte)Math.Round(a * 255), 255, 255, 255);
}
