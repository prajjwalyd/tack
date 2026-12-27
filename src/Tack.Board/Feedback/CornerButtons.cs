using Tack.Core.Geometry;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Words;

namespace Tack.Board.Feedback;

/// <summary>The board's two corner buttons: Update at the left while a new version is ready, the broom at the right while there are prints to clear.</summary>
sealed class CornerButtons(BoardFrame frame)
{
    /// <summary>The broom, in the right corner: Clear board.</summary>
    public CornerButton Broom { get; } = Make(frame, left: false);

    /// <summary>Update, in the left corner: opens Settings at Updates.</summary>
    public CornerButton Update { get; } = Make(frame, left: true);

    /// <summary>The broom's corner, logical px on the window.</summary>
    public LogicalRect BroomRect => BoardCorners.Box(left: false, frame.StageX, frame.Width);

    /// <summary>Update's corner, logical px on the window.</summary>
    public LogicalRect UpdateRect => BoardCorners.Box(left: true, frame.StageX, frame.Width);

    /// <summary>How far left and right a caption low on the felt may reach beside the buttons that show, logical px on the window.</summary>
    public (double From, double To) CaptionRoom => (
        Update.Shown ? UpdateRect.X + BoardCorners.Size + BoardCorners.CaptionGap : double.NegativeInfinity,
        Broom.Shown ? BroomRect.X - BoardCorners.CaptionGap : double.PositiveInfinity);

    /// <summary>The broom shows while <paramref name="unkept"/> prints are there to clear, its label saying how many.</summary>
    public void ShowBroom(int unkept) => Broom.Show(unkept > 0 ? ClearLabels.Tip(unkept) : null);

    /// <summary>The button at a point (logical px on the window), if any.</summary>
    public KeyStop? On(double x, double y) =>
        Broom.Shown && BoardCorners.On(left: false, frame.StageX, frame.Width, x, y) ? KeyStop.Clear
        : Update.Shown && BoardCorners.On(left: true, frame.StageX, frame.Width, x, y) ? KeyStop.Update
        : null;

    /// <summary>The pointer is on <paramref name="stop"/>'s button, or on neither.</summary>
    public void Pointer(KeyStop? stop)
    {
        Update.Pointer(stop == KeyStop.Update);
        Broom.Pointer(stop == KeyStop.Clear);
    }

    /// <summary>One was pressed: its label goes.</summary>
    public void HideTips()
    {
        Update.HideTip();
        Broom.HideTip();
    }

    /// <summary>The board has gone and stopped its motions.</summary>
    public void Settle()
    {
        Update.Settle();
        Broom.Settle();
    }

    static CornerButton Make(BoardFrame frame, bool left) =>
        new(frame.Scene.Board, frame.Scene.Veil, frame.Scene.Chrome.Width, frame.Kit, left);
}
