using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Tack.Core.Diagnostics;
using Tack.Core.Geometry;
using Tack.Windows.Display;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.Ole;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Edge;

/// <summary>
/// The edge strips' thread: its message loop, the strip windows, and what the
/// pointer does on them (<see cref="StripPointer"/>). Everything here runs on
/// that one thread.
/// </summary>
internal sealed unsafe class StripThread
{
    public const string ClassName = "TackEdgeStrip";

    /// <summary>From <see cref="EdgeStrips"/>: wParam 1 makes the strips, 0 takes them down.</summary>
    public static readonly uint EnableMessage = PInvoke.RegisterWindowMessage("Tack.EdgeStrips.Enable");

    /// <summary>A strip may have moved, or the monitors changed: check the strips against both.</summary>
    static readonly uint s_relayoutMessage = PInvoke.RegisterWindowMessage("Tack.EdgeStrips.Relayout");

    [ThreadStatic]
    static StripThread? t_current;

    readonly Action<EdgeEvent> _onEvent;
    readonly HINSTANCE _instance;
    readonly List<StripWindow> _strips = [];

    /// <summary>Every strip's drop target, as the COM object OLE is given.</summary>
    readonly void* _dropTarget;
    bool _enabled;

    /// <summary>What can leave the strips lost while the board sits tucked; null if it could not start.</summary>
    StripWatch? _watch;

    StripThread(Action<EdgeEvent> onEvent, HINSTANCE instance)
    {
        (_onEvent, _instance) = (onEvent, instance);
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
        try
        {
            instance = Setup();
        }
        catch (ExternalException e)
        {
            started.SetException(e);
            return;
        }
        var self = new StripThread(onEvent, instance);
        t_current = self;
        try
        {
            self._watch = StripWatch.Start(instance, self.Raise, () => self.Relayout(remake: true));
        }
        catch (ExternalException e)
        {
            DevTrace.Write($"edge strips: nothing watches for display, session or foreground changes: {e.Message}");
        }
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
            self._watch?.Dispose();
            ComInterfaceMarshaller<IOleDropTarget>.Free(self._dropTarget);
            t_current = null;
            fixed (char* name = ClassName)
            {
                PInvoke.UnregisterClass(name, instance);
            }
            PInvoke.OleUninitialize();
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
                continue;
            }
            if (msg.message == EnableMessage)
            {
                _enabled = msg.wParam.Value != 0;
            }
            else if (msg.message != s_relayoutMessage)
            {
                continue;
            }
            Relayout();
        }
    }

    static HINSTANCE Setup()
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
        }
        return instance;
    }

    /// <summary>
    /// Makes the strips match the monitors (none when not enabled); leaves them
    /// alone if they already do and every window is still as it was made. A
    /// monitor added or removed, a resolution or DPI change: the zones move.
    /// <paramref name="remake"/>: made afresh all the same (a display, session or
    /// power change, after which a window that looks right may not be).
    /// </summary>
    void Relayout(bool remake = false)
    {
        var zones = _enabled
            ? Monitors.All().Select(m => EdgeZone.Of(m, EdgeZone.Thickness)).OrderBy(z => z.X).ThenBy(z => z.Y).ToList()
            : [];
        if (!remake && _strips.Select(s => s.Zone).SequenceEqual(zones) && _strips.All(s => s.Intact()))
        {
            return;
        }
        foreach (var strip in _strips)
        {
            StripProbe.Write(remake ? "made again" : "checked", strip.Window);
            PInvoke.RevokeDragDrop(strip.Window);
            PInvoke.DestroyWindow(strip.Window);
        }
        _strips.Clear();
        // Gone with its window, so it is not on a strip any more.
        Pointer.Forget();
        foreach (var zone in zones)
        {
            try
            {
                _strips.Add(StripWindow.Make(zone, _instance, _dropTarget));
            }
            catch (ExternalException e)
            {
                DevTrace.Write($"cannot make an edge strip at {zone}: {e.Message}");
            }
        }
        // Made under the pointer (the board tucked with it at the edge, say): no
        // mouse move may come until it moves on, so it arrives now, and the
        // strip says when it leaves.
        if (_strips.FirstOrDefault(s => s.HasPointer()) is { Window.IsNull: false } under)
        {
            Pointer.Arrive(under.Window);
        }
    }

    /// <summary>
    /// Another window came to the front: the strips go back on top, as they
    /// were made. A strip that could not be made before is tried again.
    /// </summary>
    void Raise()
    {
        if (!_enabled)
        {
            return;
        }
        Relayout();
        foreach (var strip in _strips)
        {
            strip.Raise();
        }
    }

    /// <summary>Checks the strips once the message in hand is done: never rebuilt from inside a strip's own message.</summary>
    static void PostCheck() => PInvoke.PostThreadMessage(PInvoke.GetCurrentThreadId(), s_relayoutMessage, 0, 0);

    /// <summary>The window moved, changed size or was hidden; a change of z-order alone is not looked at.</summary>
    static bool Displaced(WINDOWPOS* position) => position != null
        && ((position->flags & (SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE))
            != (SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE)
            || position->flags.HasFlag(SET_WINDOW_POS_FLAGS.SWP_HIDEWINDOW));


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
            case PInvoke.WM_DISPLAYCHANGE or PInvoke.WM_DPICHANGED:
                // Not rebuilt from inside a strip's own message.
                if (t_current?._watch is { } watch)
                {
                    watch.Changed("a strip heard the displays change");
                }
                else
                {
                    PostCheck();
                }
                return default;
            case PInvoke.WM_WINDOWPOSCHANGED when Displaced((WINDOWPOS*)lParam.Value):
                // Moved or hidden, by Windows perhaps: looked at once this message is done.
                PostCheck();
                break;
        }
        return PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
    }
}
