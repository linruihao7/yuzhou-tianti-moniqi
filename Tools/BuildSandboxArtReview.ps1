$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$Blender = 'I:\Apps\Blender 5.2.1\blender.exe'
$Aseprite = 'I:\Apps\Aseprite 编译\编译程序\bin\aseprite.exe'

if (!(Test-Path -LiteralPath $Blender)) { throw "Missing Blender 5.2.1: $Blender" }

Write-Host '=== 1. Generate 2D WorldBox-Grade Pixel Art Sprites & Review Boards ==='
& $Blender --background --python (Join-Path $Root 'Art\Sandbox\Scripts\build_2d_pixel_art.py') -- $Root
if ($LASTEXITCODE -ne 0) { throw "2D pixel art generation failed ($LASTEXITCODE)" }

if (Test-Path -LiteralPath $Aseprite) {
    Write-Host '=== 2. Package Native Editable .aseprite Source Files ==='
    $aseDir = Join-Path $Root 'Art\Sandbox\Review\2D\aseprite'
    $sheetDir = Join-Path $Root 'Art\Sandbox\Review\2D\sheets'
    $unitDir = Join-Path $Root 'Art\Sandbox\Review\2D\sprites\units'
    New-Item -ItemType Directory -Path $aseDir -Force | Out-Null

    $pairs = @(
        @{ In = (Join-Path $sheetDir 'buildings_sheet.png'); Out = (Join-Path $aseDir 'buildings_6paths.aseprite') },
        @{ In = (Join-Path $sheetDir 'units_sheet.png'); Out = (Join-Path $aseDir 'units_all.aseprite') },
        @{ In = (Join-Path $sheetDir 'ships_nature_sheet.png'); Out = (Join-Path $aseDir 'ships_and_nature.aseprite') }
    )
    foreach ($p in $pairs) {
        if (Test-Path -LiteralPath $p.In) {
            & $Aseprite -b $p.In --save-as $p.Out
            if ($LASTEXITCODE -ne 0) { throw "Aseprite failed on $($p.In)" }
        }
    }
    # Also create multi-frame animated .aseprite files for each unit strip!
    if (Test-Path -LiteralPath $unitDir) {
        $animDir = Join-Path $aseDir 'units_animated'
        New-Item -ItemType Directory -Path $animDir -Force | Out-Null
        Get-ChildItem -LiteralPath $unitDir -Filter '*_strip.png' | ForEach-Object {
            $base = $_.BaseName -replace '_strip$', ''
            $outAse = Join-Path $animDir ($base + '.aseprite')
            & $Aseprite -b $_.FullName --import-layer 0 --split-grid --grid 16,16 --save-as $outAse 2>$null
            if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $outAse)) {
                & $Aseprite -b $_.FullName --save-as $outAse
            }
        }
    }
    Write-Host "Aseprite sources saved to: $aseDir"
}

Write-Host '=== 3. Build & EEVEE-Render 3D Celestials & Megastructures (Blender 5.2.1) ==='
& $Blender --background --python (Join-Path $Root 'Art\Sandbox\Scripts\build_3d_celestials.py') -- $Root
if ($LASTEXITCODE -ne 0) { throw "3D celestials script failed ($LASTEXITCODE)" }

Write-Host '=== 4. Build & EEVEE-Render 3D 6-Path Fleets, Stations & Panorama (Blender 5.2.1) ==='
& $Blender --background --python (Join-Path $Root 'Art\Sandbox\Scripts\build_3d_fleets_and_panorama.py') -- $Root
if ($LASTEXITCODE -ne 0) { throw "3D fleets & panorama script failed ($LASTEXITCODE)" }

Write-Host '=== 5. Review Output Summary ==='
Get-ChildItem -LiteralPath (Join-Path $Root 'Art\Sandbox\Review') -Recurse -Include '*.png','*.blend','*.aseprite','*.json' |
    Where-Object { $_.FullName -notmatch '\\sprites\\' } |
    Select-Object FullName, Length | Format-Table -AutoSize
Write-Host 'ART_REVIEW_PIPELINE_OK'
