# Makes the two Roboto Serif faces Settings' welcome is set in, from the
# variable fonts (https://github.com/googlefonts/RobotoSerif, SIL Open Font
# License 1.1): one static face for the headline (weight 640, width 96,
# optical size 30) and one for the italic line under it (weight 420, optical
# size 16), each cut down to Latin letters and punctuation. Static faces,
# because XAML picks a variable font's named instances only, never weight 640.
# Needs uv (fontTools runs through it; nothing is installed for good).
param(
    [Parameter(Mandatory)] [string]$Roman,   # RobotoSerif[GRAD,opsz,wdth,wght].ttf
    [Parameter(Mandatory)] [string]$Italic,  # RobotoSerif-Italic[GRAD,opsz,wdth,wght].ttf
    [string]$Out = ""
)
$ErrorActionPreference = 'Stop'
if (-not $Out) { $Out = Join-Path $PSScriptRoot "..\..\src\Tack.Settings\Assets\Fonts" }
New-Item -ItemType Directory -Force $Out | Out-Null
$scratch = Join-Path ([IO.Path]::GetTempPath()) "tack-serif-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory $scratch | Out-Null
# Basic Latin, Latin-1, curly quotes, dashes, the ellipsis and the bullet.
$unicodes = 'U+0020-007E,U+00A0-00FF,U+2013-2014,U+2018-201D,U+2022,U+2026'
function Make([string]$from, [string]$axes, [string]$family, [string]$file) {
    $static = Join-Path $scratch $file
    uv run --no-project --with fonttools fonttools varLib.instancer $from $axes.Split(' ') -o $static -q
    # A family name of its own, so the XAML that names it never finds an installed Roboto Serif instead.
    uv run --no-project --with fonttools python -c @"
import sys
from fontTools.ttLib import TTFont
f = TTFont(sys.argv[1])
for id in (1, 4, 16, 21):
    f['name'].removeNames(nameID=id)
f['name'].setName(sys.argv[2], 1, 3, 1, 0x409)
f['name'].setName(sys.argv[2], 4, 3, 1, 0x409)
f['name'].setName(sys.argv[2].replace(' ', ''), 6, 3, 1, 0x409)
f['name'].setName('Regular', 2, 3, 1, 0x409)
f['name'].removeNames(nameID=17)
f['OS/2'].fsSelection = (f['OS/2'].fsSelection & ~0x61) | 0x40
f['head'].macStyle = 0
f.save(sys.argv[1])
"@ $static $family
    uv run --no-project --with fonttools pyftsubset $static --unicodes=$unicodes `
        --layout-features='kern,liga,calt,ccmp,locl,mark,mkmk' --no-hinting --desubroutinize `
        --name-IDs='0,1,2,3,4,5,6,13,14' "--output-file=$(Join-Path $Out $file)"
}
try {
    Make $Roman 'wght=640 wdth=96 opsz=30 GRAD=0' 'Roboto Serif Welcome' 'RobotoSerif-Welcome.ttf'
    Make $Italic 'wght=420 wdth=100 opsz=16 GRAD=0' 'Roboto Serif Welcome Italic' 'RobotoSerif-WelcomeItalic.ttf'
}
finally {
    Remove-Item -LiteralPath $scratch -Recurse -Force -ErrorAction SilentlyContinue
}
Get-ChildItem $Out -Filter *.ttf | Select-Object Name, Length
