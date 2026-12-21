using Tack.Board.Chrome;
using Tack.Core.Pinboard.Motion;

namespace Tack.Board.Row;

/// <summary>
/// The cork growing or shrinking to a new width: the board takes its new
/// width at once, and the chrome is drawn at the width it had, then glides
/// to its own on the layout spring, the compositor drawing it at every width
/// between with its frame and corners true (<see cref="ChromeWidth"/>). So
/// the layout itself is never animated, only the picture of it. Until it
/// settles, the board's window draws as far as the chrome is drawn
/// (<see cref="Widest"/>); <paramref name="gliding"/> hears when a slide
/// starts (true) and when it has settled (false). UI thread only.
/// </summary>
sealed class CorkSlide(BoardChrome chrome, Action<bool> gliding)
{
    double _width;
    double _widest;

    /// <summary>The widest the chrome is drawn until it settles at the board's width, logical px.</summary>
    public double Widest => Math.Max(_width, _widest);

    /// <summary>The board went from <paramref name="from"/> to <paramref name="to"/> wide: slides over <paramref name="ms"/>, or settles at once for null.</summary>
    public void Resize(double from, double to, double? ms)
    {
        _width = to;
        if (ms is not { } duration || from <= 0 || to <= 0)
        {
            Settle();
            return;
        }
        if (from == to)
        {
            // A slide under way goes on to the same width.
            return;
        }
        _widest = Math.Max(Widest, from);
        chrome.Tile(_widest);
        chrome.Width.Glide(to, duration, Spring.Layout.Easing, Settle);
        gliding(true);
    }

    /// <summary>The chrome at the board's own width now, if a slide may have left it otherwise (a tuck, an instant layout).</summary>
    public void Settle()
    {
        _widest = 0;
        chrome.Width.Set(_width);
        chrome.Tile(_width);
        gliding(false);
    }
}
