using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Tack.App.Pinboard.Contract;
using Tack.App.Pinboard.Model;
using Tack.App.Pinboard.Prints;
using Tack.Core.Pinboard;
using Tack.Core.Prints;
using Tack.Core.Reveal;

namespace Tack.App.Pinboard.Feedback;

/// <summary>The counted corner action, using the same small disc as the print buttons.</summary>
sealed class CornerClear : BoardPart
{
    readonly PrintButton _button = new(Icons.Broom(), danger: true);
    bool _overBoard;
    bool _overButton;

    public CornerClear(BoardContext board) : base(board)
    {
        Element.Visibility = Visibility.Collapsed;
        Element.Tapped += (_, e) => { Invoke(); e.Handled = true; };
        board.Layers.Board.PointerEntered += (_, _) => { _overBoard = true; Paint(); };
        board.Layers.Board.PointerExited += (_, _) => { _overBoard = false; Paint(); };
        Element.PointerEntered += (_, _) => { _overButton = true; Paint(); };
        Element.PointerExited += (_, _) => { _overButton = false; Paint(); };
        board.Layers.Cork.RegisterPropertyChangedCallback(FrameworkElement.WidthProperty, (_, _) => Position());
        // Under the veil, so it dims with the rest of the board while folding.
        var children = board.Layers.Board.Children;
        children.Insert(children.IndexOf(board.Layers.Veil), Element);
        ApplyTheme();
        Position();
    }

    public Canvas Element => _button.Element;

    public bool Visible => Element.Visibility == Visibility.Visible && Element.IsHitTestVisible;

    public string Name { get; private set; } = "Clear 0 unkept items";

    /// <summary>A click and a screen-reader invocation take the same path; stale peers do nothing.</summary>
    public void Invoke()
    {
        if (Visible && Board.State.Revealed)
        {
            Board.Actions.Clear();
        }
    }

    void Position()
    {
        Canvas.SetLeft(Element, Board.Layers.Cork.Width - BoardMetrics.FrameWidth - 8 - PrintButton.Size);
        Canvas.SetTop(Element, BoardMetrics.ElementHeight - BoardMetrics.FrameWidth - 8 - PrintButton.Size);
    }

    void ApplyTheme() => _button.ApplyTheme(Board.Theme, PrintArt.ScaleFor(Board.State.Scale));

    void Paint()
    {
        var count = Board.State.Row.Count(item => !item.Print.Kept);
        Element.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        Element.IsHitTestVisible = count > 0;
        Element.Opacity = _overButton ? 1 : _overBoard ? 0.75 : 0.3;
        ToolTipService.SetToolTip(Element, $"Clear {count} {(count == 1 ? "item" : "items")}");
        Name = $"Clear {count} unkept {(count == 1 ? "item" : "items")}";
        AutomationProperties.SetName(Element, Name);
        if (count == 0)
        {
            _overButton = false;
            _button.Reset();
        }
    }

    public override void Synced() => Paint();

    public override void Added(BoardItem item, bool animate, Flight? flight) => Paint();

    public override void Removed(BoardItem item, Removal how) => Paint();

    public override void Updated(BoardItem item, Print old) => Paint();

    public override void Revealed(RevealReason reason, bool wasRevealed) => Paint();

    public override void ThemeChanged() => ApplyTheme();

    public override void LookChanged(BoardLook look) => ApplyTheme();

    public override void Resized()
    {
        ApplyTheme();
        Position();
    }

    public override void PointerLeft()
    {
        _overBoard = _overButton = false;
        _button.Reset();
        Paint();
    }

    public override void Tucking() => PointerLeft();
}
