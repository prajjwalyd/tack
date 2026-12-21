using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Tack.Core.Diagnostics;
using Tack.Core.Edge;
using Tack.Core.Geometry;
using Tack.Windows.Display;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Edge;

/// <summary>
/// The edge strips' thread: its message loop, the strip windows, what the
/// pointer does on them (<see cref="StripPointer"/>), and what Windows says
/// that may leave them lost (<see cref="StripWatch"/>). Everything here runs
/// on that one thread.
/// </summary>
internal sealed unsafe class StripThread
{
    public const string ClassName = "TackEdgeStrip";

    /// <summary>From <see cref="EdgeStrips"/>: wParam 1 makes the strips, 0 takes them down.</summary>
    public static readonly uint EnableMessage = PInvoke.RegisterWindowMessage("Tack.EdgeStrips.Enable");

    /// <summary>From <see cref="EdgeStrips"/>: wParam 1 hears full-screen apps open and close, 0 no longer.</summary>
    public static readonly uint FullScreenMessage = PInvoke.RegisterWindowMessage("Tack.EdgeStrips.FullScreen");

    [ThreadStatic]
    static StripThread? t_current;

    readonly Action<EdgeEvent> _onEvent;
    readonly HINSTANCE _instance;
    readonly StripWatch _watch;
    readonly List<StripWindow> _strips = [];

    /// <summary>Every strip's drop target, as the COM object OLE is given.</summary>
    readonly void* _dropTarget;

    /// <summary>Zones whose strip Windows would not make: not tried again until the displays change or the strips are made afresh.</summary>
    readonly HashSet<Rect> _failed = [];
    bool _enabled;

    /// <summary>The strips are being made or taken down: what that does to them, or a notice heard meanwhile, is not looked at now.</summary>
    bool _relaying;

    StripThread(Action<EdgeEvent> onEvent, HINSTANCE instance, StripWatch watch)
    {
        (_onEvent, _instance, _watch) = (onEvent, instance, watch);
        Pointer = new StripPointer(Emit);
        _dropTarget = ComInterfaceMarshaller<IOleDropTarget>.ConvertToUnmanaged(new StripDropTarget(Emit));
    }

    /// <summary>The strips' state on this thread; null on any other.</summary>
    public static StripThread? Current => t_current;

    public StripPointer Pointer { get; }

    /// <summary>The thread's body: sets up, reports its id through <paramref name="started"/>, and loops until WM_QUIT.</summary>
    public static void Run(Action<EdgeEvent> onEvent, TaskCompletionSource<uint> started)
    {
        HINSTANCE instance;
        StripWatch watch;
        try
        {
            (instance, watch) = Setup();
        }
        catch (ExternalException e)
        {
            started.SetException(e);
            return;
        }
        var self = new StripThread(onEvent, instance, watch);
        t_current = self;
        MSG msg;
        // Makes the thread's queue, so it can be posted to.
        PInvoke.PeekMessage(&msg, HWND.Null, PInvoke.WM_USER, PInvoke.WM_USER, PEEK_MESSAGE_REMOVE_TYPE.PM_NOREMOVE);
        started.SetResult(PInvoke.GetCurrentThreadId());
        try
        {
            self.Loop();
        }
        finally
        {
            self._enabled = false;
            self.Relayout();
            watch.Dispose();
            ComInterfaceMarshaller<IOleDropTarget>.Free(self._dropTarget);
            t_current = null;
            fixed (char* name = ClassName)
            {
                PInvoke.UnregisterClass(name, instance);
            }
            PInvoke.OleUninitialize();
        }
    }

    /// <summary>
    /// Windows said something that may have left the strips lost: they are
    /// looked at, made again if they no longer match the monitors (less one
    /// where a full-screen app is in front) or a window is no longer as it was
    /// made, and put back on top when another window came to the front or a
    /// full-screen app opened or closed. The poller hears of those two as well.
    /// </summary>
    public void Heard(EdgeNotice notice)
    {
        if (_relaying)
        {
            // A hook's callback can come in while a window is being made: looked at once that is done.
            _watch.Post(notice);
            return;
        }
        if (notice == EdgeNotice.DisplaysChanged)
        {
            _failed.Clear();
        }
        var raises = StripUpkeep.Raises(notice);
        if (notice == EdgeNotice.ForegroundChanged)
        {
            // Read as the hook tells it, while the button of a click that brought the window forward is still down.
            Emit(Input.Pointer.ClickingOffTaskbar() ? EdgeEvent.Clicked : EdgeEvent.Foreground);
        }
        else if (raises)
        {
            Emit(EdgeEvent.FullScreen);
        }
        Relayout();
        if (raises)
        {
            // None is left on a monitor where a full-screen app is in front.
            foreach (var strip in _strips)
            {
                strip.Raise();
            }
        }
    }

    void Loop()
    {
        MSG msg;
        while (PInvoke.GetMessage(&msg, HWND.Null, 0, 0).Value > 0)
        {
            if (!msg.hwnd.IsNull)
            {
                PInvoke.DispatchMessage(&msg);
            }
            else if (msg.message == EnableMessage)
            {
                _enabled = msg.wParam.Value != 0;
                _failed.Clear();
                Relayout();
            }
            else if (msg.message == FullScreenMessage)
            {
                _watch.HearsFullScreen = msg.wParam.Value != 0;
            }
        }
    }

    static (HINSTANCE, StripWatch) Setup()
    {
        Marshal.ThrowExceptionForHR(PInvoke.OleInitialize(null).Value);
        HINSTANCE instance = PInvoke.GetModuleHandle((PCWSTR)null);
        fixed (char* name = ClassName)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = instance,
                hCursor = PInvoke.LoadCursor(HINSTANCE.Null, PInvoke.IDC_ARROW),
                hbrBackground = (HBRUSH)(nint)PInvoke.GetStockObject(GET_STOCK_OBJECT_FLAGS.BLACK_BRUSH),
                lpszClassName = name,
            };
            if (PInvoke.RegisterClassEx(&windowClass) == 0)
            {
                var error = new Win32Exception();
                PInvoke.OleUninitialize();
                throw error;
            }
            try
            {
                return (instance, StripWatch.Start(instance));
            }
            catch (ExternalException)
            {
                PInvoke.UnregisterClass(name, instance);
                PInvoke.OleUninitialize();
                throw;
            }
        }
    }

    /// <summary>
    /// Makes the strips match the monitors (none when not enabled); leaves them
    /// alone if they already do and every window is still as it was made. A
    /// monitor added or removed, a resolution or DPI change: the zones move.
    /// </summary>
    void Relayout()
    {
        // None on a monitor where a full-screen app is in front: a strip there would sit over it.
        var fullScreen = _enabled ? Monitors.FullScreenMonitor() : null;
        var zones = _enabled
            ? Monitors.All().Where(m => m != fullScreen).Select(m => EdgeZone.Of(m, EdgeZone.Thickness)).OrderBy(z => z.X).ThenBy(z => z.Y).ToList()
            : [];
        if (!StripUpkeep.Lost(zones, [.. _strips.Select(s => s.Seen())], _failed))
        {
            return;
        }
        _relaying = true;
        try
        {
            Remake(zones);
        }
        finally
        {
            _relaying = false;
        }
    }

    void Remake(List<Rect> zones)
    {
        foreach (var strip in _strips)
        {
            strip.Destroy();
        }
        _strips.Clear();
        // Gone with its window, so it is not on a strip any more.
        Pointer.Forget();
        foreach (var zone in zones)
        {
            try
            {
                _strips.Add(StripWindow.Make(zone, _instance, _dropTarget));
                _failed.Remove(zone);
            }
            catch (ExternalException e)
            {
                _failed.Add(zone);
                DevTrace.Write($"cannot make an edge strip at {zone}: {e.Message}");
            }
        }
    }

    /// <summary>Tells the poller; an exception must never unwind into Windows.</summary>
    void Emit(EdgeEvent edgeEvent)
    {
        try
        {
            _onEvent(edgeEvent);
        }
        catch (Exception e)
        {
            DevTrace.Write($"edge strips: telling {edgeEvent} failed: {e}");
        }
    }

    /// <summary>The window moved, changed size or was hidden; a change of z-order alone is not looked at here.</summary>
    static bool Displaced(WINDOWPOS* position) => position != null
        && ((position->flags & (SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE))
            != (SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE)
            || position->flags.HasFlag(SET_WINDOW_POS_FLAGS.SWP_HIDEWINDOW));

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    static LRESULT WndProc(HWND hwnd, uint message, WPARAM wParam, LPARAM lParam)
    {
        switch (message)
        {
            case PInvoke.WM_MOUSEACTIVATE:
                return (LRESULT)(nint)PInvoke.MA_NOACTIVATE;
            case PInvoke.WM_MOUSEMOVE:
                t_current?.Pointer.Arrive(hwnd);
                break;
            case PInvoke.WM_TIMER when wParam.Value == StripPointer.LeaveTimer:
                t_current?.Pointer.CheckLeave(hwnd);
                break;
            case PInvoke.WM_DPICHANGED:
                t_current?._watch.Post(EdgeNotice.DisplaysChanged);
                return default;
            // Not while the strips are being made or taken down: that is this thread's own doing.
            case PInvoke.WM_WINDOWPOSCHANGED when t_current is { _relaying: false } && Displaced((WINDOWPOS*)lParam.Value):
                t_current?._watch.Post(EdgeNotice.StripMoved);
                break;
        }
        return PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
    }
}
