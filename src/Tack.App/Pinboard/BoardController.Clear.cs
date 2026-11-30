using Tack.App.Pinboard.Contract;
using Tack.Core.Pinboard;
using Tack.Core.Prints;

namespace Tack.App.Pinboard;

sealed partial class BoardController
{
    Dictionary<string, (double Tilt, PinColor Color)> _restoreLooks = [];

    public void Closed()
    {
        _cleanup.Stop();
        _resize.Stop();
        State.Revealed = false;
        Each(part => part.Tucking());
        _board.Timers.CancelAll();
        _board.Keyframer.CancelAll();
    }

    void Clear(IReadOnlyList<Print> prints, Action undo, Action dismiss)
    {
        var looks = new Dictionary<string, (double Tilt, PinColor Color)>();
        _restoreLooks = looks;
        var scroll = State.ScrollPosition;
        for (var n = 0; n < prints.Count; n++)
        {
            if (State.Find(prints[n].Id) is { } item)
            {
                looks[item.Id] = (item.Tilt, item.PinColor);
                item.ClearDelayMs = n * 70;
                Remove(item.Id, Removal.Clear);
            }
        }
        _board.Parts.NoticePill.Cleared(prints.Count, () =>
        {
            undo();
            _board.Queue.TryEnqueue(() =>
            {
                _board.Parts.Row.FlushOrder();
                _board.Parts.Row.Layout(instant: true);
                _board.Parts.Scroller.ScrollTo(scroll);
                _board.Parts.Announcer.Say($"Restored {prints.Count} {(prints.Count == 1 ? "print" : "prints")}");
            });
        }, () =>
        {
            dismiss();
            looks.Clear();
        });
    }
}
