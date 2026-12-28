# Starts a development build of Tack, then Settings beside it at a section,
# and saves a picture of the Settings window's content (drawn by Settings
# itself, never a grab of the screen), then stops both again. Like
# board-shot.ps1, it runs on a copy of the development data
# (%LOCALAPPDATA%\Tack.Dev) under a single-instance name of its own, so
# several can run at once and none touches the others' files; the copy is
# deleted afterwards. Nothing leaves the machine.
#
# -Section is where Settings opens: "top", "phone" (the phone page) or a group
# of the list ("board", "snips", "appearance", "shortcuts", "startup", "updates"), or
# "all": a picture of each in turn, as <Out>-<id>.png, from one start.
# -Theme draws it "light" or "dark" whatever Windows uses.
# -Welcome marks the copy as a first start's, so Settings shows its welcome at the top.
param(
    [string]$Section = "top",
    [ValidateSet("", "light", "dark")]
    [string]$Theme = "",
    [switch]$Welcome,
    # The newest debug builds: a solution build lands under bin\x64, a project build under bin.
    [string]$Exe = (Get-ChildItem "$PSScriptRoot\..\..\src\Tack\bin" -Recurse -Filter Tack.exe |
        Where-Object { $_.FullName -match '\\Debug\\' -and $_.FullName -notmatch '\\native\\' } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName,
    [string]$SettingsExe = (Get-ChildItem "$PSScriptRoot\..\..\src\Tack.Settings\bin" -Recurse -Filter Tack.Settings.exe |
        Where-Object { $_.FullName -match '\\Debug\\' -and $_.FullName -notmatch '\\native\\' } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName,
    [string]$Out = "$env:TEMP\tack-settings.png",
    [int]$TimeoutMs = 20000
)
$Out = [IO.Path]::GetFullPath($Out)
if (-not $Exe -or -not $SettingsExe) { "build the solution first (dotnet build Tack.slnx)"; exit 1 }
Remove-Item -LiteralPath $Out -ErrorAction SilentlyContinue
$env:TACK_STAY_IN_PACKAGE = "1"
# The copy is thrown away: its sweep must not send anything to the Recycle Bin.
$env:TACK_DEBUG_NO_SWEEP = "1"
$scratch = Join-Path ([IO.Path]::GetTempPath()) "tack-settings-$([guid]::NewGuid().ToString('N'))"
$dev = Join-Path $env:LOCALAPPDATA "Tack.Dev"
if (Test-Path -LiteralPath $dev) { Copy-Item -LiteralPath $dev -Destination $scratch -Recurse } else { New-Item -ItemType Directory $scratch | Out-Null }
if ($Welcome) {
    $file = Join-Path $scratch "Roaming\board.json"
    if (-not (Test-Path -LiteralPath $file)) { throw "the development data has no board.json to mark" }
    $board = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json
    $board | Add-Member welcome $true -Force
    [IO.File]::WriteAllText($file, ($board | ConvertTo-Json -Depth 20))
}
$env:TACK_HOME = $scratch
$instance = Split-Path $scratch -Leaf
$env:TACK_DEV_INSTANCE = $instance
# Tack's pipe for Settings: the development link name, this copy's name and the user's SID (AppIdentity, LinkPipe).
$pipe = "app.tack.board.dev.$instance.link.$([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)"
$tackLog = [IO.Path]::GetTempFileName()
$settingsLog = [IO.Path]::GetTempFileName()
$tack = Start-Process (Resolve-Path $Exe).Path -ArgumentList '--background' -PassThru -RedirectStandardError $tackLog
$settings = $null
try {
    $deadline = (Get-Date).AddMilliseconds($TimeoutMs)
    # Settings needs Tack's pipe: wait for it to be made, without connecting to it.
    while (-not ([IO.Directory]::GetFiles('\\.\pipe\') -contains "\\.\pipe\$pipe") -and (Get-Date) -lt $deadline -and -not $tack.HasExited) {
        Start-Sleep -Milliseconds 100
    }
    $env:TACK_DEBUG_SETTINGS = $Section
    $env:TACK_DEBUG_SETTINGS_SHOT = $Out
    $env:TACK_DEBUG_SETTINGS_THEME = $Theme
    $settings = Start-Process (Resolve-Path $SettingsExe).Path -PassThru -RedirectStandardError $settingsLog
    while (-not (Test-Path -LiteralPath $Out) -and (Get-Date) -lt $deadline -and -not $settings.HasExited) {
        Start-Sleep -Milliseconds 200
    }
    Start-Sleep -Milliseconds 300
}
finally {
    if ($settings) { Stop-Process -Id $settings.Id -Force -ErrorAction SilentlyContinue }
    Stop-Process -Id $tack.Id -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 300
    Remove-Item -LiteralPath $scratch -Recurse -Force -ErrorAction SilentlyContinue
}
Get-Content $tackLog, $settingsLog | Select-String "settings picture|first frame|unhandled|failed"
Remove-Item $tackLog, $settingsLog -ErrorAction SilentlyContinue
if (Test-Path -LiteralPath $Out) { "settings picture: $Out" } else { "no settings picture"; exit 1 }
