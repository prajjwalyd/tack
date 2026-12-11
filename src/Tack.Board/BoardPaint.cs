using Tack.Board.Hosting;
using Tack.Board.Row;
using Tack.Board.Theme;
using Tack.Core.Settings;
using Tack.Core.Threading;
using Tack.Services.Pinboard;

namespace Tack.Board;

/// <summary>
/// How the board looks: its colours (made the first time they are needed,
/// then followed as Windows and the user change them), the user's felt,
/// frame and paper, and what it draws with once its devices are ready; and
/// painting the frame and every print with visuals in them. UI thread only.
/// </summary>
sealed class BoardPaint(IUiQueue ui, BoardOptions options, PrintRow row)
{
    BoardTheme? _theme;

    /// <summary>The colours changed: everything is painted again.</summary>
    public event Action? Changed;

    /// <summary>Windows' "Animation effects" were turned on or off.</summary>
    public event Action? AnimationsChanged;

    /// <summary>The user's look as last set.</summary>
    public BoardLook Look { get; private set; } = BoardLook.Of(new TackSettings());

    /// <summary>What the board draws with, once its devices are ready.</summary>
    public BoardGraphics? Graphics { get; set; }

    /// <summary>Where the board is, for the screen's scale.</summary>
    public BoardPlace? Place { get; set; }

    /// <summary>The colours, if they were made yet.</summary>
    public BoardTheme? Current => _theme;

    public BoardTheme Theme()
    {
        if (_theme is null)
        {
            _theme = new BoardTheme(ui, options.Theme);
            _theme.Follow(Look.Felt, Look.Paper);
            _theme.Changed += () => Changed?.Invoke();
            _theme.AnimationsChanged += () => AnimationsChanged?.Invoke();
        }
        return _theme;
    }

    /// <summary>What drawing prints takes now; null until the devices are ready.</summary>
    public Prints.Painting? Painting() =>
        Graphics is { } graphics && Place is { } place ? graphics.Painting(Theme(), place.Scale) : null;

    /// <summary>Takes the user's look: a new felt or paper paints everything again (through <see cref="Changed"/>), a new frame only the frame.</summary>
    public void Appear(BoardLook look, BoardFrame? frame)
    {
        var frameChanged = look.Frame != Look.Frame;
        Look = look;
        if (_theme is { } theme && !theme.Follow(look.Felt, look.Paper) && frameChanged)
        {
            frame?.Paint(theme, look.Frame);
        }
    }

    /// <summary>
    /// Paints the frame and every print with visuals in the current theme and
    /// look, drawn if the devices are ready, else blank; while
    /// <paramref name="onScreen"/>, prints near the view get theirs too.
    /// </summary>
    public void Paint(BoardFrame? frame, bool onScreen)
    {
        if (frame is null)
        {
            return;
        }
        var theme = Theme();
        frame.Paint(theme, Look.Frame);
        var painting = Painting();
        frame.Views.PaintAll(row, theme, painting);
        frame.Views.Wake(row, onScreen ? PrintViews.AheadShare : 0, theme, painting);
    }
}
