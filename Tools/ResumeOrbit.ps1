#requires -Version 7
# 星际更新沿用独立的任务表与证据，不改写 T、U 进度。
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$homePath = Split-Path $PSScriptRoot
$original = @{
    '星际文明演化更新规划.md' = 'DA93724746175B83512555378521479043CD23312CB709ED9BF88C0C24B1CB60'
    '星际文明演化更新清单.csv' = '3DD664C6A9FB317EE7364ED8854C6B7EDDEF3CE5D2D77EBFED5C4426054B5641'
}
foreach ($item in $original.GetEnumerator()) {
    if ((Get-FileHash -LiteralPath "$homePath\Docs\$($item.Key)" -Algorithm SHA256).Hash -cne $item.Value) {
        throw "星际规划原件已变化 $($item.Key)，请先核对原件和换行格式，勿直接替换校验值。"
    }
}
$spec = Import-Csv -LiteralPath "$homePath\Docs\星际文明演化更新清单.csv" -Encoding utf8
$work = Import-Csv -LiteralPath "$homePath\星际文明演化更新进度.csv" -Encoding utf8
if ($work.Count -ne 90 -or $spec.Count -ne 90) { throw '星际进度必须保留 S001–084 和 X01–06。' }
$fields = $spec[0].PSObject.Properties.Name
if (($fields -join '|') -cne ($work[0].PSObject.Properties.Name -join '|')) { throw '星际清单列名或顺序不符。' }
$fixed = $fields | Where-Object { $_ -notin '状态','经办人','实际人日','证据位置' }
$done = @{}
$next = @()
for ($i = 0; $i -lt $work.Count; $i++) {
    $row = $work[$i]
    $code = $spec[$i].编号
    foreach ($name in $fixed) {
        if ($spec[$i].$name -cne $row.$name) { throw "$code 的 $name 与原清单不符" }
    }
    if ($row.状态 -notin '未开始','进行中','待验收','已验证','受阻','暂缓') { throw "$code 未知状态" }
    $pending = @($row.前置任务 -split '、' | Where-Object { $_ -ne '无' -and !$done.ContainsKey($_) })
    if ($pending.Count -and $row.状态 -in '已验证','待验收') { throw "$code 缺少前置验收 $pending" }
    if ($row.状态 -eq '已验证') {
        if (!$row.经办人.Trim() -or !$row.证据位置.Trim() -or
            !(Test-Path -LiteralPath "$homePath\$($row.证据位置)" -PathType Leaf) -or
            (Get-Item -LiteralPath "$homePath\$($row.证据位置)").Length -eq 0) { throw "$code 缺少经办人或验证材料" }
        $done[$code] = $true
    } elseif (!$pending.Count -and $code.StartsWith('S')) {
        $next += "$code $($row.工作项) [$($row.状态)]"
    }
}
$main = @($done.Keys | Where-Object { $_ -like 'S*' }).Count
$extra = $done.Count - $main
Write-Output "星际规划与原清单 90 项核对完成。主线自动验证 $main/84，可选 $extra/6。本人试玩单独记录。"
if ($next.Count) { Write-Output "星际下一步　$($next -join '　')" }
