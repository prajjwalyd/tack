using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Board.Theme;
using Tack.Core.Geometry;
using Windows.UI.Composition;

namespace Tack.Board.Feedback;

/// <summary>
/// A notice as a paper slip of one line pinned under the board
/// (<see cref="PaperSlip"/>). After a clear it carries Undo
/// (<see cref="UndoLook"/>) beside the words, and a thin line in Undo's
/// felt ink along its foot that shrinks to its left while Undo is offered.
/// It hangs in the overlay, so it never turns with the board. Drawn for
/// each notice. UI thread only.
/// </summary>
sealed unsafe class NoticeLook : IDisposable
{
    const float Gap = 10;
    const float MinWidth = 96;
    const float MaxWidth = 420;
    const float Margin = 16;
    const float LineInset = 12;
    const float LineHeight = 2;

    readonly Motion.Keyframer _keyframer;
    readonly PaperSlip _slip;
    readonly CompositionColorBrush _lineBrush;
    (float Left, float Width, float UndoX) _laid;

    public NoticeLook(Compositor compositor, Motion.Keyframer keyframer)
    {
        _keyframer = keyframer;
        _slip = new PaperSlip(compositor);
        Undo = new UndoLook(compositor);
        Visual.Children.InsertAtTop(Undo.Visual);
        _lineBrush = compositor.CreateColorBrush();
        Countdown = compositor.CreateSpriteVisual();
        Countdown.Brush = _lineBrush;
        Visual.Children.InsertAtTop(Countdown);
        Visual.IsVisible = false;
    }

    /// <summary>The slip, for its motions: opacity, Y and a scale about its pin.</summary>
    public ContainerVisual Visual => _slip.Visual;

    /// <summary>Undo, shown only while it is offered.</summary>
    public UndoLook Undo { get; }

    /// <summary>The countdown line along the slip's foot, for its shrinking (its X scale, about its left end).</summary>
    public SpriteVisual Countdown { get; }

    /// <summary>How far down the window the slip reaches with its shadow, logical px, while it shows.</summary>
    public double Foot { get; private set; }

    /// <summary>Undo on the window, logical px, while the slip offers it.</summary>
    public LogicalRect? UndoRect { get; private set; }

    /// <summary>
    /// Draws <paramref name="text"/> on the slip, with Undo beside it when
    /// <paramref name="undo"/>, centred in a window <paramref name="window"/>
    /// wide with its top <paramref name="top"/> down it, and shows it.
    /// </summary>
    public void Show(string text, double window, double top, Painting painting, bool undo = false)
    {
        var write = painting.Pictures.Write;
        var undoWidth = undo ? UndoLook.Measure(painting) : 0;
        // Undo's words start its inset in: the gap is between the words.
        var after = undo ? Gap + undoWidth - UndoLook.Inset * 2 : 0;
        const float sides = 2 * PaperSlip.Side;
        var most = Math.Max(sides + after + 1, Math.Min(MaxWidth, (float)window - 2 * Margin));
        var words = MathF.Ceiling(Math.Min(most - sides - after, (float)Words.Measure(write, text, TextStyle.Slip)));
        var width = MathF.Ceiling(Math.Max(MinWidth, words + after + sides));
        var x = MathF.Round((width - words - after) / 2);
        using var laid = Words.Lay(write, text, TextStyle.Slip, words + 1, 1, wrap: false, centred: false);
        Undo.Dispose();
        _slip.Draw(width, PaperSlip.OneLine, painting, (painter, ink) => painter.Text(laid.Layout, x, PaperSlip.Top, ink));
        Undo.Visual.IsVisible = Countdown.IsVisible = undo;
        var undoX = x + words + Gap - UndoLook.Inset;
        if (undo)
        {
            Undo.Draw(painting);
            Undo.Visual.Offset = new Vector3(undoX, PaperSlip.Top, 0);
            _lineBrush.Color = UndoLook.Ink(painting.Theme).ToColor();
            Countdown.Size = new Vector2(width - 2 * LineInset, LineHeight);
            Countdown.Offset = new Vector3(LineInset, PaperSlip.OneLine - (PaperSlip.Below + LineHeight) / 2, 0);
            Countdown.Scale = Vector3.One;
        }
        _laid = (MathF.Round(((float)window - width) / 2), width, undoX);
        Move(top);
        Visual.IsVisible = true;
    }

    /// <summary>Hangs the slip with its top <paramref name="top"/> down the window, at once.</summary>
    public void Move(double top)
    {
        var (left, _, undoX) = _laid;
        _keyframer.Place(Visual, left, top);
        Foot = top + PaperSlip.OneLine + ShadowArt.Rest.Margin;
        UndoRect = Undo.Visual.IsVisible ? new LogicalRect(left + undoX, top + PaperSlip.Top, Undo.Width, UndoLook.Height) : null;
    }

    /// <summary>Hidden, its picture let go of.</summary>
    public void Hide()
    {
        Visual.IsVisible = false;
        UndoRect = null;
        Undo.Dispose();
        _slip.Release();
    }

    public void Dispose()
    {
        Undo.Dispose();
        _slip.Dispose();
    }
}
