using System.Numerics;
using Tack.Board.Chrome;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Windows.UI.Composition;

namespace Tack.Board.Feedback;

/// <summary>
/// A button filling one of the felt's bottom corners (<see cref="CornerGlass"/>):
/// Update at the left, the broom at the right. It lies on the board under the
/// veil, so it dims with the rest while the board folds. The pointer or the
/// keyboard on it lights it and brings its paper label beside it. Made with
/// the frame. UI thread only.
/// </summary>
sealed class CornerButton
{
    readonly bool _left;
    readonly ContainerVisual _visual;
    readonly SpriteVisual _art;
    readonly CompositionSurfaceBrush _face;
    readonly PaperTip _tip;
    Painting? _painting;
    bool _over;
    bool _focused;

    public CornerButton(ContainerVisual board, Visual veil, ChromeWidth width, MotionKit kit, bool left)
    {
        _left = left;
        var compositor = board.Compositor;
        _visual = compositor.CreateContainerVisual();
        _visual.Size = new Vector2((float)BoardCorners.Size);
        _visual.IsVisible = false;
        _face = compositor.CreateSurfaceBrush();
        _face.Stretch = CompositionStretch.Fill;
        _art = compositor.CreateSpriteVisual();
        _art.Brush = _face;
        _art.Size = new Vector2((float)CornerGlass.PictureSize);
        _art.Offset = new Vector3(-CornerGlass.Margin, -CornerGlass.Margin, 0);
        _visual.Children.InsertAtTop(_art);
        _tip = new PaperTip(_visual, kit, left);
        // Under the veil, so it dims with the rest of the board while folding.
        board.Children.InsertBelow(_visual, veil);
        // In the corner as it is drawn, so it goes along while the board glides to a new width.
        var across = left ? BoardMetrics.FrameWidth : -BoardMetrics.FrameWidth - BoardCorners.Size;
        width.Corner(_visual, left, across, BoardMetrics.ElementHeight - BoardMetrics.FrameWidth - BoardCorners.Size);
    }

    /// <summary>Its picture, which comes with the devices.</summary>
    public Visual Art => _art;

    /// <summary>Whether it shows.</summary>
    public bool Shown => Label is not null;

    /// <summary>What its paper label says; null while it is hidden.</summary>
    public string? Label { get; private set; }

    /// <summary>Shows it, labelled <paramref name="label"/>, or hides it (null): then nothing is under the pointer.</summary>
    public void Show(string? label)
    {
        if (label == Label)
        {
            return;
        }
        Label = label;
        _visual.IsVisible = Shown;
        _over &= Shown;
        // A tooltip already up is written again: the count in it changed.
        Changed();
    }

    /// <summary>Draws it from <paramref name="painting"/>'s pictures, or nothing without them.</summary>
    public void Paint(Painting? painting)
    {
        _painting = painting;
        _tip.Release();
        Paint();
    }

    /// <summary>The pointer is on it, or not.</summary>
    public void Pointer(bool over)
    {
        over &= Shown;
        if (over != _over)
        {
            _over = over;
            Changed();
        }
    }

    /// <summary>The keyboard is on it, ringed and lit as under the pointer, or not.</summary>
    public void SetFocused(bool on)
    {
        if (on != _focused)
        {
            _focused = on;
            Changed();
        }
    }

    /// <summary>It was pressed: its label goes until the pointer or the keyboard comes to it again.</summary>
    public void HideTip() => _tip.Hide();

    /// <summary>The board has gone and stopped its motions.</summary>
    public void Settle() => _tip.Settle();

    void Changed()
    {
        Paint();
        if ((_over || _focused) && Label is { } label && _painting is { } painting)
        {
            _tip.Show(label, painting);
        }
        else
        {
            _tip.Hide();
        }
    }

    void Paint() =>
        _face.Surface = Shown && _painting is { } p ? p.Pictures.Corner(_left, _over || _focused, _focused, p.Theme, p.Detail) : null;
}
