using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Tack.Windows.Tests.Edge;

/// <summary>The test process's own top-level windows of one class, and a wait for them to come right.</summary>
static unsafe class OwnWindows
{
    public static List<HWND> Of(string className)
    {
        var found = new List<(HWND Window, string Class)>();
        var handle = GCHandle.Alloc(found);
        try
        {
            PInvoke.EnumWindows(&Collect, (LPARAM)GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }
        return [.. found.Where(w => w.Class == className).Select(w => w.Window)];
    }

    public static RECT Rect(HWND hwnd)
    {
        RECT rect;
        PInvoke.GetWindowRect(hwnd, &rect);
        return rect;
    }

    /// <summary>Waits up to two seconds for <paramref name="done"/>: the strips' thread works on its own time.</summary>
    public static bool Until(Func<bool> done)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!done())
        {
            if (clock.Elapsed > TimeSpan.FromSeconds(2))
            {
                return false;
            }
            Thread.Sleep(10);
        }
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static BOOL Collect(HWND hwnd, LPARAM data)
    {
        uint pid;
        PInvoke.GetWindowThreadProcessId(hwnd, &pid);
        if (pid == Environment.ProcessId)
        {
            var name = stackalloc char[64];
            var length = PInvoke.GetClassName(hwnd, name, 64);
            ((List<(HWND, string)>)GCHandle.FromIntPtr(data).Target!).Add((hwnd, new string(name, 0, length)));
        }
        return true;
    }
}
