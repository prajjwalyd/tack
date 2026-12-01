using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Host;

/// <summary>
/// The UI thread's message loop, with no UI framework to run it: every
/// message waiting is dispatched, and then the thread sleeps in
/// <c>MsgWaitForMultipleObjectsEx</c> until Windows has something for it (a
/// message, input, or an APC, such as a file watcher's completion), so an
/// idle Tack takes no CPU at all. Runs until <see cref="Quit"/>.
/// </summary>
public static unsafe class MessageLoop
{
    /// <summary>Runs the loop on this thread until <see cref="Quit"/>; the quit's exit code.</summary>
    public static int Run()
    {
        MSG msg;
        while (true)
        {
            while (PInvoke.PeekMessage(&msg, HWND.Null, 0, 0, PEEK_MESSAGE_REMOVE_TYPE.PM_REMOVE))
            {
                if (msg.message == PInvoke.WM_QUIT)
                {
                    return (int)msg.wParam.Value;
                }
                PInvoke.TranslateMessage(&msg);
                PInvoke.DispatchMessage(&msg);
            }
            // INFINITE. Alertable, so APCs queued to this thread run; input already seen but not yet taken wakes it too.
            PInvoke.MsgWaitForMultipleObjectsEx(0, null, uint.MaxValue, QUEUE_STATUS_FLAGS.QS_ALLINPUT,
                MSG_WAIT_FOR_MULTIPLE_OBJECTS_EX_FLAGS.MWMO_ALERTABLE | MSG_WAIT_FOR_MULTIPLE_OBJECTS_EX_FLAGS.MWMO_INPUTAVAILABLE);
        }
    }

    /// <summary>Ends <see cref="Run"/> on this thread once the messages before it are dispatched.</summary>
    public static void Quit(int exitCode = 0) => PInvoke.PostQuitMessage(exitCode);
}
