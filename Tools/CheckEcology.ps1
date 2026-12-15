#requires -Version 7
# Validate the published 0.9.12 evidence offline, without launching the game.
[CmdletBinding()]
param([switch]$IncludePackage, [switch]$IncludeEndurance)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path $PSScriptRoot
$reports = Join-Path $root 'Reports'
$group = Join-Path $reports '资源版-对账'
& "$PSScriptRoot\Resume.ps1" -CheckOnly
function Confirm-Record([bool]$Test,[string]$Label) {
    if (!$Test) { throw "资源版验证失败 $Label" }
}
$sha = ((Get-Content -LiteralPath "$reports\资源版-SHA256.txt" -Raw) -split '\s+')[0]
Confirm-Record ($sha -cmatch '^[A-F0-9]{64}$') '缺少包校验值'
if ($IncludePackage) {
    $zip = Join-Path $root 'Builds\白湾寒潮-资源版-win64.zip'
    Confirm-Record ((Get-FileHash -LiteralPath $zip).Hash -ceq $sha) '压缩包摘要'
}
$spec = Get-Content -LiteralPath "$reports\资源版-模拟基准.md" -Raw
Confirm-Record ($spec.Contains('通过 97/97 组，失败 0 组') -and [regex]::Matches($spec,'(?m)^## 通过 · ').Count -eq 97) '97 组测试结果'
$ref = @(Import-Csv -LiteralPath "$reports\资源版-旧档基准\起点.csv")
Confirm-Record ($ref.Count -eq 4 -and ($ref | Measure-Object 物流检查 -Sum).Sum -eq 192) '流畅版对照起点'
foreach ($r in $ref) {
    $old = Get-Content -LiteralPath "$reports\资源版-旧档基准\$($r.文件).json" -Raw | ConvertFrom-Json
    Confirm-Record ($old.Seed -eq 20261212 -and $old.RuleVersion -eq 'M7.2' -and $old.FormatVersion -eq 4 -and $old.Id -ceq $r.文件) $r.开局
}
$slots = @(Get-ChildItem -LiteralPath "$group\林场样档" -File -Filter '*.json' | ForEach-Object {
    Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json
})
$origin = @($slots | Where-Object Kind -eq Manual)
Confirm-Record ($slots.Count -eq 3 -and $origin.Count -eq 1) '林场起点与两条分支'
$seen = @{}
foreach ($s in $slots) {
    Confirm-Record ($s.RuleVersion -ceq 'E1.0' -and $s.FormatVersion -eq 5 -and $s.Seed -eq 20261212 -and !$seen[$s.Id]) '资源版样档'
    $seen[$s.Id] = $true
    if ($s.Kind -ne 'Manual') {
        Confirm-Record ($s.ParentRevisionId -ceq $origin[0].RevisionId) '两条历史必须出自同一修订'
    }
}
$trace = @(Import-Csv -LiteralPath "$group\林场逐日对照.csv")
Confirm-Record ($trace.Count -eq 2212) '逐日记录数'
for ($i=0;$i -lt $trace.Count;$i++) {
    $r = $trace[$i]
    $day = $i -shr 1
    $closed = ($i % 2) -eq 1 -and $day -lt 740
    Confirm-Record ($r.分支 -ceq '甲乙'[$i % 2].ToString() -and [int]$r.相对日 -eq $day -and
        ([int]$r.年-3)*365+[int]$r.日-1 -eq $day -and [bool]::Parse($r.已封路) -eq $closed) "林场 $i 日期或通行状态"
    Confirm-Record ((26+[int]$r.已成熟) -eq ([int]$r.可采+[int]$r.已采伐) -and
        ([int]$r.可采+[int]$r.幼林+[int]$r.树桩) -eq 26 -and
        [int]$r.已采伐 -eq ([int]$r.场存+[int]$r.车载+[int]$r.已进城) -and
        [int]$r.场存 -in (0..12) -and [int]$r.车载 -ge 0) "林场 $i 守恒"
}
Confirm-Record ($trace[56].车载 -eq '1' -and $trace[57].场存 -eq '1' -and $trace[1301].场存 -eq '12' -and
    $trace[1599].已进城 -eq '0' -and $trace[1601].已进城 -eq '3' -and
    $trace[-2].已进城 -eq '18' -and $trace[-1].已进城 -eq '12' -and [decimal]$trace[-1].累计满仓天 -eq 117.675d) '林场分歧与复通'
$digests = @(Import-Csv -LiteralPath "$group\百年摘要.csv")
$ledger = @(Import-Csv -LiteralPath "$group\白湾石脊年账.csv")
Confirm-Record ($digests.Count -eq 100 -and $ledger.Count -eq 200) '百年记录数'
for ($i=0;$i -lt 100;$i++) {
    $d = $digests[$i]
    Confirm-Record ([int]$d.年 -eq ($i+1) -and $d.逐日摘要 -cmatch '^[A-F0-9]{64}$' -and
        $d.快进摘要 -ceq $d.逐日摘要 -and $d.访问地图摘要 -ceq $d.逐日摘要) "年度摘要 $i"
    $a = $ledger[2*$i]
    $b = $ledger[2*$i+1]
    foreach ($r in $a,$b) {
        Confirm-Record ([int]$r.年 -eq ($i+1) -and [int]$a.地区 -eq 0 -and [int]$b.地区 -eq 1 -and
            ([int]$r.林初+[int]$r.成熟) -eq ([int]$r.采伐+[int]$r.林末) -and
            [int]$r.矿初 -eq ([int]$r.开采+[int]$r.矿末) -and [int]$r.矿末 -ge 0 -and
            ([int]$r.水初+[int]$r.雨雪) -eq ([int]$r.水末+[int]$r.总用水) -and
            ([int]$a.本区取水+[int]$b.本区取水) -eq [int]$r.总用水 -and
            ([int]$r.鱼初+[int]$r.休养) -eq ([int]$r.鱼末+[int]$r.捕捞) -and
            ([int]$a.本区捕捞+[int]$b.本区捕捞) -eq [int]$r.捕捞 -and
            $r.本区捕捞 -eq $r.已卸鱼 -and [int]$r.人口 -ge 0) "白湾石脊 $i 收支"
    }
}
"LEDGERS_OK original=4 branches=2 days=1106 years=100"
$checks = @{}
foreach ($file in 'QA04-QA06','观察记录','影片记录','白湾双城-30s','远汐双文明-600s') {
    $content = Get-Content -LiteralPath "$reports\资源版-$file.txt" -Raw
    Confirm-Record ($content.Contains("SHA256 $sha") -and $content -cnotmatch 'VERIFY_FAILED|ERROR:|PACE_FAIL') "$file 包与记录"
    $checks[$file] = $content
}
Confirm-Record ($checks['QA04-QA06'].Contains('QA04_OK original=unchanged backup=unchanged') -and
    $checks['QA04-QA06'] -match 'QA06_OK left=(\d+) right=(\d+) .*?load_ms=([\d.]+) pair_ms=([\d.]+)' -and
    [int]$Matches[1] -ge 100000 -and [int]$Matches[2] -ge 100000 -and [double]$Matches[3] -le 5000 -and
    [double]$Matches[4] -le 10000) '10 万条历史存读及备份'
Confirm-Record ([regex]::Matches($checks['观察记录'],'ECO_CHECK_OK resolution=.*?fonts=100\+125').Count -eq 2 -and
    [regex]::Matches($checks['观察记录'],'ECO_WATER_OK hulls=730').Count -eq 2 -and
    [regex]::Matches($checks['观察记录'],'ECO_RUIN_OK .*? ore=0 crew=0').Count -eq 2) '两种分辨率、双港和旧址'
foreach ($res in '1280x720','1920x1080') {
    Confirm-Record (@(Get-ChildItem -LiteralPath "$reports\资源版-生态观察\$res" -Filter '*.png').Count -eq 37) "$res 截图数"
}
Confirm-Record ($checks['影片记录'].Contains('ECO_FILM_OK frames=3600 fps=12 seconds=300 proof=False')) '影片时长'
if ($IncludePackage) {
    $filmHash = (Get-FileHash -LiteralPath "$reports\资源版-林场的两种结局.mp4").Hash
    Confirm-Record ($checks['影片记录'].Contains("MP4 SHA256 $filmHash")) '影片校验值'
}
foreach ($test in '白湾双城-30s','远汐双文明-600s') {
    $full = $test.StartsWith('远汐')
    $seconds = if ($full) { 600 } else { 30 }
    $marker = if ($full) { 'PACE_OK ' } else { 'PACE_SMOKE ' }
    $run = @(Import-Csv -LiteralPath "$reports\资源版-$test.csv")
    $intervals = [double[]]$run.frame_ms
    [array]::Sort($intervals)
    $p95 = $intervals[[Math]::Ceiling($intervals.Count*.95)-1]
    $paused = @($run | Where-Object { [double]$_.pause_ms -gt 0 })
    $worst = ($paused | Measure-Object pause_ms -Maximum).Maximum
    Confirm-Record ($checks[$test].Contains($marker) -and $checks[$test].Contains("frames=$($run.Count) zoom=") -and
        $checks[$test].Contains('replay_equal=True') -and [double]$run[-1].elapsed_ms -ge 1000*$seconds -and
        [int]$run[-1].zoom_steps -ge ($seconds*4-1) -and $paused.Count -ge $seconds/10 -and $p95 -le 33 -and
        $worst -lt 200) "$test 操作与帧耗时"
    "FRAMES_OK $test frames=$($run.Count) p95_ms=$p95 pause_ms=$worst"
}
if ($IncludeEndurance) {
    . "$PSScriptRoot\LongRunEvidence.ps1"
    Confirm-ArchivedEndurance $reports $sha -Tag 资源版
    'QA07 独立复算通过'
} else { 'QA07 另验。完整 24 小时结束后加 -IncludeEndurance 复核。' }
