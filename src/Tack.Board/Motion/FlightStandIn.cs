using System.Numerics;
using Tack.Board.Prints;
using Tack.Board.Theme;
using Tack.Core.Geometry;
using Tack.Core.Pinboard;
using Windows.UI.Composition;

namespace Tack.Board.Motion;

/// <summary>
/// What flies in for a new capture, as the XAML board's stand-in: on the
/// overlay over the window, laid out where the print will rest and turned
/// and scaled about the pin point. Its lift shadow and its paper fade in on
/// the way; the picture, inside the paper border, is stretched to the box, so
/// at the start it covers the snip exactly; it carries a copy of the print's
/// pin. It never takes the pointer. Released whole once the print takes over.
/// </summary>
sealed class FlightStandIn : IDisposable
{
    public FlightStandIn(Compositor compositor, PrintItem item, LogicalRect rest, ICompositionSurface? picture, Painting painting)
    {
        var theme = painting.Theme;
        var (w, h) = ((float)rest.W, (float)rest.H);
        var contrast = theme.IsHighContrast;
        Visual = compositor.CreateContainerVisual();
        Visual.Size = new Vector2(w, h);
        Visual.Offset = new Vector3((float)rest.X, (float)rest.Y, 0);
        Visual.CenterPoint = new Vector3(w / 2, (float)BoardMetrics.PinY, 0);
        Keyframer.EnableTranslation(Visual);

        Shade = compositor.CreateContainerVisual();
        var lift = new NineGridShadow(compositor);
        lift.Resize(w, h);
        lift.Show(contrast ? null : ShadowArt.Lift, contrast ? null : painting.Themed(ShadowArt.Lift.Name), painting.ArtScale);
        var raised = compositor.CreateContainerVisual();
        raised.Size = new Vector2(w, h);
        raised.CenterPoint = new Vector3(w / 2, h / 2, 0);
        raised.Offset = new Vector3(0, 4, 0);
        raised.Scale = new Vector3(1.03f, 1.03f, 1);
        raised.Children.InsertAtTop(lift.Visual);
        Shade.Children.InsertAtTop(raised);

        Paper = compositor.CreateContainerVisual();
        var restShadow = new NineGridShadow(compositor);
        restShadow.Resize(w, h);
        restShadow.Show(contrast ? null : ShadowArt.Rest, contrast ? null : painting.Themed(ShadowArt.Rest.Name), painting.ArtScale);
        Paper.Children.InsertAtTop(restShadow.Visual);
        Paper.Children.InsertAtTop(Card(compositor, w, h, painting));

        var border = (float)BoardMetrics.PrintBorder;
        var photo = compositor.CreateSpriteVisual();
        photo.Offset = new Vector3(border, border, 0);
        photo.Size = new Vector2(Math.Max(1, w - 2 * border), Math.Max(1, h - 2 * border));
        if (picture is not null)
        {
            var brush = compositor.CreateSurfaceBrush(picture);
            brush.Stretch = CompositionStretch.Fill;
            photo.Brush = brush;
        }
        else
        {
            photo.Brush = compositor.CreateColorBrush((contrast ? theme.Canvas : theme.PhotoEmpty.At(1)).ToColor());
        }

        var pin = new PinVisual(compositor);
        pin.Show(item.PinColor, painting);
        var size = (float)BoardMetrics.PinSize;
        pin.Visual.Offset = new Vector3((w - size) / 2, (float)BoardMetrics.PinY - size / 2, 0);
        pin.Brass.Opacity = item.Print.Kept ? 1 : 0;
        var kept = (float)(item.Print.Kept ? BoardMetrics.KeptPinScale : 1);
        pin.Body.Scale = new Vector3(kept, kept, 1);
        Pin = pin.Visual;

        Shade.Opacity = Paper.Opacity = 0;
        foreach (var piece in new Visual[] { Shade, Paper, photo, Pin })
        {
            Visual.Children.InsertAtTop(piece);
        }
    }

    /// <summary>The whole stand-in, for the overlay: the flight's frames move it.</summary>
    public ContainerVisual Visual { get; }

    /// <summary>Its lift shadow, faded in as it lifts.</summary>
    public ContainerVisual Shade { get; }

    /// <summary>Its paper and rest shadow, faded in on the way.</summary>
    public ContainerVisual Paper { get; }

    /// <summary>Its copy of the print's pin, driving in at the touch.</summary>
    public ContainerVisual Pin { get; }

    public void Dispose() => Visual.Dispose();

    /// <summary>The paper card: the paper's colour, rounded as a print; a plain outlined card under high contrast.</summary>
    static ShapeVisual Card(Compositor compositor, float w, float h, Painting painting)
    {
        var theme = painting.Theme;
        var shape = compositor.CreateRoundedRectangleGeometry();
        shape.Size = new Vector2(w, h);
        shape.CornerRadius = new Vector2((float)BoardMetrics.PrintRadius);
        var sprite = compositor.CreateSpriteShape(shape);
        sprite.FillBrush = compositor.CreateColorBrush((theme.IsHighContrast ? theme.Canvas : theme.Paper.At(1)).ToColor());
        if (theme.IsHighContrast)
        {
            sprite.StrokeBrush = compositor.CreateColorBrush(theme.CanvasText.ToColor());
            sprite.StrokeThickness = 1;
        }
        var card = compositor.CreateShapeVisual();
        card.Size = new Vector2(w, h);
        card.Shapes.Add(sprite);
        return card;
    }
}
