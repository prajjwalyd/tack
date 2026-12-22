using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Words;
using Windows.UI.Composition;

namespace Tack.Board.Feedback;

/// <summary>
/// The tip slip's visuals: a paper slip 312 px wide (<see cref="PaperSlip"/>)
/// with the lift shadow too, saying Snipping Tool's own notification can be
/// turned off, the setting's path stressed; and a close button in its top
/// right corner, faint until the pointer is over it. Turned about its pin.
/// </summary>
sealed unsafe class TipLook : IDisposable
{
    public const double Width = 312;

    const double CloseInset = 6;
    const float Faint = 0.72f;

    /// <summary>Room right of the words, for the close button.</summary>
    const float CloseSide = 30;

    readonly PaperSlip _slip;
    readonly SpriteVisual _closeFace;
    readonly Painting _painting;

    public TipLook(Compositor compositor, Painting painting)
    {
        _painting = painting;
        var theme = painting.Theme;
        var contrast = theme.IsHighContrast;
        var type = TextStyle.SlipLines;
        using var words = Words.Lay(painting.Pictures.Write, Labels.TipWords, type, (float)Width - PaperSlip.Side - CloseSide, 8, wrap: true, centred: false);
        words.Stress(Labels.TipLead.Length, Labels.TipPath.Length);
        Height = PaperSlip.Top + words.Measure().Lines * type.LineHeight + PaperSlip.Below;
        _slip = new PaperSlip(compositor);
        _slip.Draw(Width, Height, painting, (painter, ink) => painter.Text(words.Layout, PaperSlip.Side, PaperSlip.Top, ink));
        if (!contrast)
        {
            var lift = new NineGridShadow(compositor);
            lift.Resize(Width, Height);
            lift.Show(ShadowArt.Lift, painting.Themed(ShadowArt.Lift.Name), painting.ArtScale);
            Visual.Children.InsertAtBottom(lift.Visual);
        }

        var button = (float)BoardHits.ButtonSize;
        var close = compositor.CreateContainerVisual();
        close.Size = new Vector2(button);
        close.Offset = new Vector3((float)(Width - CloseInset) - button, (float)CloseInset, 0);
        close.Opacity = Faint;
        if (!contrast && painting.Plain("button") is { } rim)
        {
            var rimSprite = compositor.CreateSpriteVisual();
            rimSprite.Brush = Picture(compositor, rim);
            rimSprite.Size = new Vector2(button + 24);
            rimSprite.Offset = new Vector3(-12, -12, 0);
            close.Children.InsertAtTop(rimSprite);
        }
        _closeFace = compositor.CreateSpriteVisual();
        _closeFace.Size = new Vector2(button);
        close.Children.InsertAtTop(_closeFace);
        Visual.Children.InsertAtTop(close);
        Close = close;
        // A round ring around the disc, as a print's ring around its card.
        Ring = new KeyboardRing(close, KeyboardRing.CardOutset, button / 2 + KeyboardRing.CardOutset);
        Ring.Fit(button, button);
        Over(false);
    }

    /// <summary>The keyboard's ring around the close button.</summary>
    public KeyboardRing Ring { get; }

    /// <summary>The whole slip, for the overlay; its motions move it.</summary>
    public ContainerVisual Visual => _slip.Visual;

    /// <summary>The close button, at the slip's top right.</summary>
    public ContainerVisual Close { get; }

    /// <summary>The slip's height, logical px.</summary>
    public double Height { get; }

    /// <summary>Where the close button takes the pointer, relative to the slip, logical px: its disc and a little around it.</summary>
    public static (double X, double Y, double Size) CloseHit => (Width - CloseInset - BoardHits.ButtonSize - 3, CloseInset - 3, BoardHits.ButtonSize + 6);

    /// <summary>The pointer is over the close button, or not: brighter and fully shown.</summary>
    public void Over(bool on)
    {
        _closeFace.Brush = Picture(Visual.Compositor, _painting.Pictures.Close(on, _painting.Theme, _painting.Scale));
        Close.Opacity = on ? 1 : Faint;
    }

    public void Dispose() => _slip.Dispose();

    static CompositionSurfaceBrush Picture(Compositor compositor, ICompositionSurface surface)
    {
        var brush = compositor.CreateSurfaceBrush(surface);
        brush.Stretch = CompositionStretch.Fill;
        return brush;
    }
}
