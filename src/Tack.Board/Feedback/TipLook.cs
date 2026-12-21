using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Words;
using Windows.UI.Composition;
using Windows.Win32.Graphics.DirectWrite;

namespace Tack.Board.Feedback;

/// <summary>
/// The tip slip's visuals, as the XAML board's: a paper slip 312 px wide
/// (the hint's paper and ink, from the note paper) with the rest and lift
/// shadows, saying Snipping Tool's own notification can be turned off, the
/// setting's path stressed; a sage pin at its top, and a close button in its
/// top right corner, faint until the pointer is over it. Plain system
/// colours with an outline under high contrast. Turned about its pin.
/// </summary>
sealed unsafe class TipLook : IDisposable
{
    public const double Width = 312;

    /// <summary>The slip's pin, down from its top: it turns about it.</summary>
    public const double PinY = 9;

    const double CloseInset = 6;
    const float Faint = 0.72f;
    const string Lead = Labels.TipLead;
    const string Path = Labels.TipPath;

    static readonly TextStyle Type = new("Segoe UI Variable Small", 12, 400, 12 * 1.42f, 0.06f);

    readonly CompositionDrawingSurface _paper;
    readonly SpriteVisual _closeFace;
    readonly Painting _painting;

    public TipLook(Compositor compositor, Painting painting)
    {
        _painting = painting;
        var theme = painting.Theme;
        var contrast = theme.IsHighContrast;
        var hint = theme.Hint;
        var pictures = painting.Pictures;
        const float textWidth = (float)Width - 14 - 30;
        using var words = Words.Lay(pictures.Write, Lead + Path + ".", Type, textWidth, 8, wrap: true, centred: false);
        words.Layout->SetFontWeight(DWRITE_FONT_WEIGHT.DWRITE_FONT_WEIGHT_SEMI_BOLD, new DWRITE_TEXT_RANGE { startPosition = (uint)Lead.Length, length = (uint)Path.Length });
        DWRITE_TEXT_METRICS metrics;
        words.Layout->GetMetrics(&metrics);
        Height = 16 + Math.Max(1, metrics.lineCount) * Type.LineHeight + 12;
        var ink = contrast ? theme.CanvasText : hint.Ink;
        var strong = contrast ? theme.CanvasText : hint.InkStrong;
        _paper = pictures.Draw(Width, Height, painting.Scale, painter =>
        {
            var card = new RectF(0, 0, Width, Height);
            painter.Fill(card, 2, contrast ? theme.Canvas : hint.Paper.At(1));
            if (contrast)
            {
                painter.Outline(card, 2, 1, theme.CanvasText);
            }
            painter.Text(words.Layout, 14, 16, ink, ((uint)Lead.Length, (uint)Path.Length, strong));
        });

        Visual = compositor.CreateContainerVisual();
        Visual.Size = new Vector2((float)Width, (float)Height);
        Visual.CenterPoint = new Vector3((float)(Width / 2), (float)PinY, 0);
        Motion.Keyframer.EnableTranslation(Visual);
        if (!contrast)
        {
            foreach (var art in new[] { ShadowArt.Rest, ShadowArt.Lift })
            {
                var shadow = new NineGridShadow(compositor);
                shadow.Resize(Width, Height);
                shadow.Show(art, painting.Themed(art.Name), painting.ArtScale);
                Visual.Children.InsertAtTop(shadow.Visual);
            }
        }
        var paper = compositor.CreateSpriteVisual();
        paper.Brush = Picture(compositor, _paper);
        paper.Size = Visual.Size;
        Visual.Children.InsertAtTop(paper);

        var pin = new PinVisual(compositor);
        pin.Show(PinColor.Sage, painting);
        var size = (float)BoardMetrics.PinSize;
        pin.Visual.Offset = new Vector3(((float)Width - size) / 2, (float)PinY - size / 2, 0);
        Visual.Children.InsertAtTop(pin.Visual);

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
    public ContainerVisual Visual { get; }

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

    public void Dispose()
    {
        Visual.Dispose();
        _paper.Dispose();
    }

    static CompositionSurfaceBrush Picture(Compositor compositor, ICompositionSurface surface)
    {
        var brush = compositor.CreateSurfaceBrush(surface);
        brush.Stretch = CompositionStretch.Fill;
        return brush;
    }
}
