# Brings the composition board (through its harness) down and sends it up
# again and again, as a hand at the screen's edge does in a hurry, and says
# whether it ever jumped: the harness reads how far down the board reaches,
# frame by frame, off a column of its own windows over a grey curtain, and a
# one-frame flash (the board leaping down and gone again at the next frame)
# is counted. The board's window comes down at the top of the screen for
# about ten seconds; nothing else on the screen is read. A synthetic board
# in memory: nothing of the real Tack or its development data is used.
#
# Another window over the top of the screen meanwhile (another board, say)
# is read too: a run that says so ("covered") must be run again.
#
# -Options are the harness's own, e.g. "--slide", "--reduced", "--speed", "slow".
param(
    [string[]]$Options = @(),
    [string]$Harness = (Get-ChildItem "$PSScriptRoot\..\..\src\Tack.Board.Harness\bin" -Recurse -Filter Tack.Board.Harness.exe |
        Where-Object { $_.FullName -match '\\Debug\\' -and $_.FullName -notmatch '\\native\\' } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName,
    [string]$Log = "$env:TEMP\tack-stress-reveal.log"
)
$ErrorActionPreference = "Stop"
Add-Type -Namespace TackStress -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr hwnd, uint message, IntPtr w, IntPtr l);
'@
# The harness's messages (HarnessWindow.Command, from WM_APP + 1).
$reveal, $quit, $stress = 0x8001, 0x8006, 0x801C
$Log = [IO.Path]::GetFullPath($Log)
Remove-Item -LiteralPath $Log -ErrorAction SilentlyContinue
# Tray reveals leave the keyboard alone; muted, nothing is heard.
$arguments = @("--log", "`"$Log`"", "--tray", "--mute") + $Options
$process = Start-Process $Harness -ArgumentList $arguments -PassThru
try {
    $window = [IntPtr]::Zero
    $deadline = (Get-Date).AddSeconds(20)
    while ($window -eq [IntPtr]::Zero -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 200
        $line = if (Test-Path -LiteralPath $Log) { Select-String -LiteralPath $Log -Pattern 'window: 0x([0-9a-f]+)' | Select-Object -First 1 }
        if ($line) { $window = [IntPtr][Convert]::ToInt64($line.Matches[0].Groups[1].Value, 16) }
    }
    if ($window -eq [IntPtr]::Zero) { throw "the harness never made its window" }
    [void][TackStress.Native]::PostMessageW($window, $reveal, [IntPtr]::Zero, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 2500
    [void][TackStress.Native]::PostMessageW($window, $stress, [IntPtr]::Zero, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 9500
    [void][TackStress.Native]::PostMessageW($window, $quit, [IntPtr]::Zero, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 800
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
}

# Each change of reach, in order; the first is the curtain still being drawn.
$samples = @(Select-String -LiteralPath $Log -Pattern 'probe: reach=(\d+) at=([\d.]+)' | Select-Object -Skip 1 |
    ForEach-Object { [pscustomobject]@{ Reach = [int]$_.Matches[0].Groups[1].Value; At = [double]$_.Matches[0].Groups[2].Value } })
$flashes = for ($i = 1; $i -lt $samples.Count - 1; $i++) {
    $before, $at, $after = $samples[$i - 1], $samples[$i], $samples[$i + 1]
    if ($at.Reach - $before.Reach -gt 60 -and $at.Reach - $after.Reach -gt 60) { "$($before.Reach) -> $($at.Reach) -> $($after.Reach) at $($at.At) ms" }
}
# Hidden, the board leaves nothing in the column: whatever is there belongs to another window.
$reach = $null
$covered = 0
foreach ($line in Get-Content -LiteralPath $Log) {
    if ($line -match 'probe: reach=(\d+)') { $reach = [int]$Matches[1] }
    elseif ($line -match 'stress: reveal from Grace' -and $reach) { $covered++ }
}
$folds = @(Select-String -LiteralPath $Log -Pattern 'stress: reveal from Grace').Count
"$folds folds to hidden, $(@($flashes).Count) one-frame flashes$(if ($covered) { ", covered $covered times: run it again" })"
$flashes
"log: $Log"
