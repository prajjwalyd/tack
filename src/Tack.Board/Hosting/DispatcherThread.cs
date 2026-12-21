using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.System.Com;

namespace Tack.Board.Hosting;

/// <summary>
/// Readies the UI thread for the compositor, once per thread: COM in a
/// single-threaded apartment, and a Windows.System dispatcher queue running
/// on the thread's own message loop, which the compositor needs and which
/// runs its batches' completions. About 3 ms the first time, nothing after.
/// Public for the development harness, whose UI queue runs on it.
/// </summary>
public static unsafe partial class DispatcherThread
{
    [ThreadStatic]
    static nint t_controller;

    /// <summary>The thread's dispatcher queue, made if it has none.</summary>
    public static global::Windows.System.DispatcherQueue Ensure()
    {
        if (global::Windows.System.DispatcherQueue.GetForCurrentThread() is { } queue)
        {
            return queue;
        }
        // S_FALSE (already initialised) and RPC_E_CHANGED_MODE (a host chose another apartment) both leave COM usable.
        _ = PInvoke.CoInitializeEx(null, COINIT.COINIT_APARTMENTTHREADED);
        var options = new DispatcherQueueOptions
        {
            dwSize = sizeof(DispatcherQueueOptions),
            threadType = 2, // DQTYPE_THREAD_CURRENT
            apartmentType = 0, // DQTAT_COM_NONE
        };
        Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(options, out t_controller));
        return global::Windows.System.DispatcherQueue.GetForCurrentThread()!;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DispatcherQueueOptions
    {
        public int dwSize;
        public int threadType;
        public int apartmentType;
    }

    [LibraryImport("CoreMessaging.dll")]
    private static partial int CreateDispatcherQueueController(DispatcherQueueOptions options, out nint controller);
}
