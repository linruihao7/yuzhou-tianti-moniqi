#requires -Version 7.0
# Compare game viewport captures only. No desktop access or image writes.
[CmdletBinding()]
param(
    [string]$Baseline = '街巷版',
    [string]$Candidate = '流畅版',
    [ValidateSet('全部','八时代','城外','风格','地表复测')][string]$Group = '全部',
    [string]$BaselineDir,
    [string]$CandidateDir,
    [string]$Csv
)
$ErrorActionPreference = 'Stop'
$reports = Join-Path (Split-Path $PSScriptRoot) 'Reports'
if ($Group -eq '全部' -and ($BaselineDir -or $CandidateDir)) { throw '请指定自定义目录对应的 -Group。' }
if ($Csv -and [IO.Path]::GetExtension($Csv) -ne '.csv') { throw '请使用 .csv 输出路径。' }

function Get-CaptureSet([string]$Version, [string]$Directory) {
    $files = @{}
    if ($Group -eq '全部') {
        $prefix = "$Version-"
        foreach ($item in Get-ChildItem -LiteralPath $reports -Filter '*.png' -File) {
            if ($item.Name.StartsWith($prefix)) { $files[$item.Name.Substring($prefix.Length)] = $item.FullName }
        }
        if (!$files.Count) { throw "$Version 缺少独立场景截图。" }
        $groups = '八时代','城外','风格','地表复测'
    } else { $groups = @($Group) }
    foreach ($name in $groups) {
        $path = if ($Directory) { $Directory } else { Join-Path $reports "$Version-$name" }
        $base = (Get-Item -LiteralPath $path).FullName
        $images = @(Get-ChildItem -LiteralPath $base -File -Recurse -Filter '*.png')
        if (!$images.Count) { throw "$path 没有截图。" }
        foreach ($item in $images) {
            $files["$name/" + [IO.Path]::GetRelativePath($base,$item.FullName)] = $item.FullName
        }
    }
    return $files
}

$old = Get-CaptureSet $Baseline $BaselineDir
$new = Get-CaptureSet $Candidate $CandidateDir
foreach ($name in $old.Keys) { if (!$new.ContainsKey($name)) { throw "$Candidate 缺图 $name" } }
foreach ($name in $new.Keys) { if (!$old.ContainsKey($name)) { throw "$Baseline 缺图 $name" } }

if (!('Cosmos.SurfacePixels' -as [type])) {
    Add-Type -CompilerOptions '/optimize' -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace Cosmos {
    public static class SurfacePixels {
        // Compare decoded ARGB, including alpha in equality. RGB error and
        // threshold counts cover colour channels only, once per affected pixel.
        public static long[] Compare(IntPtr a, int sa, IntPtr b, int sb, int w, int h) {
            var left = new int[w];
            var right = new int[w];
            long different = 0, sum = 0, over8 = 0, over32 = 0;
            int maximum = 0, x0 = w, x1 = -1, y0 = h, y1 = -1, over1 = 0;
            for (int y = 0; y < h; ++y) {
                Marshal.Copy(a + sa*y, left, 0, w);
                Marshal.Copy(b + sb*y, right, 0, w);
                for (int x = 0; x < w; ++x) {
                    int p = left[x], q = right[x];
                    if (p == q) continue;
                    ++different;
                    int r = Math.Abs(((p >> 16) & 255) - ((q >> 16) & 255));
                    int g = Math.Abs(((p >> 8) & 255) - ((q >> 8) & 255));
                    int blue = Math.Abs((p & 255) - (q & 255));
                    int m = Math.Max(r, Math.Max(g,blue));
                    sum += r + g + blue;
                    if (m > 1) {
                        ++over1;
                        x0 = Math.Min(x0,x); x1 = Math.Max(x1,x);
                        y0 = Math.Min(y0,y); y1 = y;
                    }
                    if (m > 8) ++over8;
                    if (m > 32) ++over32;
                    maximum = Math.Max(maximum,m);
                }
            }
            return new long[] { different, sum, over8, over32, maximum, over1, x0, x1, y0, y1 };
        }
    }
}
'@
}

$mode = [Drawing.Imaging.ImageLockMode]::ReadOnly
$format = [Drawing.Imaging.PixelFormat]::Format32bppArgb
[long]$pixels = 0
[long]$sum = 0
$rows = foreach ($name in $old.Keys | Sort-Object) {
    $a = $b = $left = $right = $null
    try {
        $a = [Drawing.Bitmap]::new($old[$name])
        $b = [Drawing.Bitmap]::new($new[$name])
        if ($a.Width -ne $b.Width -or $a.Height -ne $b.Height) { throw "截图尺寸不一致 $name" }
        $area = [Drawing.Rectangle]::new(0,0,$a.Width,$a.Height)
        $left = $a.LockBits($area,$mode,$format)
        $right = $b.LockBits($area,$mode,$format)
        $diff = [Cosmos.SurfacePixels]::Compare($left.Scan0,$left.Stride,$right.Scan0,$right.Stride,$a.Width,$a.Height)
        $size = [long]$a.Width * $a.Height
        $pixels += $size
        $sum += $diff[1]
        [pscustomobject]@{
            Image = $name
            Width = $a.Width
            Height = $a.Height
            Changed = $diff[0]
            MeanAbsoluteRGB = [Math]::Round($diff[1] / (3 * $size), 9)
            Over1 = $diff[5]
            BoundsOver1 = if ($diff[5]) { "x=$($diff[6])..$($diff[7]) y=$($diff[8])..$($diff[9])" } else { '' }
            Over8 = $diff[2]
            Over32 = $diff[3]
            MaxRGB = $diff[4]
        }
    } finally {
        if ($left) { $a.UnlockBits($left) }
        if ($right) { $b.UnlockBits($right) }
        if ($a) { $a.Dispose() }
        if ($b) { $b.Dispose() }
    }
}
if ($Csv) { $rows | Export-Csv -LiteralPath $Csv -NoTypeInformation -Encoding utf8BOM }
$equal = @($rows | Where-Object Changed -EQ 0).Count
$changed = ($rows | Measure-Object Changed -Sum).Sum
$over8 = ($rows | Measure-Object Over8 -Sum).Sum
$over32 = ($rows | Measure-Object Over32 -Sum).Sum
$maximum = ($rows | Measure-Object MaxRGB -Maximum).Maximum
"$Group 共 $($old.Count) 张，逐像素完全一致 $equal 张。差异像素 $changed / $pixels。"
"RGB 平均绝对差 $([Math]::Round($sum/(3*$pixels),9))，最大通道差 $maximum。单通道差超过 8 的像素 $over8，超过 32 的像素 $over32。"
