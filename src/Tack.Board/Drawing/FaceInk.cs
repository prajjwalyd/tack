using Tack.Board.Theme;
using Tack.Core.Pinboard.Look;

namespace Tack.Board.Drawing;

/// <summary>The colours a print's face is drawn in, taken from the theme once per drawing.</summary>
sealed record FaceInk(
    bool Contrast, Rgb Paper, PaperTones Note, Rgb PhotoEmpty, Rgba Canvas, Rgba CanvasText, Rgba LinkText)
{
    /// <summary>A note's text: dark enough to read on every paper.</summary>
    public static Rgba Ink => PaperTones.Ink;

    public static FaceInk Of(BoardTheme theme) => new(
        theme.IsHighContrast, theme.Paper, theme.Note, theme.PhotoEmpty, theme.Canvas, theme.CanvasText, theme.LinkText);
}
