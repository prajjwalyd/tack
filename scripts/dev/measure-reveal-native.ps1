# What measure-reveal.ps1 reads Tack with, from outside its process: one
# NtQuerySystemInformation call gives the private working set (Task
# Manager's Memory column), the CPU time and cycles, the threads and each
# thread's context switches, so reading never wakes Tack; GetLastInputInfo
# says whether the mouse or keyboard was used meanwhile; one screen pixel,
# read with GetPixel, says when the board first shows. Dot-source it.
if (-not ('TackReveal.Native' -as [type])) {
    Add-Type @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace TackReveal {
public static class Native {
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buf, int len, out int ret);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr p, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    /// The primary screen's width in physical px: GetPixel reads physical px, so this process stops being scaled first.
    public static int ScreenWidth() { SetProcessDPIAware(); return GetSystemMetrics(0); }

    public static bool Post(IntPtr h, uint m, IntPtr w) { return PostMessageW(h, m, w, IntPtr.Zero); }

    /// The top-level window of class cls that process pid owns.
    public static IntPtr WindowOf(int pid, string cls) {
        IntPtr h = IntPtr.Zero;
        while ((h = FindWindowExW(IntPtr.Zero, h, cls, null)) != IntPtr.Zero) {
            uint owner; GetWindowThreadProcessId(h, out owner);
            if (owner == pid) return h;
        }
        return IntPtr.Zero;
    }

    /// Posts the message and returns the ms until the pixel changes, or -1.
    public static double Probe(IntPtr h, uint m, IntPtr w, int x, int y, int timeoutMs) {
        IntPtr dc = GetDC(IntPtr.Zero);
        try {
            uint baseline = GetPixel(dc, x, y);
            var clock = Stopwatch.StartNew();
            PostMessageW(h, m, w, IntPtr.Zero);
            while (clock.ElapsedMilliseconds < timeoutMs) {
                if (GetPixel(dc, x, y) != baseline) return Math.Round(clock.Elapsed.TotalMilliseconds, 1);
            }
            return -1;
        } finally { ReleaseDC(IntPtr.Zero, dc); }
    }

    /// Starts exe and returns the ms until it shows a visible top-level window, or -1.
    public static double StartToVisible(string exe, int timeoutMs) {
        var clock = Stopwatch.StartNew();
        var p = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(exe) });
        while (clock.ElapsedMilliseconds < timeoutMs) {
            bool shown = false;
            EnumWindows((h, l) => { uint owner; GetWindowThreadProcessId(h, out owner); if (owner == p.Id && IsWindowVisible(h)) { shown = true; return false; } return true; }, IntPtr.Zero);
            if (shown) return Math.Round(clock.Elapsed.TotalMilliseconds, 1);
            System.Threading.Thread.Sleep(5);
        }
        return -1;
    }

    static IntPtr Snapshot(out IntPtr buffer) {
        int len = 4 << 20;
        while (true) {
            buffer = Marshal.AllocHGlobal(len);
            int ret;
            int st = NtQuerySystemInformation(5, buffer, len, out ret);
            if (st == unchecked((int)0xC0000004)) { Marshal.FreeHGlobal(buffer); len *= 2; continue; }
            if (st != 0) { Marshal.FreeHGlobal(buffer); throw new Exception("NtQuerySystemInformation " + st.ToString("x")); }
            return buffer;
        }
    }

    /// The process's SYSTEM_PROCESS_INFORMATION entry in a snapshot, or zero.
    static IntPtr Entry(IntPtr buffer, int pid) {
        long off = 0;
        while (true) {
            IntPtr p = new IntPtr(buffer.ToInt64() + off);
            int next = Marshal.ReadInt32(p, 0);
            if (Marshal.ReadInt64(p, 0x50) == pid) return p;
            if (next == 0) return IntPtr.Zero;
            off += next;
        }
    }

    public static double PrivateWs(int pid) {
        IntPtr buffer; Snapshot(out buffer);
        try { IntPtr p = Entry(buffer, pid); return p == IntPtr.Zero ? -1 : Math.Round(Marshal.ReadInt64(p, 0x08) / 1048576.0, 2); }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public static int ThreadCount(int pid) {
        IntPtr buffer; Snapshot(out buffer);
        try { IntPtr p = Entry(buffer, pid); return p == IntPtr.Zero ? -1 : Marshal.ReadInt32(p, 4); }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    static Dictionary<long, long> Switches(int pid) {
        var map = new Dictionary<long, long>();
        IntPtr buffer; Snapshot(out buffer);
        try {
            IntPtr p = Entry(buffer, pid);
            if (p == IntPtr.Zero) return map;
            int threads = Marshal.ReadInt32(p, 4);
            for (int t = 0; t < threads; t++) map[Marshal.ReadInt64(p, 0x100 + t * 0x50 + 0x30)] = (uint)Marshal.ReadInt32(p, 0x100 + t * 0x50 + 0x40);
            return map;
        } finally { Marshal.FreeHGlobal(buffer); }
    }

    /// The process's CPU time (user and kernel, in 100 ns ticks, as the scheduler counts it) and its cycles.
    static long[] Cpu(int pid) {
        IntPtr buffer; Snapshot(out buffer);
        try {
            IntPtr p = Entry(buffer, pid);
            return p == IntPtr.Zero ? new long[] { 0, 0 } : new long[] { Marshal.ReadInt64(p, 0x28) + Marshal.ReadInt64(p, 0x30), Marshal.ReadInt64(p, 0x18) };
        } finally { Marshal.FreeHGlobal(buffer); }
    }

    /// Over ms: context switches summed over the threads alive at both ends, how many of them switched at
    /// all, the most one thread switched, each thread's name and count (largest first), and the CPU time and cycles spent.
    public static Activity WakeUps(int pid, int ms) {
        var input = LastInput();
        var before = Switches(pid);
        var cpu = Cpu(pid);
        System.Threading.Thread.Sleep(ms);
        var after = Switches(pid);
        var cpuAfter = Cpu(pid);
        var disturbed = LastInput() != input;
        var each = new List<KeyValuePair<long, long>>();
        foreach (var t in after) {
            long was;
            if (before.TryGetValue(t.Key, out was) && t.Value > was) each.Add(new KeyValuePair<long, long>(t.Key, t.Value - was));
        }
        each.Sort((a, b) => b.Value.CompareTo(a.Value));
        long total = 0;
        var named = new List<string>();
        foreach (var n in each) { total += n.Value; named.Add(ThreadName(n.Key) + " " + n.Value); }
        return new Activity {
            Total = total, Woke = each.Count, Most = each.Count > 0 ? each[0].Value : 0, PerThread = string.Join(", ", named),
            CpuMs = (cpuAfter[0] - cpu[0]) / 10000.0, Mcycles = Math.Round((cpuAfter[1] - cpu[1]) / 1e6, 1),
            Input = disturbed,
        };
    }

    [DllImport("kernel32.dll")] static extern IntPtr OpenThread(uint access, bool inherit, uint id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern int GetThreadDescription(IntPtr thread, out IntPtr description);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

    /// The name a thread was given (SetThreadDescription, as .NET names its threads), or its id: read without waking it.
    static string ThreadName(long tid) {
        IntPtr thread = OpenThread(0x0800, false, (uint)tid);
        if (thread == IntPtr.Zero) return "#" + tid;
        try {
            IntPtr text;
            if (GetThreadDescription(thread, out text) < 0) return "#" + tid;
            try { var name = Marshal.PtrToStringUni(text); return string.IsNullOrEmpty(name) ? "#" + tid : name; }
            finally { LocalFree(text); }
        } finally { CloseHandle(thread); }
    }

    [StructLayout(LayoutKind.Sequential)] struct LastInputInfo { public uint Size, Time; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInputInfo info);

    /// When the user last touched the mouse or keyboard (any app): a measurement it changed during was disturbed.
    static uint LastInput() { var info = new LastInputInfo { Size = 8 }; GetLastInputInfo(ref info); return info.Time; }

    /// Whether the process shows a board window: the composition board's, or the XAML board's (a WinUI window).
    public static bool BoardShown(int pid) {
        foreach (var cls in new[] { "TackCompositionBoard", "WinUIDesktopWin32WindowClass" }) {
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowExW(IntPtr.Zero, h, cls, null)) != IntPtr.Zero) {
                uint owner; GetWindowThreadProcessId(h, out owner);
                if (owner == pid && IsWindowVisible(h)) return true;
            }
        }
        return false;
    }
}

/// What a process did over a stretch of time, read from outside it, and whether the user did anything meanwhile.
public sealed class Activity {
    public long Total, Woke, Most;
    public string PerThread;
    public double CpuMs, Mcycles;
    public bool Input;
}
}
'@
}
