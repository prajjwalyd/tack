# Pictures the XAML board of Tack 0.3 and the composition board (Tack.Board, through
# its harness) with the same prints and look, and puts them one above the
# other in one PNG, so parity can be judged by eye. Both read one synthetic
# Tack home made in a scratch folder (photos, notes, a linked file), which is
# deleted afterwards; nothing of the real Tack or its development data is used.
# Each board's window comes down on screen for a few seconds; only the boards'
# own rectangles are pictured.
#
# Needs a debug build of the harness (dotnet build Tack.slnx) and, as -XamlExe, a debug
# Tack.exe of the XAML board (Tack.App, as on main before the switch-over).
# -Theme draws the composition board light or dark; the XAML board follows the
# Windows app theme, so pass the theme Windows uses for a like-for-like pair.
param(
    [int]$Prints = 8,
    [string]$Felt = "green",
    [string]$Frame,
    [string]$Paper,
    [ValidateSet("", "light", "dark")]
    [string]$Theme = "",
    [string]$Out = "$env:TEMP\tack-compare.png",
    [string]$Harness = (Get-ChildItem "$PSScriptRoot\..\..\src\Tack.Board.Harness\bin" -Recurse -Filter Tack.Board.Harness.exe |
        Where-Object { $_.FullName -match '\\Debug\\' -and $_.FullName -notmatch '\\native\\' } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName,
    [Parameter(Mandatory)] [string]$XamlExe
)
$ErrorActionPreference = "Stop"
$Out = [IO.Path]::GetFullPath($Out)
$work = Join-Path ([IO.Path]::GetTempPath()) "tack-compare-$([guid]::NewGuid().ToString('N'))"
$home_ = Join-Path $work "home"
$xaml = Join-Path $work "xaml.png"
$composition = Join-Path $work "composition.png"
# Windows PowerShell passes an argument list as it is: each is quoted here, for paths with spaces.
function Join-Arguments([string[]]$list) { ($list | ForEach-Object { '"' + $_ + '"' }) -join ' ' }
New-Item -ItemType Directory $work | Out-Null
try {
    $make = @("--make-home", $home_, "--prints", $Prints, "--felt", $Felt)
    if ($Frame) { $make += @("--frame", $Frame) }
    if ($Paper) { $make += @("--paper", $Paper) }
    Start-Process $Harness -ArgumentList (Join-Arguments $make) -Wait -NoNewWindow

    $shot = @{ Data = $home_; Out = $xaml; Exe = $XamlExe }
    & "$PSScriptRoot\board-shot.ps1" @shot | Out-Host

    $args_ = @("--home", $home_, "--shot", $composition)
    if ($Theme) { $args_ += @("--theme", $Theme) }
    $process = Start-Process $Harness -ArgumentList (Join-Arguments $args_) -PassThru
    if (-not $process.WaitForExit(20000)) { $process.Kill(); throw "the harness did not finish" }
    if (-not (Test-Path $xaml) -or -not (Test-Path $composition)) { throw "a board picture is missing" }

    Add-Type -AssemblyName System.Drawing
    $top = [System.Drawing.Image]::FromFile($xaml)
    $bottom = [System.Drawing.Image]::FromFile($composition)
    try {
        $label = 40
        $width = [math]::Max($top.Width, $bottom.Width)
        $sheet = New-Object System.Drawing.Bitmap $width, ($top.Height + $bottom.Height + 2 * $label)
        $g = [System.Drawing.Graphics]::FromImage($sheet)
        $g.Clear([System.Drawing.Color]::FromArgb(40, 40, 40))
        $font = New-Object System.Drawing.Font "Segoe UI", 16
        $white = [System.Drawing.Brushes]::White
        $g.DrawString("XAML board (Tack.App)", $font, $white, 8, 6)
        $g.DrawImage($top, 0, $label, $top.Width, $top.Height)
        $g.DrawString("Composition board (Tack.Board)", $font, $white, 8, $label + $top.Height + 6)
        $g.DrawImage($bottom, 0, 2 * $label + $top.Height, $bottom.Width, $bottom.Height)
        $g.Dispose()
        $sheet.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
        $sheet.Dispose()
    }
    finally {
        $top.Dispose()
        $bottom.Dispose()
    }
    "comparison: $Out"
}
finally {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
