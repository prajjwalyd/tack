namespace Tack.Core.Pinboard.Layout;

/// <summary>
/// Where a print's slot sits among its neighbours, as the XAML board stacks
/// them: a leaving print over an arriving one, over the hovered one, over one
/// lifted by a reorder, over the rest. Higher is nearer the eye.
/// </summary>
public static class SlotRank
{
    public const int Rest = 1;
    public const int Moving = 18;
    public const int Hovered = 20;
    public const int Arriving = 25;
    public const int Leaving = 30;

    /// <summary>The rank of a slot doing all of these at once: the highest wins.</summary>
    public static int Of(bool leaving, bool arriving, bool hovered, bool moving) =>
        leaving ? Leaving : arriving ? Arriving : hovered ? Hovered : moving ? Moving : Rest;
}
