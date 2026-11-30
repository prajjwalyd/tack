using System.Numerics;
using Tack.Board.Chrome;
using Tack.Core.Pinboard;
using Windows.UI;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// Everything on a print's card, held so that a drag can peel it up from its
/// free edge, as the XAML board's peel card: turned in depth about the pin's
/// line, seen from in front of the pin, with the curl's shading over the
/// paper. Flat at rest, and with no perspective then either: a card in
/// perspective makes the compositor keep a buffer to draw it into.
/// </summary>
sealed class PeelLayer
{
    /// <summary>The eye's distance: 520 px, less what the hinge's own perspective adds once the board is down.</summary>
    const double Perspective = 1 / (1 / 520.0 - 1 / BoardMetrics.Perspective);

    public PeelLayer(Compositor compositor)
    {
        Visual = compositor.CreateContainerVisual();
        Visual.RotationAxis = Vector3.UnitX;
        var curl = Gradients.Down(compositor);
        Gradients.SetStops(curl, [(0.35, Color.FromArgb(0, 0, 16, 8)), (0.8, Color.FromArgb(26, 0, 16, 8)), (1, Color.FromArgb(46, 0, 16, 8))]);
        Curl = compositor.CreateSpriteVisual();
        Curl.Brush = curl;
        Curl.Opacity = 0;
    }

    /// <summary>Holds the card's pieces; turns about the X axis as the peel lifts.</summary>
    public ContainerVisual Visual { get; }

    /// <summary>The peeled paper's shading, darker toward the free edge; hidden at rest.</summary>
    public SpriteVisual Curl { get; }

    /// <summary>Sizes it for a card <paramref name="w"/> by <paramref name="h"/>.</summary>
    public void Resize(double w, double h)
    {
        Visual.Size = Curl.Size = new Vector2((float)w, (float)h);
        Visual.CenterPoint = new Vector3((float)(w / 2), (float)BoardMetrics.PinY, 0);
    }

    /// <summary><paramref name="card"/> seen in depth from in front of the pin while a peel lifts it (true), or flat again (false).</summary>
    public void Depth(Visual card, bool on)
    {
        if (!on)
        {
            card.TransformMatrix = Matrix4x4.Identity;
            return;
        }
        var origin = Visual.CenterPoint;
        var depth = Matrix4x4.Identity;
        depth.M34 = (float)(-1 / Perspective);
        card.TransformMatrix = Matrix4x4.CreateTranslation(-origin) * depth * Matrix4x4.CreateTranslation(origin);
    }
}
