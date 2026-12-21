<#
.SYNOPSIS
Packs Tack for the Microsoft Store: an MSIX package of the Native AOT
publish for each architecture, and a bundle of them when there are two.
Prints the path of what to upload.

.DESCRIPTION
Publishes Tack (with Settings beside it) for each -Arch, unless -PublishDir
names a publish folder for a single one, then copies it without debug files
(*.pdb, *.xml docs) into a staging folder with installer/msix's manifest and
logos and runs makeappx from the newest installed Windows SDK. The package
version is the app's, from Directory.Build.props, with a fourth part of 0,
as the Store requires.

The packages are unsigned: Partner Center signs what it publishes. To try
one on a PC it must be signed with a certificate that PC trusts; see "The
Store build" in docs/development.md.

.EXAMPLE
./scripts/release/package-msix.ps1
./scripts/release/package-msix.ps1 -Arch x64 -PublishDir artifacts/win-x64
#>
param(
    [ValidateSet('x64', 'arm64')] [string[]] $Arch = @('x64', 'arm64'),
    [string] $PublishDir,
    [string] $Version,
    [string] $OutputDir
)
$ErrorActionPreference = 'Stop'

$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$msix = Join-Path $root 'installer\msix'

function Find-MakeAppx {
    $bin = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    $found = Get-ChildItem $bin -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^\d+(\.\d+){3}$' -and (Test-Path (Join-Path $_.FullName 'x64\makeappx.exe')) } |
        Sort-Object { [version]$_.Name } -Descending |
        Select-Object -First 1
    if (-not $found) {
        throw 'makeappx.exe not found: install the Windows 10/11 SDK.'
    }
    Join-Path $found.FullName 'x64\makeappx.exe'
}

# Native AOT finds the linker through the Visual Studio installer's vswhere.
function Publish-Tack([string] $arch, [string] $dir) {
    $installer = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer'
    if ($env:PATH -notlike "*$installer*") {
        $env:PATH = "$env:PATH;$installer"
    }
    dotnet publish (Join-Path $root 'src\Tack') -c Release -r "win-$arch" -p:NuGetAudit=false -o $dir | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish for $arch failed with exit code $LASTEXITCODE."
    }
}

function Invoke-MakeAppx([string[]] $arguments) {
    & $script:makeAppx @arguments | Where-Object { $_ -notmatch '^\s*$' } | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0) {
        throw "makeappx $($arguments[0]) failed with exit code $LASTEXITCODE."
    }
}

if ($PublishDir -and $Arch.Count -ne 1) {
    throw '-PublishDir is one architecture''s publish: name it with -Arch.'
}
if (-not $Version) {
    $Version = & (Join-Path $PSScriptRoot 'Get-TackVersion.ps1')
}
if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "The version $Version is not major.minor.patch."
}
$packageVersion = "$Version.0"
if (-not $OutputDir) {
    $OutputDir = Join-Path $root 'artifacts\msix'
}
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$OutputDir = (Resolve-Path $OutputDir).Path
$script:makeAppx = Find-MakeAppx
Write-Host "makeappx: $script:makeAppx"

$packages = foreach ($a in $Arch) {
    $publish = if ($PublishDir) { (Resolve-Path $PublishDir).Path } else { Join-Path $OutputDir "publish-$a" }
    if (-not $PublishDir) {
        Publish-Tack $a $publish
    }
    foreach ($exe in 'Tack.exe', 'Tack.Settings.exe') {
        if (-not (Test-Path (Join-Path $publish $exe))) {
            throw "$exe is not in $publish."
        }
    }

    $stage = Join-Path $OutputDir "stage-$a"
    if (Test-Path $stage) {
        Remove-Item -Recurse -Force $stage
    }
    Copy-Item $publish $stage -Recurse
    Get-ChildItem $stage -Recurse -File -Include '*.pdb', '*.xml' | Remove-Item -Force
    Copy-Item (Join-Path $msix 'Assets\*.png') (New-Item -ItemType Directory -Force (Join-Path $stage 'Assets'))

    $manifest = [xml](Get-Content -Raw (Join-Path $msix 'Package.appxmanifest'))
    $manifest.Package.Identity.Version = $packageVersion
    $manifest.Package.Identity.ProcessorArchitecture = $a
    $manifest.Save((Join-Path $stage 'AppxManifest.xml'))

    $package = Join-Path $OutputDir "Tack_${packageVersion}_$a.msix"
    Invoke-MakeAppx @('pack', '/d', $stage, '/p', $package, '/o')
    $package
}

if ($packages.Count -eq 1) {
    $packages
    return
}
# Partner Center takes one bundle of every architecture's package.
$bundleDir = Join-Path $OutputDir 'bundle'
if (Test-Path $bundleDir) {
    Remove-Item -Recurse -Force $bundleDir
}
New-Item -ItemType Directory $bundleDir | Out-Null
$packages | ForEach-Object { Copy-Item $_ $bundleDir }
$bundle = Join-Path $OutputDir "Tack_$packageVersion.msixbundle"
Invoke-MakeAppx @('bundle', '/d', $bundleDir, '/p', $bundle, '/bv', $packageVersion, '/o')
$bundle
