<#
.SYNOPSIS
Measures Release builds of Tack against each other, interleaved, with
medians: memory tucked (never revealed), shown, and tucked a while after the
board let go of everything; wake-ups per thread and CPU while tucked and
while shown; the cold and warm reveal to the first pixel; and Settings from
start to visible. A stretch in which the mouse or keyboard was used says so
(TuckedInput, ShownInput): measure that run again.

.DESCRIPTION
Each build runs on a copy of a synthetic Tack home (0, 8 and 45 prints by
default, made by the board harness), under TACK_HOME and a single-instance
name of its own (TACK_DEV_INSTANCE), so it runs beside an installed Tack and
never touches the real board. Everything is read from outside the process
with one NtQuerySystemInformation call (the private working set Task Manager
shows, private bytes, CPU time, threads, each thread's context switches;
the threads' names come from GetThreadDescription), so measuring never
wakes Tack. Reveals are the toggle shortcut's WM_HOTKEY
posted to the build's own hidden window; the first pixel is one screen pixel
inside the board, read with GetPixel until it changes (about one frame's
resolution). Nothing else on the screen is read.

The board comes down at the top of the screen several times, and takes the
keyboard while it is down (the shortcut's reveal). TACK_DEBUG_GRACE_MS
shortens the composition board's grace so its release can be measured; a
build without it (the XAML board) is simply measured at the same moment.

.EXAMPLE
./scripts/dev/measure-reveal.ps1 -Exe C:\pub\new\Tack.exe, C:\pub\main\Tack.exe -Harness <Tack.Board.Harness.exe>
#>
param(
    [Parameter(Mandatory)] [string[]] $Exe,
    [Parameter(Mandatory)] [string] $Harness,
    [int[]] $Prints = @(0, 8, 45),
    # The board's size setting written into each home (BoardSizes: 85, 100, 115, 130); 0 leaves it out.
    [int] $Size = 0,
    [int] $Runs = 3,
    [int] $IdleSeconds = 60,
    [int] $SettleSeconds = 20,
    [int] $GraceMs = 5000,
    [string] $Out = "$env:TEMP\tack-measure-reveal.csv"
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\measure-reveal-native.ps1"

$work = Join-Path ([IO.Path]::GetTempPath()) "tack-measure-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory $work | Out-Null
$homes = @{}
foreach ($count in $Prints) {
    $homes[$count] = Join-Path $work "home-$count"
    $sized = if ($Size -gt 0) { " --size $Size" } else { "" }
    Start-Process $Harness -ArgumentList "--make-home `"$($homes[$count])`" --prints $count$sized" -Wait -NoNewWindow
}
$probe = @{ X = [TackReveal.Native]::ScreenWidth() / 2; Y = 40 }

# Wake-ups (all threads, how many threads, the busiest, each thread's largest first), CPU and
# whether the mouse or keyboard was used meanwhile (a disturbed run: measure it again).
function Add-Activity($row, [string] $when, $activity) {
    $row["${when}Wake"] = $activity.Total; $row["${when}WakeThreads"] = $activity.Woke; $row["${when}WakeMost"] = $activity.Most
    $row["${when}PerThread"] = $activity.PerThread; $row["${when}CpuMs"] = $activity.CpuMs; $row["${when}Mcycles"] = $activity.Mcycles
    $row["${when}Input"] = $activity.Input
}

function Measure-Build([string] $exe, [int] $count) {
    $copy = Join-Path $work "run-$([guid]::NewGuid().ToString('N'))"
    Copy-Item -LiteralPath $homes[$count] -Destination $copy -Recurse
    $env:TACK_HOME = $copy
    $env:TACK_DEV_INSTANCE = Split-Path $copy -Leaf
    $env:TACK_STAY_IN_PACKAGE = '1'
    $env:TACK_DEBUG_GRACE_MS = "$GraceMs"
    $process = Start-Process $exe -ArgumentList '--background' -PassThru
    $row = [ordered]@{ Build = $exe; Prints = $count }
    try {
        $hwnd = [IntPtr]::Zero
        $clock = [Diagnostics.Stopwatch]::StartNew()
        while ($hwnd -eq [IntPtr]::Zero -and $clock.Elapsed.TotalSeconds -lt 20) {
            Start-Sleep -Milliseconds 50
            $hwnd = [TackReveal.Native]::WindowOf($process.Id, 'TackHost')
        }
        if ($hwnd -eq [IntPtr]::Zero) { throw "$exe never made its host window" }
        $id = $process.Id
        # The toggle shortcut's message; the board's own windows say whether it is down. A click
        # elsewhere tucks the board (as it should): a run that loses its board says so.
        $shown = { [TackReveal.Native]::BoardShown($id) }
        $tuck = {
            if (& $shown) { [void][TackReveal.Native]::Post($hwnd, 0x0312, [IntPtr]1) }
            $until = [Diagnostics.Stopwatch]::StartNew()
            while ((& $shown) -and $until.ElapsedMilliseconds -lt 5000) { Start-Sleep -Milliseconds 50 }
        }
        $reveal = { & $tuck; Start-Sleep -Milliseconds 500; [TackReveal.Native]::Probe($hwnd, 0x0312, [IntPtr]1, $probe.X, $probe.Y, 3000) }
        Start-Sleep $SettleSeconds
        $row.TuckedMB = [TackReveal.Native]::PrivateWs($id)
        Add-Activity $row 'Tucked' ([TackReveal.Native]::WakeUps($id, $IdleSeconds * 1000))
        $row.ColdMs = & $reveal
        Start-Sleep 6
        $row.ShownMB = [TackReveal.Native]::PrivateWs($id)
        Add-Activity $row 'Shown' ([TackReveal.Native]::WakeUps($id, $IdleSeconds * 1000))
        $row.ShownHeld = [bool](& $shown)
        & $tuck
        Start-Sleep 2
        $row.WarmMs = & $reveal
        Start-Sleep 3
        & $tuck
        Start-Sleep -Milliseconds ($GraceMs + 10000)
        $row.ReleasedMB = [TackReveal.Native]::PrivateWs($id)
        $row.Threads = [TackReveal.Native]::ThreadCount($process.Id)
        $settings = Join-Path (Split-Path $exe) 'Tack.Settings.exe'
        $row.SettingsMs = if (Test-Path -LiteralPath $settings) { [TackReveal.Native]::StartToVisible($settings, 20000) } else { $null }
    }
    finally {
        Get-CimInstance Win32_Process -Filter "Name='Tack.Settings.exe'" | Where-Object { $_.ExecutablePath -eq (Join-Path (Split-Path $exe) 'Tack.Settings.exe') } |
            ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 800
        Remove-Item -LiteralPath $copy -Recurse -Force -ErrorAction SilentlyContinue
        foreach ($name in 'TACK_HOME', 'TACK_DEV_INSTANCE', 'TACK_STAY_IN_PACKAGE', 'TACK_DEBUG_GRACE_MS') { Remove-Item "env:$name" -ErrorAction SilentlyContinue }
    }
    [pscustomobject]$row
}

$rows = @()
try {
    for ($run = 1; $run -le $Runs; $run++) {
        foreach ($count in $Prints) {
            foreach ($build in $Exe) {
                $row = Measure-Build $build $count
                $row | Add-Member Run $run
                $row | Format-List | Out-String | Write-Host
                $rows += $row
            }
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
$rows | Group-Object Build, Prints | ForEach-Object {
    $g = $_.Group
    $m = [ordered]@{ Build = $g[0].Build; Prints = $g[0].Prints }
    foreach ($field in 'TuckedMB', 'ShownMB', 'ReleasedMB', 'TuckedWake', 'TuckedWakeThreads', 'TuckedWakeMost', 'TuckedCpuMs', 'TuckedMcycles',
        'ShownWake', 'ShownWakeThreads', 'ShownWakeMost', 'ShownCpuMs', 'ShownMcycles', 'ColdMs', 'WarmMs', 'SettingsMs', 'Threads') {
        $values = @($g | ForEach-Object { $_.$field } | Where-Object { $null -ne $_ -and "$_" -ne '' } | ForEach-Object { [double]$_ })
        $m[$field] = if ($values.Count) { "{0:0.#} [{1:0.#}-{2:0.#}]" -f (Median $values), ($values | Measure-Object -Minimum).Minimum, ($values | Measure-Object -Maximum).Maximum } else { '-' }
    }
    [pscustomobject]$m
} | Format-List
"rows: $Out"
