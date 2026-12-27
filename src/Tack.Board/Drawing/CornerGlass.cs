using Tack.Board.Prints;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Look;

namespace Tack.Board.Drawing;

/// <summary>
/// A corner button's picture: glass filling a bottom corner of the felt, flush
/// with the frame's curve and tinted a darker shade of the felt, a bright edge
/// along its arc and its icon in the captions' light ink. Lit, the glass is
/// white and the icon dark, the broom red, as a print's buttons are. The
/// keyboard's ring runs along its outline. High contrast draws it as a system
/// button.
/// </summary>
static class CornerGlass
{
    /// <summary>Room around the corner's box for the ring, px.</summary>
    public const float Margin = 4;

    /// <summary>The picture's side, px.</summary>
    public const double PictureSize = Side + 2 * Margin;

    const float Side = (float)BoardCorners.Size;
    const float Curve = (float)(BoardMetrics.BoardRadius - BoardMetrics.FrameWidth);
    const float IconSize = 13;

    /// <summary>From the felt's corner to the icon's middle, along each side: the middle of a quarter circle.</summary>
    const float IconMiddle = 10;

    /// <summary>The glass is the felt's own colour, this much of it, over the felt: its wool shows through.</summary>
    const double FeltShare = 0.4;
    const double GlassAlpha = 0.45;

    static readonly Rgb Black = new(0, 0, 0);
    static readonly Rgba Edge = new(255, 255, 255, 0.42);

    /// <summary>Draws the left corner's button (Update) or the right one's (the broom).</summary>
    public static void Draw(Painter painter, bool left, bool lit, bool ringed, BoardTheme theme)
    {
        var contrast = theme.IsHighContrast;
        var glass = contrast ? (lit ? theme.Highlight : theme.ButtonFace) : lit ? ButtonTones.Lit : theme.FeltTones.Felt.Mix(FeltShare, Black).At(GlassAlpha);
        var ink = contrast ? (lit ? theme.HighlightText : theme.ButtonText) : !lit ? theme.CaptionInk : left ? ButtonTones.Ink : ButtonTones.Danger;
        IconDrawer.Draw(painter, Outline(left, 0), Margin, Margin, glass, fill: true);
        IconDrawer.Draw(painter, contrast ? Outline(left, 1) : Arc(left, 0.75f), Margin, Margin, contrast ? theme.ButtonText : Edge);
        if (ringed)
        {
            var (edge, ring) = KeyboardRing.Colours(theme);
            if (edge is { } hairlines)
            {
                IconDrawer.Draw(painter, Outline(left, 4), Margin, Margin, hairlines);
            }
            IconDrawer.Draw(painter, Outline(left, 2), Margin, Margin, ring);
        }
        var x = Margin + (left ? IconMiddle : Side - IconMiddle) - IconSize / 2;
        var y = Margin + Side - IconMiddle - IconSize / 2;
        IconDrawer.Draw(painter, left ? FluentIcons.Update : FluentIcons.Broom, x, y, ink, fill: true, IconSize);
    }

    /// <summary>The corner's whole outline: its arc, then along the frame and round its curve.</summary>
    static Icon Outline(bool left, float stroke) => new(Side, stroke, left
        ? [new((0, 0), true, [new(Side, Side, Side), new(Curve, Side), new(0, Side - Curve, Curve)])]
        : [new((Side, 0), true, [new(0, Side, Side, Back: true), new(Side - Curve, Side), new(Side, Side - Curve, Curve, Back: true)])]);

    /// <summary>Its arc alone, from the side rail to the bottom one.</summary>
    static Icon Arc(bool left, float stroke) => new(Side, stroke,
        [left ? new((0, 0), false, [new(Side, Side, Side)]) : new((Side, 0), false, [new(0, Side, Side, Back: true)])]);
}
