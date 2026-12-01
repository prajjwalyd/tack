# Measures the composition board through its harness (a Release Native AOT
# publish of src/Tack.Board.Harness): private working set idle before any
# reveal, shown, and 10 s after the board let go of everything; and the
# first, warm and cold reveals to their first commit. While shown, it also
# counts the harness's wake-ups (context switches of all its threads) over
# -WakeSeconds with nothing moving, from -WakeAfterSeconds after the reveal
# (once it has settled), and its CPU while 20 wheel notches are
# posted to the board's input window (rows that scroll only). With -Hover it
# rests the real pointer on the first print for 3 s (inside the board's own
# window, then puts it back) and reads the memory while hovered. Medians of
# interleaved runs. Keep the pointer off the top of the screen while it runs. Memory is read from outside with one NtQuerySystemInformation call
# (as Task Manager's Memory column), which never wakes the harness; the board
# is revealed and tucked by posting messages to the harness's own window, so
# it comes down on screen while this runs.
#
# ./scripts/dev/measure-board.ps1 -Exe <published Tack.Board.Harness.exe> -Prints 8,45 -Runs 3
param(
    [Parameter(Mandatory)] [string]$Exe,
    [int[]]$Prints = @(8, 45),
    [int]$Runs = 3,
    [int]$IdleSeconds = 10,
    [int]$ReleasedSeconds = 10,
    [int]$WakeSeconds = 20,
    [int]$WakeAfterSeconds = 5,
    [switch]$Hover,
    # More of the harness's options, as one string ("--reduced", say).
    [string]$HarnessArgs = ""
)
$ErrorActionPreference = "Stop"
if (-not ('TackBoardStats' -as [type])) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class TackBoardStats {
    [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string c, string n);
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] static extern bool GetPhysicalCursorPos(out Point p);
    [DllImport("user32.dll")] static extern bool SetPhysicalCursorPos(int x, int y);
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }

    // Puts the real pointer at (dx, dy) physical px into the window; returns where it was.
    public static Point PointerInto(IntPtr window, int dx, int dy) {
        IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try {
            Point was; GetPhysicalCursorPos(out was);
            Rect r; GetWindowRect(window, out r);
            SetPhysicalCursorPos(r.L + dx, r.T + dy);
            return was;
        } finally { SetThreadDpiAwarenessContext(old); }
    }
    public static void PointerBack(Point p) { SetPhysicalCursorPos(p.X, p.Y); }

    // The process's CPU time in 100 ns, then each thread's id and context switches.
    public static long[] Activity(int pid) {
        int len = 4 << 20;
        while (true) {
            IntPtr buf = Marshal.AllocHGlobal(len);
            try {
                int ret;
                int st = NtQuerySystemInformation(5, buf, len, out ret);
                if (st == unchecked((int)0xC0000004)) { len *= 2; continue; }
                if (st != 0) throw new Exception("NtQuerySystemInformation " + st.ToString("x"));
                long off = 0;
                while (true) {
                    IntPtr p = new IntPtr(buf.ToInt64() + off);
                    int next = Marshal.ReadInt32(p, 0);
                    if (Marshal.ReadInt64(p, 0x50) == pid) {
                        int threads = Marshal.ReadInt32(p, 4);
                        long[] result = new long[1 + 2 * threads];
                        result[0] = Marshal.ReadInt64(p, 0x28) + Marshal.ReadInt64(p, 0x30);
                        for (int i = 0; i < threads; i++) {
                            result[1 + 2 * i] = Marshal.ReadInt64(p, 0x100 + i * 0x50 + 0x30);
                            result[2 + 2 * i] = (uint)Marshal.ReadInt32(p, 0x100 + i * 0x50 + 0x40);
                        }
                        return result;
                    }
                    if (next == 0) return null;
                    off += next;
                }
            } finally { Marshal.FreeHGlobal(buf); }
        }
    }
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buf, int len, out int ret);

    // The private working set (bytes) and thread count of one process, from SystemProcessInformation.
    public static long[] Of(int pid) {
        int len = 4 << 20;
        while (true) {
            IntPtr buf = Marshal.AllocHGlobal(len);
            try {
                int ret;
                int st = NtQuerySystemInformation(5, buf, len, out ret);
                if (st == unchecked((int)0xC0000004)) { len *= 2; continue; }
                if (st != 0) throw new Exception("NtQuerySystemInformation " + st.ToString("x"));
                long off = 0;
                while (true) {
                    IntPtr p = new IntPtr(buf.ToInt64() + off);
                    int next = Marshal.ReadInt32(p, 0);
                    if (Marshal.ReadInt64(p, 0x50) == pid) return new long[] { Marshal.ReadInt64(p, 0x08), Marshal.ReadInt32(p, 4) };
                    if (next == 0) return null;
                    off += next;
                }
            } finally { Marshal.FreeHGlobal(buf); }
        }
    }
}
'@
}
$WmApp = 0x8000
$Commands = @{ Reveal = 1; Tuck = 2; EndGrace = 3; Quit = 6 }

# The harness logs its window's handle: FindWindow cannot see it from every shell (another desktop, a sandbox).
$script:Window = [IntPtr]::Zero
function Send([string]$command) {
    [void][TackBoardStats]::PostMessageW($script:Window, $WmApp + $Commands[$command], [IntPtr]::Zero, [IntPtr]::Zero)
}
function MB([int]$id) { [math]::Round(([TackBoardStats]::Of($id))[0] / 1MB, 2) }
function WaitFor([string]$log, [string]$pattern, [int]$ms = 15000) {
    $deadline = (Get-Date).AddMilliseconds($ms)
    while ((Get-Date) -lt $deadline) {
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern $pattern -Quiet)) { return }
        Start-Sleep -Milliseconds 100
    }
    throw "the harness never logged '$pattern'"
}
function CommitMs([string]$log, [string]$kind) {
    $line = Select-String -Path $log -Pattern "^\S+ commit kind=$kind ms=([\d.]+)" | Select-Object -Last 1
    [double]$line.Matches[0].Groups[1].Value
}
# Context switches between two readings: each thread's own, a thread born since counted whole.
function Wakes([long[]]$before, [long[]]$after) {
    $was = @{}
    for ($i = 1; $i -lt $before.Length; $i += 2) { $was[$before[$i]] = $before[$i + 1] }
    $sum = 0
    for ($i = 1; $i -lt $after.Length; $i += 2) { $sum += $after[$i + 1] - $(if ($was.ContainsKey($after[$i])) { $was[$after[$i]] } else { 0 }) }
    $sum
}
function Median([double[]]$xs) {
    $s = @($xs | Sort-Object)
    if ($s.Count % 2) { $s[[math]::Floor($s.Count / 2)] } else { ($s[$s.Count / 2 - 1] + $s[$s.Count / 2]) / 2 }
}

$results = @()
for ($run = 1; $run -le $Runs; $run++) {
    foreach ($count in $Prints) {
        $log = Join-Path ([IO.Path]::GetTempPath()) "tack-measure-board-$([guid]::NewGuid().ToString('N')).log"
        # A long grace, so only this script ends it.
        $process = Start-Process $Exe -ArgumentList "--prints $count --grace-ms 3600000 $HarnessArgs --log `"$log`"" -PassThru
        try {
            WaitFor $log "window: 0x"
            $handle = (Select-String -Path $log -Pattern "window: 0x([0-9a-f]+)").Matches[0].Groups[1].Value
            $script:Window = [IntPtr][Convert]::ToInt64($handle, 16)
            Start-Sleep -Seconds $IdleSeconds
            $idle = MB $process.Id
            Send Reveal; WaitFor $log "prints kind=first"; Start-Sleep -Seconds 3
            $shown = MB $process.Id
            # Nothing moves once the reveal has settled: every context switch from here is a wake-up.
            Start-Sleep -Milliseconds ([math]::Max(0, ($WakeAfterSeconds - 3) * 1000))
            $before = [TackBoardStats]::Activity($process.Id); Start-Sleep -Seconds $WakeSeconds
            $wakes = Wakes $before ([TackBoardStats]::Activity($process.Id))
            $inputWindow = [TackBoardStats]::FindWindowW("TackBoardInput", [NullString]::Value)
            $scrollCpu = $null
            if ($count -gt 12) {
                $before = [TackBoardStats]::Activity($process.Id); $clock = [Diagnostics.Stopwatch]::StartNew()
                for ($i = 0; $i -lt 20; $i++) {
                    $delta = if ($i % 10 -lt 5) { -120 } else { 120 }
                    [void][TackBoardStats]::PostMessageW($inputWindow, 0x020A, [IntPtr](($delta -band 0xFFFF) -shl 16), [IntPtr]::Zero)
                    Start-Sleep -Milliseconds 150
                }
                Start-Sleep -Seconds 1
                $cpu = (([TackBoardStats]::Activity($process.Id))[0] - $before[0]) / 1e4
                $scrollCpu = [math]::Round(100 * $cpu / $clock.Elapsed.TotalMilliseconds, 2)
            }
            $hovered = $null
            if ($Hover) {
                $rect = (Select-String -Path $log -Pattern "board rect Rect \{ X = (\d+), Y = \d+, W = \d+, H = (\d+)").Matches[0].Groups
                $scale = [int]$rect[2].Value / 158
                $board = [TackBoardStats]::FindWindowW("TackCompositionBoard", [NullString]::Value)
                $was = [TackBoardStats]::PointerInto($board, [int]$rect[1].Value + [int](82 * $scale), [int](53 * $scale))
                try { Start-Sleep -Seconds 3; $hovered = MB $process.Id } finally { [TackBoardStats]::PointerBack($was) }
            }
            Send Tuck; Start-Sleep -Seconds 1
            Send Reveal; WaitFor $log "commit kind=warm"; Start-Sleep -Seconds 1
            Send Tuck; Start-Sleep -Seconds 1
            Send EndGrace; WaitFor $log "state: Cold"; Start-Sleep -Seconds $ReleasedSeconds
            $released = MB $process.Id
            Send Reveal; WaitFor $log "commit kind=cold"; Start-Sleep -Seconds 1
            $results += [pscustomobject]@{
                Run = $run; Prints = $count; IdleMB = $idle; ShownMB = $shown; HoverMB = $hovered; Wakes = $wakes; ScrollCpuPct = $scrollCpu; ReleasedMB = $released
                FirstMs = CommitMs $log first; WarmMs = CommitMs $log warm; ColdMs = CommitMs $log cold
            }
            Send Quit
            [void]$process.WaitForExit(5000)
        }
        finally {
            if (-not $process.HasExited) { $process.Kill() }
            Remove-Item $log -ErrorAction SilentlyContinue
        }
    }
}
$results | Format-Table -AutoSize | Out-Host
foreach ($count in $Prints) {
    $set = $results | Where-Object Prints -eq $count
    [pscustomobject]@{
        Prints = $count
        IdleMB = Median ($set.IdleMB); ShownMB = Median ($set.ShownMB); ReleasedMB = Median ($set.ReleasedMB)
        HoverMB = if ($Hover) { Median ($set.HoverMB) } else { $null }
        Wakes = Median ($set.Wakes); ScrollCpuPct = if ($count -gt 12) { Median ($set.ScrollCpuPct) } else { $null }
        FirstCommitMs = Median ($set.FirstMs); WarmCommitMs = Median ($set.WarmMs); ColdCommitMs = Median ($set.ColdMs)
    }
}
