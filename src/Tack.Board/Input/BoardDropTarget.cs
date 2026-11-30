using System.Runtime.InteropServices.Marshalling;
using Tack.Core.Diagnostics;

namespace Tack.Board.Input;

/// <summary>
/// The board's drop target as OLE calls it, on the UI thread: each call is
/// handed to <see cref="BoardDrop"/>, and nothing it throws ever reaches OLE.
/// </summary>
[GeneratedComClass]
internal sealed partial class BoardDropTarget(BoardDrop drop) : IOleDropTarget
{
    const int Ok = 0;

    public int DragEnter(nint data, uint keys, long point, ref uint effect)
    {
        var offered = effect;
        effect = Safe(() => drop.Enter(data, point, offered));
        return Ok;
    }

    public int DragOver(uint keys, long point, ref uint effect)
    {
        var offered = effect;
        effect = Safe(() => drop.Over(point, offered));
        return Ok;
    }

    public int DragLeave()
    {
        Safe(() =>
        {
            drop.Leave();
            return 0u;
        });
        return Ok;
    }

    public int Drop(nint data, uint keys, long point, ref uint effect)
    {
        var offered = effect;
        effect = Safe(() => drop.Dropped(data, point, offered));
        return Ok;
    }

    static uint Safe(Func<uint> call)
    {
        try
        {
            return call();
        }
        catch (Exception e)
        {
            DevTrace.Write($"board: a drop failed: {e}");
            return 0;
        }
    }
}
