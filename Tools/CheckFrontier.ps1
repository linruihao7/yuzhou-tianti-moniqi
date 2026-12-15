#requires -Version 7
# Reconcile the published traces offline. No display, game process or user saves.
[CmdletBinding()]
param([switch]$IncludePackage,[switch]$IncludeEndurance)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path $PSScriptRoot
$path = Join-Path $root 'Reports'
$ledger = Join-Path $path '拓荒版-对账'
& "$PSScriptRoot\Resume.ps1" -CheckOnly
function Confirm-Record([bool]$Valid,[string]$Reason) {
    if (!$Valid) { throw "拓荒版证据不一致，$Reason" }
}
$sha = ((Get-Content -LiteralPath "$path\拓荒版-SHA256.txt" -Raw) -split '\s+')[0]
Confirm-Record ($sha -cmatch '^[A-F0-9]{64}$') '包校验值'
$proof = Get-Content -LiteralPath "$path\拓荒版-对账.txt" -Raw
$tests = Get-Content -LiteralPath "$path\拓荒版-模拟基准.md" -Raw
Confirm-Record ($tests.Contains('通过 103/103 组，失败 0 组') -and [regex]::Matches($tests,'(?m)^## 通过 · ').Count -eq 103) '103 组回归'
$slots = @(Get-ChildItem -LiteralPath "$ledger\矿镇样档" -File -Filter '*.json' | ForEach-Object {
    Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json
})
$original = @($slots | Where-Object Kind -eq Manual)
Confirm-Record ($slots.Count -eq 4 -and $original.Count -eq 1 -and @($slots.Id | Sort-Object -Unique).Count -eq 4) '一份起点和三份样档'
foreach ($slot in $slots) {
    Confirm-Record ($slot.Seed -eq 20261212 -and $slot.FormatVersion -eq 6 -and $slot.RuleVersion -ceq 'F1.0') $slot.Id
    if ($slot.Kind -ne 'Manual') {
        Confirm-Record ($slot.Kind -eq 'Branch' -and $slot.ParentRevisionId -ceq $original[0].RevisionId -and
            $proof.Contains("start=$($original[0].Id) slot=$($slot.Id) ")) '分支必须来自同一修订'
    }
}
$people = @(Import-Csv -LiteralPath "$ledger\世界人口核对.csv")
$history = @(Import-Csv -LiteralPath "$ledger\矿镇逐年对照.csv")
Confirm-Record ($people.Count -eq 42 -and $history.Count -eq 42) '三条十四年历史'
foreach ($line in 'A','B','C') {
    $rows = @($people | Where-Object 分支 -eq $line)
    $bay = @($history | Where-Object 分支 -eq $line)
    Confirm-Record ($rows.Count -eq 14 -and $bay.Count -eq 14) "分支 $line"
    $last = 2144
    for ($i=0;$i -lt 14;$i++) {
        $p=$rows[$i]
        $c=$bay[$i]
        Confirm-Record ([int]$p.年 -eq 8+$i -and $p.年 -eq $c.已结算年 -and [int]$p.期初世界人口 -eq $last -and
            $last+[int]$p.出生-[int]$p.死亡 -eq [int]$p.期末总人口 -and
            [int]$p.期末在住+[int]$p.期末在途 -eq [int]$p.期末总人口 -and
            [int]$c.本文明在住+[int]$c.本文明在途 -eq [int]$c.本文明总人口) "$line $($p.年) 年人口"
        $last = [int]$p.期末总人口
    }
    $depart = $line -ne 'B'
    Confirm-Record ($bay[0].本文明总人口 -eq '1083' -and
        [int]$bay[0].队员 -eq 128*[int]$depart -and [int]$bay[0].母城余粮 -eq 122-28*[int]$depart -and
        [int]$bay[1].新城人口 -eq 128*[int]$depart -and [int]$bay[1].新城余粮 -eq 15*[int]$depart) "$line 首次决定及建城"
}
$resources = @(Import-Csv -LiteralPath "$ledger\拓荒队收支.csv")
Confirm-Record (($resources.分支 -join '') -eq 'AC') '须有两支队伍'
foreach ($row in $resources) {
    Confirm-Record ($row.结局 -eq '建城' -and $row.人数 -eq '128' -and $row.口粮 -eq '28' -and $row.工具 -eq '8' -and
        [int]$row.口粮 -eq [int]$row.耗粮+[int]$row.入库 -and [int]$row.工具 -eq [int]$row.消耗+[int]$row.退回) '口粮和工具结算'
}
$base = @(Import-Csv -LiteralPath "$ledger\百年摘要.csv")
foreach ($prefix in '','封路') {
    $years = @(Import-Csv -LiteralPath "$ledger\$($prefix)百年摘要.csv")
    $towns = Import-Csv -LiteralPath "$ledger\$($prefix)百年聚落图.csv" | Group-Object 年 -AsHashTable -AsString
    Confirm-Record ($years.Count -eq 100 -and $towns.Count -eq 100) '百年地图'
    foreach ($n in 1..100) {
        $ann = $years[$n-1]
        $live = @($towns["$n"] | Where-Object 停止 -eq '0')
        Confirm-Record ([int]$ann.年 -eq $n -and $live.Count -eq [int]$ann.在住城镇 -and
            ($live | Measure-Object 人数 -Sum).Sum+[int]$ann.在途 -eq [int]$ann.世界人口) "$prefix $n 年地图与人口"
        if (!$prefix) {
            Confirm-Record ($ann.逐日 -cmatch '^[0-9A-F]{64}$' -and $ann.快进 -ceq $ann.逐日 -and $ann.访问地图 -ceq $ann.逐日) "$n 年三路重演"
        } elseif ($n -le 8) {
            Confirm-Record (($ann.摘要 -ceq $base[$n-1].逐日) -eq ($n -lt 8)) "$n 年首次分歧"
        }
    }
    $valley = @($towns['37'] | Where-Object 地名 -eq 南谷)
    $expected = if ($prefix) { '37,240,0' } else { '9,162,2574' }
    Confirm-Record ($valley.Count -eq 1 -and "$($valley[0].创建),$($valley[0].人数),$($valley[0].余粮)" -eq $expected) "$prefix 第 37 年南谷"
}
'FRONTIER_LEDGER_OK slots=4 routes=3 annual=42 maps=200'
$logs = @{}
foreach ($name in 'QA04-QA06','观察记录','实地记录','QA07短测','白湾双城-30s','远汐双文明-600s') {
    $log = Get-Content -LiteralPath "$path\拓荒版-$name.txt" -Raw
    Confirm-Record ($log.Contains("SHA256 $sha") -and $log -cnotmatch 'VERIFY_FAILED|ERROR:|PACE_FAIL') "$name 版本及日志"
    $logs[$name]=$log
}
$screen = $logs['实地记录']
foreach ($line in 'A','B') {
    $digest = [regex]::Match($proof,"PLAYABLE_$line digest=([A-F0-9]{64})").Groups[1].Value
    Confirm-Record ($digest -and [regex]::Matches($screen,"FRONTIER_TRIAL_OK .* $line=$digest").Count -eq 2) "$line 双分辨率实机和独立模拟"
}
foreach ($res in '1280x720','1920x1080') {
    $dimensions = $res.Replace('x',', ')
    Confirm-Record ($screen.Contains("FRONTIER_CHECK_OK resolution=($dimensions) fonts=100+125") -and
        $logs['观察记录'].Contains("ECO_CHECK_OK resolution=($dimensions) fonts=100+125") -and
        @(Get-ChildItem "$path\拓荒版-实地观察\$res" -Filter '*.png').Count -eq 39 -and
        @(Get-ChildItem "$path\拓荒版-生态观察\$res" -Filter '*.png').Count -eq 37) "$res 实机及截图"
}
Confirm-Record ([regex]::Matches($screen,'FRONTIER_CAMP stage=').Count -eq 10 -and
    [regex]::Matches($screen,'FRONTIER_RUINS_OK old=1 revived=6 last=6 ore=0').Count -eq 2 -and
    $screen.Contains('FRONTIER_CLIP_OK frames=288 fps=12 seconds=24')) '营地、重建和影片'
Confirm-Record ($logs['QA04-QA06'].Contains('QA04_OK original=unchanged backup=unchanged') -and
    $logs['QA04-QA06'] -match 'QA06_OK left=(\d+) right=(\d+) .*?load_ms=([\d.]+) pair_ms=([\d.]+)' -and
    [int]$Matches[1] -ge 100000 -and [int]$Matches[2] -ge 100000 -and [double]$Matches[3] -le 5000 -and
    [double]$Matches[4] -le 10000) '十万条历史读档和恢复'
Confirm-Record ($logs['QA07短测'] -match 'QA07_SMOKE .*digest=([A-F0-9]{64})' -and $proof.Contains("ENDURANCE_RULES $($Matches[1]) ")) '稳定性短测规则'
if ($IncludePackage) {
    $zip = Join-Path $root 'Builds\白湾寒潮-拓荒版-win64.zip'
    Confirm-Record ((Get-FileHash -LiteralPath $zip).Hash -ceq $sha) '压缩包摘要'
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        foreach ($item in $archive.Entries) {
            if (!$item.Name) { continue }
            Confirm-Record ($item.FullName.StartsWith('白湾寒潮-拓荒版/') -and !$item.FullName.Contains('..')) '包内路径'
            $file = Join-Path "$root\Builds" $item.FullName
            $stream = $item.Open()
            try { $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) }
            finally { $stream.Dispose() }
            Confirm-Record ($hash -ceq (Get-FileHash -LiteralPath $file).Hash) $item.FullName
        }
        "PACKAGE_OK files=$($archive.Entries.Count) sha=$sha"
    } finally { $archive.Dispose() }
    $mp4 = (Get-FileHash -LiteralPath "$path\拓荒版-矿镇的第二次选择.mp4").Hash
    Confirm-Record ($screen.Contains("MP4 SHA256 $mp4")) '实机片段'
}
foreach ($seconds in 30,600) {
    $name = if ($seconds -eq 30) { '白湾双城-30s' } else { '远汐双文明-600s' }
    $log = $logs[$name]
    $marker = if ($seconds -eq 30) { 'PACE_SMOKE ' } else { 'PACE_OK ' }
    $data = @(Import-Csv -LiteralPath "$path\拓荒版-$name.csv")
    $times = [double[]]$data.frame_ms
    [array]::Sort($times)
    $p95 = $times[[Math]::Ceiling($times.Count*.95)-1]
    $pauses = @($data | Where-Object { [double]$_.pause_ms -gt 0 })
    $worst = ($pauses | Measure-Object pause_ms -Maximum).Maximum
    Confirm-Record ($log.Contains($marker) -and $log.Contains('replay_equal=True') -and $log.Contains("frames=$($data.Count) zoom=") -and
        [double]$data[-1].elapsed_ms -ge $seconds*1000 -and [int]$data[-1].zoom_steps -ge $seconds*4-1 -and
        $pauses.Count -ge $seconds/10 -and $p95 -le 33 -and $worst -lt 200) "$name 帧耗时和重演"
    "FRAMES_OK $name frames=$($data.Count) p95_ms=$p95 pause_ms=$worst"
}
if ($IncludeEndurance) {
    . "$PSScriptRoot\LongRunEvidence.ps1"
    Confirm-ArchivedEndurance $path $sha -Tag 拓荒版
    'QA07 独立复算通过'
} else { 'QA07 短测与完整长跑分开。24 小时结束后加 -IncludeEndurance 复核。' }
