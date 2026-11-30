# Measures the composition board through its harness (a Release Native AOT
# publish of src/Tack.Board.Harness): private working set idle before any
# reveal, shown, and 10 s after the board let go of everything; and the
# first, warm and cold reveals to their first commit. Medians of interleaved
# runs. Memory is read from outside with one NtQuerySystemInformation call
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
    [int]$ReleasedSeconds = 10
)
$ErrorActionPreference = "Stop"
if (-not ('TackBoardStats' -as [type])) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class TackBoardStats {
    [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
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
function Median([double[]]$xs) {
    $s = @($xs | Sort-Object)
    if ($s.Count % 2) { $s[[math]::Floor($s.Count / 2)] } else { ($s[$s.Count / 2 - 1] + $s[$s.Count / 2]) / 2 }
}

$results = @()
for ($run = 1; $run -le $Runs; $run++) {
    foreach ($count in $Prints) {
        $log = Join-Path ([IO.Path]::GetTempPath()) "tack-measure-board-$([guid]::NewGuid().ToString('N')).log"
        # A long grace, so only this script ends it.
        $process = Start-Process $Exe -ArgumentList "--prints $count --grace-ms 3600000 --log `"$log`"" -PassThru
        try {
            WaitFor $log "window: 0x"
            $handle = (Select-String -Path $log -Pattern "window: 0x([0-9a-f]+)").Matches[0].Groups[1].Value
            $script:Window = [IntPtr][Convert]::ToInt64($handle, 16)
            Start-Sleep -Seconds $IdleSeconds
            $idle = MB $process.Id
            Send Reveal; WaitFor $log "prints kind=first"; Start-Sleep -Seconds 3
            $shown = MB $process.Id
            Send Tuck; Start-Sleep -Seconds 1
            Send Reveal; WaitFor $log "commit kind=warm"; Start-Sleep -Seconds 1
            Send Tuck; Start-Sleep -Seconds 1
            Send EndGrace; WaitFor $log "state: Cold"; Start-Sleep -Seconds $ReleasedSeconds
            $released = MB $process.Id
            Send Reveal; WaitFor $log "commit kind=cold"; Start-Sleep -Seconds 1
            $results += [pscustomobject]@{
                Run = $run; Prints = $count; IdleMB = $idle; ShownMB = $shown; ReleasedMB = $released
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
        FirstCommitMs = Median ($set.FirstMs); WarmCommitMs = Median ($set.WarmMs); ColdCommitMs = Median ($set.ColdMs)
    }
}
