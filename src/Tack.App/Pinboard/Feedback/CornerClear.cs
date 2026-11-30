using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Tack.App.Pinboard.Model;
using Tack.App.Pinboard.Contract;
using Tack.Core.Pinboard;
using Tack.Core.Prints;
using Tack.Core.Reveal;

namespace Tack.App.Pinboard.Feedback;

/// <summary>The counted corner action; follows live unkept prints without adding layout height.</summary>
sealed class CornerClear : BoardPart
{
    bool _overBoard;
    bool _overButton;

    public CornerClear(BoardContext board) : base(board)
    {
        var button = board.Layers.ClearButton;
        button.Click += (_, _) => board.Actions.Clear();
        board.Layers.Board.PointerEntered += (_, _) => { _overBoard = true; Paint(); };
        board.Layers.Board.PointerExited += (_, _) => { _overBoard = false; Paint(); };
        button.PointerEntered += (_, _) => { _overButton = true; Paint(); };
        button.PointerExited += (_, _) => { _overButton = false; Paint(); };
        board.Layers.Cork.RegisterPropertyChangedCallback(FrameworkElement.WidthProperty, (_, _) => Position());
        Position();
    }

    void Position() => Canvas.SetLeft(Board.Layers.ClearButton,
        Board.Layers.Cork.Width - BoardMetrics.FrameWidth - 8 - Board.Layers.ClearButton.Width);

    void Paint()
    {
        var count = Board.State.Row.Count(item => !item.Print.Kept);
        var button = Board.Layers.ClearButton;
        button.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        button.Opacity = _overButton ? 1 : _overBoard ? 0.75 : 0.3;
        ToolTipService.SetToolTip(button, $"Clear {count} {(count == 1 ? "item" : "items")}");
        AutomationProperties.SetName(button, $"Clear {count} unkept {(count == 1 ? "print" : "prints")}");
    }

    public override void Synced() => Paint();

    public override void Added(BoardItem item, bool animate, Flight? flight) => Paint();

    public override void Removed(BoardItem item, Removal how) => Paint();

    public override void Updated(BoardItem item, Print old) => Paint();

    public override void Revealed(RevealReason reason, bool wasRevealed) => Paint();

    public override void PointerLeft()
    {
        _overBoard = _overButton = false;
        Paint();
    }

    public override void Tucking() => PointerLeft();
}
