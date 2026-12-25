using Tack.Board.Drawing;
using Tack.Board.Hosting;
using Tack.Core.Geometry;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Words;

namespace Tack.Board.Feedback;

/// <summary>The frame's two corner buttons share their placement and one native tooltip window.</summary>
sealed class CornerButtons(BoardFrame frame) : IDisposable
{
    CornerTips? _tips;
    bool _darkTip;
    int _unkept;

    /// <summary>The broom in the felt's corner: Clear board.</summary>
    public CornerButton Broom { get; } = new(frame.Compositor, frame.Scene.Board, frame.Scene.Veil, frame.Scene.Chrome.Width, Icon.Broom);

    /// <summary>The broom shows while <paramref name="unkept"/> prints are there to clear, its tooltip saying how many.</summary>
    public void ShowBroom(int unkept)
    {
        _unkept = unkept;
        Broom.Show(unkept > 0);
        Update.Show(UpdateLabel is not null, Broom.Shown);
        PositionTips();
    }

    public CornerButton Update { get; } = new(frame.Compositor, frame.Scene.Board, frame.Scene.Veil, frame.Scene.Chrome.Width, Icon.Update);
    public string? UpdateLabel { get; private set; }

    public void ShowUpdate(string? label)
    {
        UpdateLabel = label;
        Update.Show(label is not null, Broom.Shown);
        PositionTips();
    }

    public LogicalRect BroomRect => ButtonRect(Broom);
    public LogicalRect UpdateRect => ButtonRect(Update);

    LogicalRect ButtonRect(CornerButton button) => button.At(frame.Width) is var (x, y)
        ? new LogicalRect(frame.StageX + x, y - BoardMetrics.TopHidden, BoardHits.ButtonSize, BoardHits.ButtonSize)
        : default;

    /// <summary>Follow the visible buttons as the board moves or the broom comes and goes.</summary>
    public void PositionTips()
    {
        if (_tips is null)
        {
            if (!Broom.Shown && !Update.Shown)
            {
                return;
            }
            _tips = new CornerTips(frame.Input.Handle);
            _tips.Paint(_darkTip);
        }
        var s = frame.Place.Scale;
        Rect Pixels(LogicalRect at) => new((int)Math.Floor(at.X * s), (int)Math.Floor(at.Y * s),
            (int)Math.Ceiling(at.W * s), (int)Math.Ceiling(at.H * s));
        _tips.Follow(CornerTips.Broom, Broom.Shown ? Pixels(BroomRect) : null, ClearLabels.Tip(_unkept));
        _tips.Follow(CornerTips.Update, Update.Shown ? Pixels(UpdateRect) : null, UpdateLabel ?? string.Empty);
    }

    public void PaintTips(bool dark)
    {
        _darkTip = dark;
        _tips?.Paint(dark);
    }

    public void Pop() => _tips?.Pop();

    public void Dispose() => _tips?.Dispose();
}
