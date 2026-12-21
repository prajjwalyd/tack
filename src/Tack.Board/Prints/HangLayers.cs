using System.Numerics;
using Tack.Core.Pinboard;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// The layers between a print's slot and its card, as the XAML board's,
/// each the slot's size and turning and scaling about the pin's centre
/// (50%, 7 px), each with one job so motions on them never fight:
/// <list type="bullet">
/// <item>Drop: the arrival, the keep press, the reorder lift and the fall.</item>
/// <item>Swing: the pendulum about the pin, from nudges (an arrival, a copy).</item>
/// <item>Gusts: the breeze, one layer for each breeze planned ahead, so the
/// compositor plays them without Tack (their turns add to the swing's, as
/// two swings of a pin add).</item>
/// </list>
/// </summary>
sealed class HangLayers
{
    /// <summary>How many breezes are planned ahead, each on a layer of its own.</summary>
    public const int GustLayers = 2;

    public HangLayers(Compositor compositor, ContainerVisual slot, ContainerVisual card)
    {
        Drop = Layer(compositor);
        Swing = Layer(compositor);
        Gusts = [.. Enumerable.Range(0, GustLayers).Select(_ => Layer(compositor))];
        slot.Children.InsertAtTop(Drop);
        Drop.Children.InsertAtTop(Swing);
        ContainerVisual parent = Swing;
        foreach (var gust in Gusts)
        {
            parent.Children.InsertAtTop(gust);
            parent = gust;
        }
        parent.Children.InsertAtTop(card);
    }

    public ContainerVisual Drop { get; }

    public ContainerVisual Swing { get; }

    public IReadOnlyList<ContainerVisual> Gusts { get; }

    /// <summary>Every layer, outermost first.</summary>
    public IEnumerable<ContainerVisual> All => [Drop, Swing, .. Gusts];

    /// <summary>Sizes every layer for a print <paramref name="w"/> by <paramref name="h"/>, turning about its pin.</summary>
    public void Resize(double w, double h)
    {
        var size = new Vector2((float)w, (float)h);
        var pin = new Vector3((float)(w / 2), (float)BoardMetrics.PinY, 0);
        foreach (var layer in All)
        {
            layer.Size = size;
            layer.CenterPoint = pin;
        }
    }

    static ContainerVisual Layer(Compositor compositor)
    {
        var layer = compositor.CreateContainerVisual();
        Motion.Keyframer.EnableTranslation(layer);
        return layer;
    }
}
