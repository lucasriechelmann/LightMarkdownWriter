<#
.SYNOPSIS
  Renders the MSIX logos into store/Assets/ from the same "MD" tile as the app icon (tools/make-icon.ps1),
  at every size the Start menu, taskbar and Store ask for. Rerun after changing the icon design.
#>
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\tools\make-icon.ps1')   # defines New-Tile
$out = Join-Path $PSScriptRoot 'Assets'
New-Item -ItemType Directory -Force $out | Out-Null
Get-ChildItem $out -Filter *.png | Remove-Item

function Save-Png([System.Drawing.Bitmap]$bmp, [string]$name) {
    $bmp.Save((Join-Path $out $name), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}

# A square logo: the tile drawn at the logo's size, so text and edges stay crisp (no resampling).
function Save-Square([int]$size, [string]$name) { Save-Png (New-Tile $size) $name }

# A wide (or padded) logo: the tile centred on a transparent canvas.
function Save-Centred([int]$w, [int]$h, [int]$tile, [string]$name) {
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.Clear([System.Drawing.Color]::Transparent)
    $t = New-Tile $tile
    $g.DrawImage($t, [int](($w - $tile) / 2), [int](($h - $tile) / 2), $tile, $tile)
    $t.Dispose(); $g.Dispose()
    Save-Png $bmp $name
}

foreach ($scale in 100, 200) {
    $f = $scale / 100
    Save-Square ([int](50 * $f)) "StoreLogo.scale-$scale.png"
    Save-Square ([int](44 * $f)) "Square44x44Logo.scale-$scale.png"
    # Start menu tiles: the tile at about two thirds of the box, like Windows' own apps.
    Save-Centred ([int](150 * $f)) ([int](150 * $f)) ([int](100 * $f)) "Square150x150Logo.scale-$scale.png"
    Save-Centred ([int](310 * $f)) ([int](150 * $f)) ([int](100 * $f)) "Wide310x150Logo.scale-$scale.png"
}
# Taskbar, title bar and Explorer sizes. "unplated" = drawn as-is, without the accent-colour plate.
foreach ($size in 16, 24, 32, 48, 256) {
    Save-Square $size "Square44x44Logo.targetsize-$size.png"
    Save-Square $size "Square44x44Logo.targetsize-${size}_altform-unplated.png"
}
"wrote $((Get-ChildItem $out -Filter *.png).Count) logos to $out"
