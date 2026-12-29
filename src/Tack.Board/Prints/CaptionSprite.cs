using System.Numerics;
using Tack.Board.Drawing;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Look;
using Windows.UI.Composition;
using Windows.Win32.Graphics.DirectWrite;

namespace Tack.Board.Prints;

/// <summary>
/// The small print under a hovered print: its age in light, embossed type on
/// the felt, and for a link note its whole address above (two lines at most,
/// narrow enough to stay on the felt), centred in a box wider than any print.
/// Close under it, as the hovered print lifts away from it and the tallest
/// leave little felt above the frame. High contrast sets it in system colours
/// on a plain background. Drawn into a picture of its own when its words
/// change; let go of once another print's caption shows.
/// </summary>
sealed unsafe class CaptionSprite : IDisposable
{
    const double BoxWidth = 240;
    const double LinkWidth = 184;
    const double Gap = 3;

    static readonly Rgba Emboss = new(0, 10, 4, 0.45);

    readonly CompositionSurfaceBrush _brush;
    readonly Motion.Keyframer _keyframer;
    CompositionDrawingSurface? _surface;
    string? _drawn;
    (double X, double Y) _at;
    double _height;
    double _wide;

    public CaptionSprite(Compositor compositor, Motion.Keyframer keyframer)
    {
        _keyframer = keyframer;
        _brush = compositor.CreateSurfaceBrush();
        _brush.Stretch = CompositionStretch.Fill;
        Visual = compositor.CreateSpriteVisual();
        Visual.Brush = _brush;
        Visual.Opacity = 0;
    }

    public SpriteVisual Visual { get; }

    /// <summary>Places it under a print <paramref name="w"/> by <paramref name="h"/>, in the slot.</summary>
    public void Place(double w, double h)
    {
        _at = ((w - BoxWidth) / 2, h + Gap);
        _keyframer.Place(Visual, _at.X, _at.Y);
    }

    /// <summary>
    /// Moves it onto the screen's own pixels, the slot being at (<paramref name="slotX"/>,
    /// <paramref name="slotY"/>) on the window, logical px: between two pixels, small type softens.
    /// Low enough to reach the corner buttons, its words move over to stay in the <paramref name="room"/> beside them.
    /// </summary>
    public void Sharpen(double slotX, double slotY, double scale, (double From, double To) room)
    {
        var (x, y) = (slotX + _at.X, slotY + _at.Y);
        if (y + _height > BoardCorners.Top)
        {
            var words = x + (BoxWidth - _wide) / 2;
            x += BoardCorners.Beside(words, _wide, room.From, room.To) - words;
        }
        _keyframer.Place(Visual, Math.Round(x * scale) / scale - slotX, Math.Round(y * scale) / scale - slotY);
    }

    /// <summary>Draws <paramref name="age"/> under <paramref name="line"/> (a link's address, already broken where it may wrap), unless it already shows them.</summary>
    public void Show(string age, string? line, Painting painting)
    {
        var key = $"{age}\n{line}\n{painting.Theme.IsDark} {painting.Theme.IsHighContrast} {painting.Scale}";
        if (key == _drawn)
        {
            return;
        }
        Release();
        var theme = painting.Theme;
        var pictures = painting.Pictures;
        var write = pictures.Write;
        var (ageStyle, urlStyle) = (TextStyle.Caption, TextStyle.SmallPrint);
        using var url = line is null ? null : Words.Lay(write, line, urlStyle, (float)LinkWidth, 2, wrap: true, centred: true);
        using var ageWords = Words.Lay(write, age, ageStyle, (float)BoxWidth, 1, wrap: false, centred: true);
        var (lines, urlWidth) = Measure(url);
        var urlLines = Math.Min(2, lines);
        var urlHeight = urlLines * urlStyle.LineHeight;
        var height = urlHeight + ageStyle.LineHeight + 1;
        var contrast = theme.IsHighContrast;
        var (_, ageWidth) = Measure(ageWords);
        (_height, _wide) = (height, Math.Max(urlWidth, ageWidth));
        _surface = pictures.Draw(BoxWidth, height, painting.Detail, painter =>
        {
            if (contrast)
            {
                var widest = Math.Max(urlWidth, ageWidth) + 6;
                painter.Fill(new RectF((BoxWidth - widest) / 2, 0, widest, height - 1), 0, theme.Canvas);
            }
            var ink = contrast ? theme.CanvasText : theme.CaptionInk;
            var urlX = (float)((BoxWidth - LinkWidth) / 2);
            if (url is not null)
            {
                if (!contrast)
                {
                    painter.Text(url.Layout, urlX, 1, Emboss);
                }
                painter.Text(url.Layout, urlX, 0, ink);
            }
            if (!contrast)
            {
                painter.Text(ageWords.Layout, 0, urlHeight + 1, Emboss);
            }
            painter.Text(ageWords.Layout, 0, urlHeight, ink);
        });
        _brush.Surface = _surface;
        Visual.Size = new Vector2((float)BoxWidth, height);
        _drawn = key;
    }

    /// <summary>Lets go of its picture (another print's caption shows, or the print leaves).</summary>
    public void Release()
    {
        _brush.Surface = null;
        _surface?.Dispose();
        _surface = null;
        _drawn = null;
    }

    public void Dispose() => Release();

    static (int Lines, float Width) Measure(Words? words)
    {
        if (words is null)
        {
            return (0, 0);
        }
        DWRITE_TEXT_METRICS metrics;
        words.Layout->GetMetrics(&metrics);
        return ((int)Math.Max(1, metrics.lineCount), metrics.width);
    }
}
