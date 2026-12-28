<#
.SYNOPSIS
Measures what the phone switch costs Release builds of Tack, interleaved, with
medians: memory and wake-ups tucked with the switch off, tucked with it on
(NetBird followed, the board served), and shown with it on. A stretch in
which the mouse or keyboard was used says so (OffInput, OnInput): measure
that run again.

.DESCRIPTION
Each build runs on a copy of a synthetic Tack home (made by the board
harness), under TACK_HOME and a single-instance name of its own
(TACK_DEV_INSTANCE), beside an installed Tack. With the switch on, the build
reads the real NetBird on this PC, only reading, and serves the board on
this PC's NetBird address. To keep it off the network, patch the builds to
listen on the address TACK_MEASURE_BIND names (a change for measuring only,
not in Tack) and give -Bind a loopback address. Everything is read from outside the process,
as measure-reveal.ps1 does (measure-reveal-native.ps1).

.EXAMPLE
./scripts/dev/measure-phone.ps1 -Exe C:\pub\a\Tack.exe, C:\pub\b\Tack.exe -Harness <Tack.Board.Harness.exe> -Bind 127.77.17.1
#>
param(
    [Parameter(Mandatory)] [string[]] $Exe,
    [Parameter(Mandatory)] [string] $Harness,
    [string] $Bind = '',
    [int] $Prints = 8,
    [int] $Runs = 3,
    [int] $IdleSeconds = 60,
    [int] $SettleSeconds = 20,
    [string] $Out = "$env:TEMP\tack-measure-phone.csv"
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\measure-reveal-native.ps1"

$work = Join-Path ([IO.Path]::GetTempPath()) "tack-measure-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory $work | Out-Null
$home0 = Join-Path $work 'home'
Start-Process $Harness -ArgumentList "--make-home `"$home0`" --prints $Prints" -Wait -NoNewWindow

# A copy of the home with the switch set as asked.
function New-Home([bool] $on) {
    $copy = Join-Path $work "run-$([guid]::NewGuid().ToString('N'))"
    Copy-Item -LiteralPath $home0 -Destination $copy -Recurse
    $board = Join-Path $copy 'Roaming\board.json'
    $json = Get-Content -Raw -LiteralPath $board | ConvertFrom-Json
    $json | Add-Member -Force phone ([pscustomobject]@{ on = $on; devices = @() })
    # Without a byte-order mark, which Tack takes for a damaged board.json.
    [IO.File]::WriteAllText($board, ($json | ConvertTo-Json -Depth 32), [Text.UTF8Encoding]::new($false))
    $copy
}

function Start-Build([string] $exe, [string] $copy) {
    $env:TACK_HOME = $copy
    $env:TACK_DEV_INSTANCE = Split-Path $copy -Leaf
    $env:TACK_STAY_IN_PACKAGE = '1'
    $env:TACK_MEASURE_BIND = $Bind
    $process = Start-Process $exe -ArgumentList '--background' -PassThru
    $hwnd = [IntPtr]::Zero
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while ($hwnd -eq [IntPtr]::Zero -and $clock.Elapsed.TotalSeconds -lt 20) {
        Start-Sleep -Milliseconds 50
        $hwnd = [TackReveal.Native]::WindowOf($process.Id, 'TackHost')
    }
    if ($hwnd -eq [IntPtr]::Zero) { throw "$exe never made its host window" }
    @{ Process = $process; Window = $hwnd }
}

function Stop-Build($run, [string] $copy) {
    Stop-Process -Id $run.Process.Id -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 800
    Remove-Item -LiteralPath $copy -Recurse -Force -ErrorAction SilentlyContinue
    foreach ($name in 'TACK_HOME', 'TACK_DEV_INSTANCE', 'TACK_STAY_IN_PACKAGE', 'TACK_MEASURE_BIND') { Remove-Item "env:$name" -ErrorAction SilentlyContinue }
}

function Add-Activity($row, [string] $when, $activity) {
    $row["${when}Wake"] = $activity.Total; $row["${when}PerThread"] = $activity.PerThread
    $row["${when}CpuMs"] = $activity.CpuMs; $row["${when}Input"] = $activity.Input
}

function Measure-Build([string] $exe) {
    $row = [ordered]@{ Build = $exe }
    $copy = New-Home $false
    $run = Start-Build $exe $copy
    try {
        Start-Sleep $SettleSeconds
        $row.OffMB = [TackReveal.Native]::PrivateWs($run.Process.Id)
        Add-Activity $row 'Off' ([TackReveal.Native]::WakeUps($run.Process.Id, $IdleSeconds * 1000))
    }
    finally { Stop-Build $run $copy }

    $copy = New-Home $true
    $run = Start-Build $exe $copy
    try {
        $id = $run.Process.Id
        Start-Sleep $SettleSeconds
        $row.OnMB = [TackReveal.Native]::PrivateWs($id)
        Add-Activity $row 'On' ([TackReveal.Native]::WakeUps($id, $IdleSeconds * 1000))
        $row.OnThreads = [TackReveal.Native]::ThreadCount($id)
        # Whether the build heard NetBird connected and serves the board.
        $row.Serving = [bool](Get-NetTCPConnection -State Listen -LocalPort 7717 -OwningProcess $id -ErrorAction SilentlyContinue)
        # The toggle shortcut's message reveals the board; it is read shown, then tucked.
        [void][TackReveal.Native]::Post($run.Window, 0x0312, [IntPtr]1)
        Start-Sleep 6
        $row.ShownHeld = [TackReveal.Native]::BoardShown($id)
        $row.ShownOnMB = [TackReveal.Native]::PrivateWs($id)
        if ([TackReveal.Native]::BoardShown($id)) { [void][TackReveal.Native]::Post($run.Window, 0x0312, [IntPtr]1) }
    }
    finally { Stop-Build $run $copy }
    [pscustomobject]$row
}

$rows = @()
try {
    for ($n = 1; $n -le $Runs; $n++) {
        foreach ($build in $Exe) {
            $row = Measure-Build $build
            $row | Add-Member Run $n
            $row | Format-List | Out-String | Write-Host
            $rows += $row
        }
    }
}
finally {
    $rows | Export-Csv -NoTypeInformation -LiteralPath $Out
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}

function Median([double[]] $xs) {
    $s = @($xs | Sort-Object)
    if ($s.Count -eq 0) { return $null }
    if ($s.Count % 2) { $s[[int][math]::Floor($s.Count / 2)] } else { ($s[$s.Count / 2 - 1] + $s[$s.Count / 2]) / 2 }
}
$rows | Group-Object Build | ForEach-Object {
    $g = $_.Group
    $m = [ordered]@{ Build = $g[0].Build; SizeMB = [math]::Round((Get-Item -LiteralPath $g[0].Build).Length / 1MB, 2) }
    foreach ($field in 'OffMB', 'OnMB', 'ShownOnMB', 'OffWake', 'OnWake', 'OffCpuMs', 'OnCpuMs', 'OnThreads') {
        $values = @($g | ForEach-Object { $_.$field } | Where-Object { $null -ne $_ -and "$_" -ne '' } | ForEach-Object { [double]$_ })
        $m[$field] = if ($values.Count) { "{0:0.##} [{1:0.##}-{2:0.##}]" -f (Median $values), ($values | Measure-Object -Minimum).Minimum, ($values | Measure-Object -Maximum).Maximum } else { '-' }
    }
    $m.Disturbed = @($g | Where-Object { $_.OffInput -or $_.OnInput }).Count
    [pscustomobject]$m
} | Format-List
"rows: $Out"
