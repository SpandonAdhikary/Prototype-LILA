# Renders the weapon and passive icons from Assets/Hearthwitch/Scripts/UI/ItemIcons*.cs into a PNG sheet,
# the way the game shows them: Big (16 px) on a level-up plate at 8 units and at 1:1 phone size, and
# Mini (11 px) in a HUD slot. Also checks every drawing's size and palette.
#
#   powershell -NoProfile -File design/art/icons/preview-icons.ps1 -Out <png> [-Only id1,id2] [-Scale 1]
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [string[]]$Only = @(),
    [string]$Root = ''
)
if (-not $Root) { $Root = (Resolve-Path (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '../../..')).Path }
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

$ui = Join-Path $Root 'Assets/Hearthwitch/Scripts/UI'
$main = Get-Content -Raw (Join-Path $ui 'ItemIcons.cs')

# palette: ['k'] = new Color32(0x1A, 0x14, 0x16, 0xFF)
$pal = @{}
foreach ($m in [regex]::Matches($main, "\['(.)'\]\s*=\s*new Color32\(0x([0-9A-Fa-f]{2}),\s*0x([0-9A-Fa-f]{2}),\s*0x([0-9A-Fa-f]{2}),\s*0x([0-9A-Fa-f]{2})\)")) {
    $pal[[char]$m.Groups[1].Value] = [System.Drawing.Color]::FromArgb([Convert]::ToInt32($m.Groups[5].Value, 16), [Convert]::ToInt32($m.Groups[2].Value, 16), [Convert]::ToInt32($m.Groups[3].Value, 16), [Convert]::ToInt32($m.Groups[4].Value, 16))
}

# splits a Def's argument text on top-level commas and joins each argument's string literals
function Get-Args([string]$inner) {
    $args2 = @(); $cur = ''; $inStr = $false
    for ($i = 0; $i -lt $inner.Length; $i++) {
        $ch = $inner[$i]
        if ($ch -eq '"') { $inStr = -not $inStr; $cur += $ch; continue }
        if ($ch -eq ',' -and -not $inStr) { $args2 += $cur; $cur = ''; continue }
        $cur += $ch
    }
    $args2 += $cur
    $out = @()
    foreach ($a in $args2) {
        $lits = [regex]::Matches($a, '"([^"]*)"') | ForEach-Object { $_.Groups[1].Value }
        $out += ($lits -join '')
    }
    return , $out
}

$icons = New-Object System.Collections.ArrayList
foreach ($f in Get-ChildItem $ui -Filter 'ItemIcons.*.cs' | Sort-Object Name) {
    $src = Get-Content -Raw $f.FullName
    # strip // comments so they cannot hide quotes
    $src = [regex]::Replace($src, '//[^\r\n]*', '')
    foreach ($m in [regex]::Matches($src, 'new\s+Def\s*\((.*?)\)\s*(?=,|\}|;)', 'Singleline')) {
        $a = Get-Args $m.Groups[1].Value
        if ($a.Count -lt 3) { continue }
        [void]$icons.Add([pscustomobject]@{ File = $f.Name; Id = $a[0]; Big = $a[1]; Mini = $a[2] })
    }
}
if ($Only.Count -gt 0) { $icons = @($icons | Where-Object { $Only -contains $_.Id }) }

$problems = @()
function Test-Art($id, $kind, $art, $size) {
    if (-not $art) { return "$id $kind`: empty" }
    $rows = $art.Split('|')
    if ($rows.Count -ne $size) { return "$id $kind`: $($rows.Count) rows, want $size" }
    for ($y = 0; $y -lt $rows.Count; $y++) {
        if ($rows[$y].Length -ne $size) { return "$id $kind`: row $y is $($rows[$y].Length) wide, want $size" }
        foreach ($ch in $rows[$y].ToCharArray()) { if ($ch -ne '.' -and -not $pal.ContainsKey($ch)) { return "$id $kind`: row $y uses '$ch', not in the palette" } }
    }
    return $null
}

$plate = [System.Drawing.Color]::FromArgb(255, 0x12, 0x12, 0x15)
$card = [System.Drawing.Color]::FromArgb(255, 0xD9, 0xC9, 0xA3)
$hudBand = [System.Drawing.Color]::FromArgb(255, 0x1A, 0x1A, 0x1E)
$gold = [System.Drawing.Color]::FromArgb(255, 0xB9, 0x86, 0x2E)
$teal = [System.Drawing.Color]::FromArgb(255, 0x12, 0x70, 0x66)

function Draw-Art($g, $art, $size, $x0, $y0, $s) {
    $rows = $art.Split('|')
    for ($y = 0; $y -lt $size; $y++) {
        for ($x = 0; $x -lt $size; $x++) {
            $ch = $rows[$y][$x]
            if ($ch -eq '.') { continue }
            $b = New-Object System.Drawing.SolidBrush $pal[$ch]
            $g.FillRectangle($b, $x0 + $x * $s, $y0 + $y * $s, $s, $s)
            $b.Dispose()
        }
    }
}

# one row per icon: name | Big x8 on a gold or teal plate | Big x4 (phone card) | Mini x4 in a slot | Mini x2 (phone HUD) | silhouette
$rowH = 168; $W = 1000
$H = [Math]::Max(1, $icons.Count) * $rowH + 20
$bmp = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.InterpolationMode = 'NearestNeighbor'
$g.Clear([System.Drawing.Color]::FromArgb(255, 0x0E, 0x0E, 0x11))
$font = New-Object System.Drawing.Font 'Consolas', 11
$white = [System.Drawing.Brushes]::White

$yy = 10
foreach ($ic in $icons) {
    $pb = Test-Art $ic.Id 'Big' $ic.Big 16
    $pm = Test-Art $ic.Id 'Mini' $ic.Mini 11
    if ($pb) { $problems += $pb }
    if ($pm) { $problems += $pm }
    $isPassive = $ic.File -match 'passive' -or @('alacrity', 'foraging', 'magnetism', 'mending', 'might', 'reach', 'swiftness', 'vitality') -contains $ic.Id
    $rim = if ($isPassive) { $teal } else { $gold }
    $g.DrawString($ic.Id, $font, $white, 8, $yy + 4)
    $g.DrawString($ic.File, $font, [System.Drawing.Brushes]::Gray, 8, $yy + 24)

    # Big x8 on its plate (plate 152 with a 4 px rim, like the card plate)
    $px = 190
    $rb = New-Object System.Drawing.SolidBrush $rim; $g.FillRectangle($rb, $px, $yy, 152, 152); $rb.Dispose()
    $pbsh = New-Object System.Drawing.SolidBrush $plate; $g.FillRectangle($pbsh, $px + 6, $yy + 6, 140, 140); $pbsh.Dispose()
    if (-not $pb) { Draw-Art $g $ic.Big 16 ($px + 12) ($yy + 12) 8 }

    # Big x4 on parchment-side plate (phone card size)
    $px = 360
    $rb = New-Object System.Drawing.SolidBrush $card; $g.FillRectangle($rb, $px, $yy, 96, 96); $rb.Dispose()
    $pbsh = New-Object System.Drawing.SolidBrush $plate; $g.FillRectangle($pbsh, $px + 8, $yy + 8, 80, 80); $pbsh.Dispose()
    if (-not $pb) { Draw-Art $g $ic.Big 16 ($px + 16) ($yy + 16) 4 }

    # Mini x4 in a HUD slot (80 slot -> 44 icon, as the game at 1080 wide)
    $px = 480
    $rb = New-Object System.Drawing.SolidBrush $hudBand; $g.FillRectangle($rb, $px - 8, $yy - 4, 96, 96); $rb.Dispose()
    $rb = New-Object System.Drawing.SolidBrush $rim; $g.FillRectangle($rb, $px, $yy + 4, 80, 80); $rb.Dispose()
    $pbsh = New-Object System.Drawing.SolidBrush $plate; $g.FillRectangle($pbsh, $px + 4, $yy + 8, 72, 72); $pbsh.Dispose()
    if (-not $pm) { Draw-Art $g $ic.Mini 11 ($px + 18) ($yy + 18) 4 }

    # Mini x2 (what a 540-wide phone shows)
    $px = 600
    $rb = New-Object System.Drawing.SolidBrush $rim; $g.FillRectangle($rb, $px, $yy + 4, 40, 40); $rb.Dispose()
    $pbsh = New-Object System.Drawing.SolidBrush $plate; $g.FillRectangle($pbsh, $px + 2, $yy + 6, 36, 36); $pbsh.Dispose()
    if (-not $pm) { Draw-Art $g $ic.Mini 11 ($px + 9) ($yy + 13) 2 }

    # silhouettes (every non-clear pixel white) for Big and Mini: does the shape read on its own?
    if (-not $pb) {
        $sil = ($ic.Big.ToCharArray() | ForEach-Object { if ($_ -eq '.' -or $_ -eq '|') { $_ } else { 'w' } }) -join ''
        Draw-Art $g $sil 16 680 $yy 5
    }
    if (-not $pm) {
        $sil = ($ic.Mini.ToCharArray() | ForEach-Object { if ($_ -eq '.' -or $_ -eq '|') { $_ } else { 'w' } }) -join ''
        Draw-Art $g $sil 11 780 $yy 5
    }
    if ($pb -or $pm) { $g.DrawString((@($pb, $pm) | Where-Object { $_ }) -join "`n", $font, [System.Drawing.Brushes]::Violet, 680, $yy + 90) }
    $yy += $rowH
}
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
"icons: $($icons.Count)  problems: $($problems.Count)"
$problems | ForEach-Object { "  $_" }
"sheet: $Out"
