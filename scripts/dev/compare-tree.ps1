# Dumps the UI Automation tree of today's XAML board and of the composition
# board (through its harness) with the same synthetic prints, one after the
# other in one text file, as a screen reader sees them: each element's type,
# name, class, description, focus, selection, place in the set, bounds and
# patterns. The harness's own UI Automation client (--uia) reads both. Both
# read one synthetic Tack home made in a scratch folder, which is deleted
# afterwards. Each board comes down on screen for a few seconds.
#
# The composition board comes down as the XAML board's development picture
# does (the tray's reveal, so neither takes the keyboard); -Keyboard reveals
# it by the hotkey instead, and it takes the keyboard. -NoXaml skips the XAML board.
# Needs a debug build of Tack.App and of the harness (dotnet build Tack.slnx).
param(
    [int]$Prints = 3,
    [string]$Out = "$env:TEMP\tack-trees.txt",
    [switch]$Keyboard,
    [switch]$NoXaml,
    [string]$Harness = (Get-ChildItem "$PSScriptRoot\..\..\src\Tack.Board.Harness\bin" -Recurse -Filter Tack.Board.Harness.exe |
        Where-Object { $_.FullName -match '\\Debug\\' -and $_.FullName -notmatch '\\native\\' } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName,
    [string]$XamlExe = (Get-ChildItem "$PSScriptRoot\..\..\src\Tack.App\bin" -Recurse -Filter Tack.exe |
        Where-Object { $_.FullName -match '\\Debug\\' -and $_.FullName -notmatch '\\native\\' } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName
)
$ErrorActionPreference = "Stop"
$Out = [IO.Path]::GetFullPath($Out)
$work = Join-Path ([IO.Path]::GetTempPath()) "tack-trees-$([guid]::NewGuid().ToString('N'))"
$home_ = Join-Path $work "home"
function Join-Arguments([string[]]$list) { ($list | ForEach-Object { '"' + $_ + '"' }) -join ' ' }
function Dump([int]$id, [string]$log) {
    $client = Start-Process $Harness -ArgumentList (Join-Arguments @("--log", $log, "--uia", $id, "tree")) -PassThru
    if (-not $client.WaitForExit(20000)) { $client.Kill(); throw "the UI Automation client did not finish" }
    Get-Content $log | ForEach-Object { $_ -replace '^\S+ uia: ', '' }
}
New-Item -ItemType Directory $work | Out-Null
try {
    Start-Process $Harness -ArgumentList (Join-Arguments @("--make-home", $home_, "--prints", $Prints)) -Wait -NoNewWindow
    $lines = @()
    if (-not $NoXaml) {
        $env:TACK_DEBUG_SHOW = "1"; $env:TACK_STAY_IN_PACKAGE = "1"; $env:TACK_DEBUG_NO_SWEEP = "1"
        $env:TACK_HOME = $home_; $env:TACK_DEV_INSTANCE = Split-Path $work -Leaf
        $xaml = Start-Process $XamlExe -PassThru
        try {
            Start-Sleep -Seconds 6
            $lines += "== XAML board (Tack.App)"
            $lines += Dump $xaml.Id (Join-Path $work "xaml.log")
        }
        finally {
            Stop-Process -Id $xaml.Id -Force -ErrorAction SilentlyContinue
            Remove-Item Env:TACK_DEBUG_SHOW, Env:TACK_HOME, Env:TACK_DEV_INSTANCE -ErrorAction SilentlyContinue
        }
    }
    $run = Join-Path $work "harness.log"
    $options = @("--home", $home_, "--reveal", "--log", $run)
    $options += if ($Keyboard) { "--keyboard" } else { "--tray" }
    $board = Start-Process $Harness -ArgumentList (Join-Arguments $options) -PassThru
    try {
        $deadline = (Get-Date).AddSeconds(15)
        while ((Get-Date) -lt $deadline -and -not ((Test-Path $run) -and (Select-String -Path $run -Pattern "prints kind=first" -Quiet))) {
            Start-Sleep -Milliseconds 200
        }
        Start-Sleep -Seconds 2
        $lines += "== Composition board (Tack.Board)"
        $lines += Dump $board.Id (Join-Path $work "composition.log")
    }
    finally {
        Stop-Process -Id $board.Id -Force -ErrorAction SilentlyContinue
    }
    $lines | Set-Content $Out
    "trees: $Out"
}
finally {
    Start-Sleep -Milliseconds 300
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
