using Tack.Board.Interop;
using Tack.Core.Diagnostics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.System.Ole;
using Windows.Win32.UI.Shell;

namespace Tack.Board.Input;

/// <summary>
/// The shell's drop target helper: it keeps the drag's own picture (a file's
/// thumbnail from Explorer, a browser's link) following the pointer over the
/// board, as WinUI's drop target did by itself. Made for each drag that comes
/// over the board, and let go of when it leaves or drops. UI thread only.
/// </summary>
sealed unsafe class DropHelper
{
    IDropTargetHelper* _helper;

    public void Enter(nint window, nint data, long point, uint effect)
    {
        Leave();
        try
        {
            var clsid = PInvoke.CLSID_DragDropHelper;
            var iid = IDropTargetHelper.IID_Guid;
            void* helper;
            Native.Check(PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &iid, &helper).Value);
            _helper = (IDropTargetHelper*)helper;
            var at = Point(point);
            _helper->DragEnter((HWND)window, (IDataObject*)data, &at, (DROPEFFECT)effect);
        }
        catch (Exception e)
        {
            DevTrace.Write($"board: no drag picture over the board: {e.Message}");
            Native.Clear(ref _helper);
        }
    }

    public void Over(long point, uint effect)
    {
        if (_helper != null)
        {
            var at = Point(point);
            _helper->DragOver(&at, (DROPEFFECT)effect);
        }
    }

    public void Leave()
    {
        if (_helper != null)
        {
            _helper->DragLeave();
            Native.Clear(ref _helper);
        }
    }

    public void Drop(nint data, long point, uint effect)
    {
        if (_helper != null)
        {
            var at = Point(point);
            _helper->Drop((IDataObject*)data, &at, (DROPEFFECT)effect);
            Native.Clear(ref _helper);
        }
    }

    static System.Drawing.Point Point(long point) => new((int)(point & 0xFFFFFFFF), (int)(point >> 32));
}
