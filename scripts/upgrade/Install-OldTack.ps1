<#
.SYNOPSIS
Installs a released Tack for the current user, as a person would have: 0.2
(its NSIS installer), 0.3 (the first C# Tack, with the XAML board, its Inno
Setup installer) or the latest release, from GitHub, checked against its
SHA-256, run silently.

.DESCRIPTION
"latest" is the release marked Latest on GitHub, the one people update from
next, so a new release needs no change here. It needs the GitHub CLI, signed
in (GH_TOKEN in a workflow).

Part of the upgrade check (see Common.ps1): only on a throwaway machine.

.EXAMPLE
./scripts/upgrade/Install-OldTack.ps1 -From 0.2.0
#>
param([Parameter(Mandatory)] [ValidateSet('0.2.0', '0.2.1', '0.3.1', 'latest')] [string] $From)
. "$PSScriptRoot/Common.ps1"

$Version = $From
# GitHub's digests of the x64 installers on the older releases.
$sha256 = @{
    '0.2.0' = 'fd83a6bdcc9151d8c12615b1b3aeeea7183b9a1a175bf61fa4958724370fc315'
    '0.2.1' = 'd751f4959ac52a0a92795369d286de2b8bfe82dfe2258de620ec8a08642d438e'
    '0.3.1' = 'f33655e6dcf9e126fb0dbbfd6407329f92bfdbcf00a312f4879c27d549045a51'
}[$From]
if ($From -eq 'latest') {
    $release = gh api repos/prajjwalyd/tack/releases/latest | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0) { throw 'GitHub did not say which release is the latest.' }
    $Version = $release.tag_name.TrimStart('v')
    $sha256 = ($release.assets | Where-Object name -eq "Tack_${Version}_x64-setup.exe").digest -replace '^sha256:'
}
$name = "Tack_${Version}_x64-setup.exe"
$url = "https://github.com/prajjwalyd/tack/releases/download/v$Version/$name"
$isNsis = Test-Tack02 $Version

if (Test-Path -LiteralPath $OldUninstallKey) { throw "A Tack 0.2 is already installed here." }
if (Test-Path -LiteralPath $NewUninstallKey) { throw "A Tack is already installed here." }

$folder = Join-Path ([IO.Path]::GetTempPath()) "tack-$Version-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory $folder | Out-Null
$setup = Join-Path $folder $name
Write-Host "Downloading $url"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Invoke-WebRequest $url -OutFile $setup -UseBasicParsing
$actual = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash
if ($actual -ne $sha256) { throw "$name has SHA-256 $actual, expected $sha256." }

# NSIS's /S, or Inno's /VERYSILENT: silent, per user, into %LOCALAPPDATA%\Tack. Neither starts Tack.
$arguments = if ($isNsis) { @('/S') } else { @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') }
$process = Start-Process $setup -ArgumentList $arguments -Wait -PassThru
Remove-Item -LiteralPath $folder -Recurse -Force
if ($process.ExitCode -ne 0) { throw "Tack $Version's installer exited with $($process.ExitCode)." }

Write-Host "Tack $Version installed:"
$key = if ($isNsis) { $OldUninstallKey } else { $NewUninstallKey }
Get-ItemProperty -LiteralPath $key | Select-Object DisplayName, DisplayVersion, InstallLocation, UninstallString | Format-List | Out-String | Write-Host
Assert (Test-Path -LiteralPath $key) "Tack $Version has its Apps entry"
Assert ((Get-ItemProperty -LiteralPath $key).DisplayVersion -eq $Version) "the Apps entry says $Version"
Assert (Test-Path -LiteralPath (Join-Path $TackLocal 'tack.exe')) "tack.exe is in $TackLocal"
if ($isNsis) {
    Assert (Test-Path -LiteralPath (Join-Path $TackLocal 'uninstall.exe')) "uninstall.exe is in $TackLocal"
}
else {
    Assert (Test-Path -LiteralPath (Join-Path $TackLocal 'unins000.exe')) "unins000.exe is in $TackLocal"
}
Write-Host "  Start menu shortcut: $(if (Test-Path -LiteralPath $Shortcut) { $Shortcut } else { 'none' })"
Complete-Checks "Installing Tack $Version"
