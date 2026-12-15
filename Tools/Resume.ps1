#requires -Version 7
param(
    [ValidatePattern('^M[1-8]$')][string] $Stage,
    [ValidateRange(1,21)][int[]] $Chapters,
    [switch] $Full, [switch] $CheckOnly, [switch] $SelfTest
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$project = Split-Path $PSScriptRoot
$docs = Join-Path $project 'Docs'
$baseline = Get-Content -LiteralPath "$docs\规划基线.json" -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
$plan = '宇宙天体模拟器制作规划书.md'
$tasks = '制作任务清单.csv'
function Confirm-Source([string] $Name, [byte[]] $Bytes) {
    $actual = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($Bytes))
    if ($actual -cne $baseline.sources[$Name]) {
        throw "原件校验失败 $Name，实测 $actual。请比对 Docs 原件、桌面源文件和基准提交 $($baseline.sourceCommit)。"
    }
}
foreach ($name in @($plan, $tasks)) {
    Confirm-Source $name ([IO.File]::ReadAllBytes((Join-Path $docs $name)))
}
$raw = Get-Content -LiteralPath (Join-Path $docs $plan) -Encoding utf8 -Raw
$parts = [regex]::Split($raw,'(?m)(?=^## \d\d )')
if ($parts.Count -ne 22) { throw '应有 21 章及前言' }
$spec = @(Import-Csv -LiteralPath "$docs\$tasks" -Encoding utf8)
$progress = @(Import-Csv -LiteralPath "$project\制作任务进度.csv" -Encoding utf8)

function Confirm-Progress([array] $Rows) {
    if ($Rows.Count -ne 64 -or $spec.Count -ne 64) { throw '任务行数异常' }
    $done = @{}
    $fields = @('任务ID','阶段','周次','工作项','前置任务','计划人日','交付物','验收方法')
    for ($i = 0; $i -lt $spec.Count; $i++) {
        $row = $Rows[$i]
        $id = $spec[$i].任务ID
        foreach ($field in $fields) {
            if ($row.$field -cne $spec[$i].$field) { throw "$id 的 $field 与原清单不一致" }
        }
        if ($row.状态 -notin @('未开始','进行中','待验收','已通过','受阻','暂缓','用户免除')) { throw "$id 的状态未定义" }
        if ($row.状态 -eq '用户免除' -and ($id -notin @('T24','T56') -or
            'Docs/M8-验收变更.md' -notin ($row.验收记录 -split '、') -or
            !(Get-Content "$docs\M8-验收变更.md" -Raw -Encoding utf8).Contains('不用试玩记录了，你制作好，我完整试玩再来验收'))) {
            throw "$id 缺少对应的用户免除依据"
        }
        if ($row.状态 -notin '已通过','用户免除') { continue }
        foreach ($dep in ($row.前置任务 -split '、')) {
            if ($dep -ne '无' -and !$done.ContainsKey($dep)) { throw "$id 前置任务 $dep 尚未通过" }
        }
        $done[$id] = $true
        if (!$row.验收记录.Trim()) { throw "$id 缺少验收记录" }
        foreach ($ref in ($row.验收记录 -split '、')) {
            $file = [IO.Path]::GetFullPath((Join-Path $project $ref))
            if (!$file.StartsWith($project + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or
                !(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-Item -LiteralPath $file).Length -eq 0) {
                throw "$id 验收文件无效 $ref"
            }
        }
    }
}
Confirm-Progress $progress
. "$PSScriptRoot\LongRunEvidence.ps1"
if ($progress[56].状态 -eq '已通过') {
    $longHash = (Get-Content "$project\Reports\M8-SHA256.txt" -Raw).Split(' ')[0]
    Confirm-ArchivedEndurance "$project\Reports" $longHash
}
$pending = @($progress | Where-Object { $_.状态 -notin '已通过','用户免除' })
$waived = @($progress | Where-Object 状态 -eq '用户免除').Count
$passed = @($progress | Where-Object 状态 -eq '已通过').Count
$checkpoint = Get-Content -LiteralPath "$docs\接续记录.md" -Raw -Encoding utf8
function Confirm-Checkpoint([string] $Text) {
    $next = if ($pending.Count) { $pending[0].任务ID } else { '完成' }
    $summary = "验收进度  $passed/64  ·  用户免除  $waived  ·  最早待办  $next"
    if (!($Text -split '\r?\n' -ccontains $summary)) { throw "接续记录不同步，应为「$summary」" }
}
Confirm-Checkpoint $checkpoint
# 第二套规划独立维护。以 79cfbe8 中的 UTF-8 文本为准，兼容 Git 检出时的 BOM 和换行差异。
$updateHashes = @{
    '文明演化更新规划.md' = 'A4CB9B784F2D5E17B74BC1F1B21956355982EBA76D447D57581977E7D9571891'
    '文明演化更新规划.html' = '7D9100FD2A96BF803A0F184A93839F3D1C35AEEEECADDE6DA0B71BBEB3306A39'
    '文明演化更新清单.csv' = 'AB6A8E0BC7BDB893874B0246D55903127AECD3BFBB10C4E07D57EBE06401FF12'
}
function Confirm-UpdateSource([string]$Name, [string]$Text) {
    $bytes = [Text.Encoding]::UTF8.GetBytes($Text.Replace("`r`n","`n"))
    if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) -cne $updateHashes[$Name]) {
        throw "$Name 更新规划原件不一致。对照版本 79cfbe8，另存经确认的修订。"
    }
}
foreach ($name in $updateHashes.Keys) {
    Confirm-UpdateSource $name ([IO.File]::ReadAllText((Join-Path $docs $name)))
}
$updateSpec = @(Import-Csv -LiteralPath "$docs\文明演化更新清单.csv" -Encoding utf8)
$updates = @(Import-Csv -LiteralPath "$project\文明演化更新进度.csv" -Encoding utf8)
function Confirm-UpdateProgress([array]$Rows) {
    if ($Rows.Count -ne 40 -or $updateSpec.Count -ne 40) { throw '更新项目应有 40 行' }
    $fields = '任务ID','阶段','工作项','前置任务','估算人日下限','估算人日上限','交付物','验收方法'
    for ($i = 0; $i -lt $Rows.Count; $i++) {
        $item = $Rows[$i]
        $id = $updateSpec[$i].任务ID
        foreach ($field in $fields) {
            if ($item.$field -cne $updateSpec[$i].$field) { throw "$id 的 $field 与更新清单不一致" }
        }
        if ($item.状态 -notin '已验证','待验收') { continue }
        foreach ($ref in $item.证据 -split '、') {
            if (!$ref.Trim() -or !(Test-Path -LiteralPath (Join-Path $project $ref) -PathType Leaf)) {
                throw "$id 缺少更新证据 $ref"
            }
        }
    }
    if ($Rows[8].状态 -eq '已验证') {
        $hash = ((Get-Content "$project\Reports\资源版-SHA256.txt" -Raw) -split '\s+')[0]
        Confirm-ArchivedEndurance "$project\Reports" $hash -Tag 资源版
    }
    if ($Rows[15].状态 -eq '已验证') {
        $hash = ((Get-Content "$project\Reports\拓荒版-SHA256.txt" -Raw) -split '\s+')[0]
        Confirm-ArchivedEndurance "$project\Reports" $hash -Tag 拓荒版
    }
    . "$PSScriptRoot\ChapterEdition.ps1"
    $accept=@(21,26,31,35,40)
    foreach($n in 3..7) {
        $idx=$accept[$n-3]-1
        if($Rows[$idx].状态 -notin '已验证','待验收'){continue}
        $release=Get-CosmosEdition $n
        $tag=$release.Name
        $hash=((Get-Content "$project\Reports\$tag-SHA256.txt" -Raw) -split '\s+')[0]
        if($hash -cnotmatch '^[A-F0-9]{64}$'){throw "缺少 $tag 构建校验"}
        $reports=@{'实地记录'='CHAPTER_CHECK_OK';'QA04-QA06'='QA06_OK';'远汐双文明-600s'='PACE_OK';'QA07-短测'='QA07_SMOKE'}
        foreach($label in $reports.Keys){
            $body=(Get-Content "$project\Reports\$tag-$label.txt" -Raw)
            if(!$body.Contains($hash) -or !$body.Contains($reports[$label]) -or $body -match 'ERROR:|VERIFY_FAILED|PACE_FAIL') {
                throw "$tag 与 $label 验证不符"
            }
        }
        $proof=Get-Content "$project\Reports\$tag-对账.txt" -Raw
        if(!$proof.Contains('CHAPTER_PROOF_OK') -or !$proof.Contains("version=$($release.Version) rules=$($release.Rules)")){throw "$tag 对账异常"}
        if($Rows[$idx].状态 -eq '已验证') { Confirm-ArchivedEndurance "$project\Reports" $hash -Tag $tag }
    }
}
Confirm-UpdateProgress $updates
$nextUpdate = $updates | Where-Object 状态 -ne '已验证' | Select-Object -First 1
if ($nextUpdate) {
    Write-Output "文明演化更新规划原件与 40 项规格已核对。当前 $($nextUpdate.任务ID) $($nextUpdate.工作项) [$($nextUpdate.状态)] $($nextUpdate.说明)"
}
foreach ($active in $updates | Where-Object { $_.状态 -in '实装中','待验收' -and $_.任务ID -ne $nextUpdate.任务ID }) {
    Write-Output "另有 $($active.任务ID) $($active.工作项) [$($active.状态)] $($active.说明)"
}
foreach ($choice in '先看到壮阔星球，点一下就能落到文明地表','以观察为主，点居民跟随，偶尔改变自然条件','宇宙场景我觉得还是有些违和，就是感觉一个贴图在移动，没有真实感',
        '星系图的展示演示','整个星系图的展示还是不够拟真，像贴图一样在漂移，但是单个星球的展示就很棒了') {
    if (!$checkpoint.Contains($choice)) { throw "缺少观察版、轨道版或星系版用户原话，请对照对话和版本库恢复接续记录。" }
}

# 平衡表只统计十个自然样本。核对逐行观测结果，不能只信报告的汇总行。
function Confirm-EvolutionBalance([string] $Report, [string] $Phase) {
    $minimum = @{ M5 = 50; M6 = 63; M7 = 75 }[$Phase]
    $lastTask = @{ M5 = 40; M6 = 48; M7 = 55 }[$Phase]
    # M7 继续使用 M6 的建站平衡表，规则版本与摘要则取本次实际运行。
    $suite = if ($Phase -eq 'M5') { 'M5' } else { 'M6' }
    if ($Report -notmatch '通过 (\d+)/\1 组，失败 0 组' -or [int]$Matches[1] -lt $minimum -or
        [regex]::Matches($Report, '(?m)^## 通过 · ').Count -ne [int]$Matches[1] -or
        $Report -cnotmatch "规则版本 $Phase\.1，固定种子 20261212") { throw "$Phase 基准组数、规则或固定种子不符" }
    foreach ($id in 33..$lastTask) {
        if ($Report -notmatch "(?m)^## 通过 · T$id\s") { throw "$Phase 缺少 T$id 的通过记录" }
    }
    $sets = [regex]::Matches($Report, "(?s)<!-- ${suite}_BALANCE_BEGIN -->(.*?)<!-- ${suite}_BALANCE_END -->")
    if ($sets.Count -ne 1) { throw "$Phase 自然平衡表应有且只有一份" }
    $table = $sets[0].Groups[1].Value
    if ($table -cnotmatch "(?m)^${suite}_BALANCE_OK seeds=10 settled=(\d+) limit=30000000 followup=30\r?$") {
        throw "$Phase 缺少三千万年定居与三十年跟踪结果"
    }
    $claimed = [int]$Matches[1]
    $rows = @($table -split '\r?\n' | Where-Object { $_ -match '^\| ' -and $_ -notmatch '^\| 组别 ' })
    if ($rows.Count -ne 12) { throw "$Phase 应有十个自然样本与两个对照组" }
    $settled = 0
    $stationPattern = if ($suite -eq 'M6') { '—|[1-9][0-9]?|100' } else { '未实现' }
    for ($i = 0; $i -lt 12; $i++) {
        $seed = 20261212 + $i
        $label = if ($i -lt 10) { '宜居' } elseif ($i -eq 10) { '干热' } else { '紧缺' }
        if ($rows[$i] -cnotmatch "^\| $label \| $seed \| (—|\d+) \| (—|\d+) \| (\d+) \| ($stationPattern) \| (\d+) \| (存续|未定居|消亡) \| [0-9A-F]{12} \|$") {
            throw "$Phase 平衡表组别、固定种子或字段错误，第 $($i + 1) 行"
        }
        $first, $hunger, $migrants, $station, $population, $status = $Matches[1], $Matches[2], $Matches[3], $Matches[4], $Matches[5], $Matches[6]
        if ($suite -eq 'M6') {
            # 同一组固定种子，建站列单独追踪到 100 年，其他社会指标仍在第 30 年截止。
            $launchYear = if ($first -eq '—') { '—' } elseif ($label -eq '紧缺') { '19' } else { '30' }
            if ($station -cne $launchYear) { throw "$Phase 中继站激活年不符，种子 $seed" }
        }
        if ($i -eq 0) { $firstCity = $first }
        if ($label -eq '干热' -or ($label -eq '宜居' -and $first -eq '—')) {
            if ("$first/$hunger/$migrants/$population/$status" -ne '—/—/0/0/未定居') {
                throw "$Phase 未定居或干热对照的结算不符，种子 $seed"
            }
        } elseif ($label -eq '紧缺') {
            if ("$first/$hunger/$migrants/$population/$status" -ne '0/1/0/2512/存续') {
                throw "$Phase 紧缺对照的首年缺粮或三十年结算不符"
            }
        } else {
            if ([long]$first -lt 5000000 -or [long]$first -gt 30000000 -or [long]$first % 1000000 -ne 0 -or
                "$hunger/$migrants/$population/$status" -ne '—/0/403/存续') {
                throw "$Phase 自然定居时间或三十年结算不符，种子 $seed"
            }
            $settled++
        }
    }
    if ($settled -lt 8 -or $claimed -ne $settled -or !$table.Contains("自然定居 $settled/10，门槛 8/10")) {
        throw "$Phase 自然定居汇总与样本不一致或低于八成门槛"
    }
    return $firstCity
}

function Confirm-SaveChecksum([string] $RawSave, [string] $Expected, [string] $Name) {
    # 与 SaveCodec.CalculateChecksum 相同，保留字段顺序及数字原文，将 Checksum 置空后再计算。
    $doc = [Text.Json.JsonDocument]::Parse($rawSave, [Text.Json.JsonDocumentOptions]::new())
    $stream = [IO.MemoryStream]::new()
    $options = [Text.Json.JsonWriterOptions]::new()
    $options.Encoder = [Text.Encodings.Web.JavaScriptEncoder]::UnsafeRelaxedJsonEscaping
    $writer = [Text.Json.Utf8JsonWriter]::new($stream, $options)
    try {
        $writer.WriteStartObject()
        foreach ($property in $doc.RootElement.EnumerateObject()) {
            if ($property.Name -ceq 'Checksum') { $writer.WriteString('Checksum', '') }
            else { $property.WriteTo($writer) }
        }
        $writer.WriteEndObject()
        $writer.Flush()
        if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream.ToArray())) -cne $Expected) {
            throw "样档校验和不符 $Name"
        }
    } finally { $writer.Dispose(); $stream.Dispose(); $doc.Dispose() }
}

function Confirm-M5Samples([IO.FileInfo[]] $Files, [string] $Ecology, [string] $Industry, [long] $FirstCity) {
    if ($Files.Count -ne 2) { throw 'M5 应保留复杂生态与工业两个原初手动档' }
    $seen = @{}
    foreach ($file in $Files) {
        $rawSave = [IO.File]::ReadAllText($file.FullName)
        $save = ConvertFrom-Json -InputObject $rawSave -AsHashtable -Depth 64
        if ($save.Id -cne $file.BaseName -or $save.Id -cnotmatch '^[0-9a-f]{32}$' -or $save.Kind -cne 'Manual' -or
            $save.FormatVersion -ne 2 -or $save.RuleVersion -cne 'M5.1' -or !$save.State.Settings.Primordial -or
            $save.Seed -ne 20261212 -or $save.Checksum -cnotmatch '^[0-9A-F]{64}$') {
            throw "M5 原初手动档文件头异常 $($file.Name)"
        }
        Confirm-SaveChecksum $rawSave $save.Checksum $file.Name
        $state = $save.State
        if ($state.SocietyStart -eq -1) {
            if ($state.Digest -cne $Ecology -or $state.Biospheres[1].Stage -ne 2 -or
                $state.Reports.Count -ne 0 -or $state.Settlements.Count -ne 0) { throw 'M5 复杂生态档与读回记录不符' }
        } else {
            if ($state.Digest -cne $Industry -or $state.SocietyStart -ne $FirstCity * 31536000L -or
                $state.Reports.Count -ne 13 -or !$state.Developments[0].Workshop -or
                $state.Developments[0].Materials -ne 50) { throw 'M5 工业档与首城或工坊结算记录不符' }
        }
        $seen[$state.Digest] = $true
    }
    if ($seen.Count -ne 2) { throw 'M5 原初两份样档重复' }
}

function Confirm-EraLog([string] $Logs, [long] $First) {
    $eras = @([regex]::Matches($Logs, "(?m)^M5_ERA_OK   first=$first   agriculture=5   workshop=12   output=20   ruin=67   seed=rewound   hash=([A-F0-9]{64})\r?$") |
        ForEach-Object { $_.Groups[1].Value })
    $read = [regex]::Matches($Logs, '(?m)^M5_HANDOFF_READ   ecology=([A-F0-9]{64})   industry=([A-F0-9]{64})\r?$')
    if ([regex]::Matches($Logs, '(?m)^M5_(?:ERA_OK|HANDOFF_WRITE|HANDOFF_READ)').Count -ne 10 -or
        $eras.Count -ne 5 -or @($eras | Sort-Object -Unique).Count -ne 1 -or
        [regex]::Matches($Logs, '(?m)^M5_HANDOFF_WRITE   ecology\+industry\r?$').Count -ne 2 -or
        $read.Count -ne 3 -or @($read.Value | Sort-Object -Unique).Count -ne 1 -or
        $read[0].Groups[1].Value -ceq $read[0].Groups[2].Value -or $read[0].Groups[2].Value -cne $eras[0]) {
        throw 'M5 演化回放、科技突破、遗址或跨进程存档摘要不一致'
    }
    return @{ Ecology = $read[0].Groups[1].Value; Industry = $eras[0] }
}

function Confirm-M5Evidence([string] $Report, [string] $Logs, [IO.FileInfo[]] $Samples) {
    $first = Confirm-EvolutionBalance $Report 'M5'
    $era = Confirm-EraLog $Logs $first
    Confirm-M5Samples $Samples $era.Ecology $era.Industry $first
    Write-Output 'M5 已核对十个宜居种子、干热与紧缺对照、两份原初样档、五次演化回放、两次跨进程写出和三次重载。'
}

# M6 的三份结果要和合作预设的在轨存档一致。带光序的断点实验另跑到第 16 年。
function Confirm-CooperationRuns([string] $Report) {
    $sets = [regex]::Matches($Report, '(?s)<!-- M6_COOP_BEGIN -->(.*?)<!-- M6_COOP_END -->')
    if ($sets.Count -ne 1 -or
        [regex]::Matches($sets[0].Groups[1].Value, '(?m)^M6_COOP_OK seed=20261212 runs=3 checkpoints=10\r?$').Count -ne 1) {
        throw 'M6 缺少三次合作快进与十个断点的汇总'
    }
    $rows = @($sets[0].Groups[1].Value -split '\r?\n' | Where-Object { $_ -match '^\| ' -and $_ -notmatch '^\| 快进 ' })
    if ($rows.Count -ne 3) { throw 'M6 合作快进应恰好三次' }
    for ($i = 1; $i -le 3; $i++) {
        if ($rows[$i - 1] -cnotmatch "^\| $i \| 20261212 \| 13 \| 50 \| 50 \| 100 \| ([A-F0-9]{64}) \|$") {
            throw "M6 第 $i 次快进的种子、入轨年、双方出资或摘要错误"
        }
        if ($i -eq 1) { $online = $Matches[1] }
        elseif ($online -cne $Matches[1]) { throw 'M6 三次快进终点的完整摘要不一致' }
    }
    $points = [regex]::Matches($Report, '(?m)^\| (\d+) \| (\d+) \| [^|\r\n]+ \| (\d+) \| ([A-F0-9]{12}) \|\r?$')
    $times = @(31535999,31536000,63072000,63072017,189216000,220752000,252288000,378432000,409967999,409968000)
    $paid = @(0,0,0,0,0,0,20,100,100,100)
    if ($points.Count -ne 10) { throw 'M6 轨道建设前后应有十处磁盘断点' }
    for ($i = 0; $i -lt 10; $i++) {
        $row = $points[$i].Groups
        if ([int]$row[1].Value -ne ($i + 1) -or [long]$row[2].Value -ne $times[$i] -or
            [int]$row[3].Value -ne $paid[$i] -or $row[4].Value -cne $points[0].Groups[4].Value) {
            throw "M6 第 $($i + 1) 个存档断点的时刻、工程进度或维护期摘要异常"
        }
    }
    return $online
}

function Confirm-OrbitSamples([string] $Folder, [string] $Construction, [string] $Online) {
    $manifest = @(Get-Content -LiteralPath "$Folder\SHA256.txt" -Encoding utf8)
    $files = @(Get-ChildItem -LiteralPath $Folder -File -Filter '*.json')
    if ($manifest.Count -ne 2 -or $files.Count -ne 2) { throw 'M6 应有两份合作手动档及对应文件摘要' }
    $seen = @{}
    foreach ($entry in $manifest) {
        if ($entry -cnotmatch '^([0-9A-F]{64})  ([0-9a-f]{32}\.json)$') { throw 'M6 样档清单格式异常' }
        $expected, $name = $Matches[1], $Matches[2]
        $path = Join-Path $Folder $name
        if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -cne $expected) {
            throw "M6 样档文件校验失败 $name"
        }
        $rawSave = [IO.File]::ReadAllText($path)
        $save = ConvertFrom-Json -InputObject $rawSave -AsHashtable -Depth 64
        if ($save.Id -cne [IO.Path]::GetFileNameWithoutExtension($name) -or $save.Kind -cne 'Manual' -or
            $save.FormatVersion -ne 3 -or $save.RuleVersion -cne 'M6.1' -or $save.Seed -ne 20261212 -or
            $save.Checksum -cnotmatch '^[A-F0-9]{64}$') { throw "M6 合作样档文件头错误 $name" }
        Confirm-SaveChecksum $rawSave $save.Checksum $name
        $state = $save.State
        $year = $state.Reports.Count
        $building = $year -eq 8
        $hash = if ($building) { $Construction } else { $Online }
        if ($year -notin 8,13 -or $state.Seconds -ne $year * 31536000L -or $state.Digest -cne $hash -or
            $state.AnnualDigests.Count -ne $year -or $state.AnnualDigests[-1] -cne $hash -or
            $state.Settings.Primordial -or !$state.Settings.Cooperation -or !$state.Settings.NaturalPopulation -or
            $state.Settings.BayStock -ne 0 -or $state.Settings.RidgeStock -ne 240 -or
            @($state.Events | Where-Object { $null -ne $_.CommandId }).Count -ne 0 -or
            !$state.Relations.Contacted -or $state.Relations.Trust -ne 20 -or $state.Relations.FoodTotal -ne 9) {
            throw "M6 合作开局、社会年末、关系或读盘摘要不一致 $name"
        }
        $station = $state.Stations[1]
        $status = if ($building) { 'Building' } else { 'Online' }
        $investment = if ($building) { 20 } else { 100 }
        if ($station.PlanetId -ne 2 -or !$station.Joint -or $station.Status -cne $status -or
            $station.Invested -ne $investment -or $station.OwnerPaid -ne $investment / 2 -or
            $station.PartnerPaid -ne $investment / 2 -or $station.ProposedYear -ne 7 -or
            ($building -and ($station.ReadyYear -ne 0 -or $station.LaunchYear -ne 0)) -or
            (!$building -and ($station.ReadyYear -ne 12 -or $station.LaunchYear -ne 13))) {
            throw "M6 岬海工程阶段、出资或入轨时刻异常 $name"
        }
        $payments = @($state.OrbitHistory | Where-Object Kind -CEQ 'Contribute')
        if ($payments.Count * 10 -ne $investment) { throw "M6 合建出资笔数错误 $name" }
        $ledger = @{}
        foreach ($payment in $payments) {
            $key = "$($payment.Year)/$($payment.CivId)"
            $source = $state.DevelopmentHistory[$payment.DevelopmentId - 1]
            if ($ledger.ContainsKey($key) -or $payment.CivId -notin 0,1 -or $payment.Year -lt 8 -or
                $payment.Year -gt [Math]::Min($year,12) -or $payment.Amount -ne 10 -or
                $payment.Before - $payment.After -ne 10 -or $source.Id -ne $payment.DevelopmentId -or
                $source.Kind -cne 'Contribute' -or $source.Year -ne $payment.Year -or
                $source.CivId -ne $payment.CivId -or $source.Spent -ne 10 -or
                $source.MaterialsBefore -ne $payment.Before -or $source.MaterialsAfter -ne $payment.After) {
                throw "M6 双方出资与材料账不能互相印证 $key"
            }
            $ledger[$key] = $true
        }
        $seen[$year] = $true
    }
    if ($seen.Count -ne 2) { throw 'M6 缺少在建或在轨样档' }
}

function Confirm-OrbitLog([string] $Report, [string] $Logs, [string] $Phase) {
    $first = Confirm-EvolutionBalance $Report $Phase
    $null = Confirm-EraLog $Logs $first
    $online = Confirm-CooperationRuns $Report
    $quality = [regex]::Matches($Logs, '(?m)^M6_QUALITY_OK   runs=3   trust=20   ready=12   launch=13   paid=50\+50   paused=9   offline=16   restore=17   hash=([A-F0-9]{64})\r?$')
    $read = [regex]::Matches($Logs, '(?m)^M6_HANDOFF_READ   construction=([A-F0-9]{64})   online=([A-F0-9]{64})\r?$')
    if ([regex]::Matches($Logs, '(?m)^M6_(?:QUALITY_OK|HANDOFF_WRITE|HANDOFF_READ)').Count -ne 10 -or
        [regex]::Matches($Logs, '(?m)^M6_PAUSE_OK   stopped=10   resumed=11   stoppedAgain=12   retained=60\r?$').Count -ne 5 -or
        [regex]::Matches($Logs, '(?m)^M6_ARCHIVE_OK   former=1   current=3   independent=true\r?$').Count -ne 5 -or
        $quality.Count -ne 5 -or @($quality.Value | Sort-Object -Unique).Count -ne 1 -or
        $quality[0].Groups[1].Value -cne $online -or
        [regex]::Matches($Logs, '(?m)^M6_HANDOFF_WRITE   construction\+online\r?$').Count -ne 2 -or
        $read.Count -ne 3 -or @($read.Value | Sort-Object -Unique).Count -ne 1 -or
        $read[0].Groups[1].Value -ceq $online -or $read[0].Groups[2].Value -cne $online) {
        throw 'M6 合作复现、暂停、维护或跨进程样档读回记录与内核结果不符'
    }
    return @{ Construction = $read[0].Groups[1].Value; Online = $online }
}

function Confirm-M6Evidence([string] $Report, [string] $Logs, [string] $Folder) {
    $states = Confirm-OrbitLog $Report $Logs 'M6'
    Confirm-OrbitSamples $Folder $states.Construction $states.Online
    Write-Output 'M6 已核对演化与建站平衡、三次合作快进、十个磁盘断点、逐年出资、两份合作样档、五次场景验证及跨进程重载。'
}

# T55 要求秒级时序、存档与实际回传一致。T56 的多人记录安排见用户后续决定。
function Confirm-RadioRuns([string] $Report) {
    $sets = [regex]::Matches($Report, '(?s)<!-- M7_RADIO_BEGIN -->(.*?)<!-- M7_RADIO_END -->')
    if ($sets.Count -ne 1) { throw 'M7 应有一份通信回归表' }
    $table = $sets[0].Groups[1].Value
    if ([regex]::Matches($table, '(?m)^M7_RADIO_OK seed=20261212 checkpoints=10 send=0 deliver=275 decision=31536000 receive=31537274 replies=1 duplicates=0\r?$').Count -ne 1) {
        throw 'M7 通信断点或时刻、回传次数不符'
    }
    $results = [regex]::Matches($table, '(?m)^M7_RESULTS delivered=([A-F0-9]{64}) replied=([A-F0-9]{64}) silent=([A-F0-9]{64})\r?$')
    if ($results.Count -ne 1) { throw 'M7 应有送达、收到回信与沉默三份终点摘要' }
    $row = $results[0].Groups
    $ends = @{ Delivered = $row[1].Value; Replied = $row[2].Value; Silent = $row[3].Value }
    if (@($ends.Values | Sort-Object -Unique).Count -ne 3) { throw 'M7 沉默、送达与回信的摘要重复' }
    $ticks = @(0,1,274,275,276,31535999,31536000,31536001,31537273,31537274)
    $points = [regex]::Matches($table, '(?m)^\| (\d+) \| (\d+) \| [^|\r\n]+ \| (\d+) \| (\d+) \| ([A-F0-9]{12}) \|\r?$')
    if ($points.Count -ne $ticks.Count) { throw 'M7 需十处通信读盘断点' }
    for ($i = 0; $i -lt $ticks.Count; $i++) {
        $point = $points[$i].Groups
        $sent = if ($i -lt 6) { 1 } else { 2 }
        $delivered = if ($i -lt 3) { 0 } elseif ($i -lt 9) { 1 } else { 2 }
        if ([int]$point[1].Value -ne $i + 1 -or [long]$point[2].Value -ne $ticks[$i] -or
            [int]$point[3].Value -ne $sent -or [int]$point[4].Value -ne $delivered -or
            $point[5].Value -cne $ends.Replied.Substring(0,12)) { throw "M7 第 $($i + 1) 个通信断点不符" }
    }
    return $ends
}

function Confirm-RadioSamples([string] $Folder, [hashtable] $Ends) {
    $manifest = @(Get-Content -LiteralPath "$Folder\SHA256.txt" -Encoding utf8)
    $files = @(Get-ChildItem -LiteralPath $Folder -File -Filter '*.json')
    if ($manifest.Count -ne 2 -or $files.Count -ne 2) { throw 'M7 应有送达和回信两份手动档及文件摘要' }
    $seen = @{}
    foreach ($entry in $manifest) {
        if ($entry -cnotmatch '^([0-9A-F]{64})  ([0-9a-f]{32}\.json)$') { throw 'M7 样档清单格式错误' }
        $expected, $file = $Matches[1], $Matches[2]
        $path = Join-Path $Folder $file
        if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -cne $expected) { throw "M7 样档已被更改 $file" }
        $rawSave = [IO.File]::ReadAllText($path)
        $save = ConvertFrom-Json -InputObject $rawSave -AsHashtable -Depth 64
        if ($save.Id -cne [IO.Path]::GetFileNameWithoutExtension($file) -or $save.Kind -cne 'Manual' -or
            $save.FormatVersion -ne 4 -or $save.RuleVersion -cne 'M7.1' -or $save.Seed -ne 20261212 -or
            $save.Checksum -cnotmatch '^[A-F0-9]{64}$') { throw "M7 远汐样档文件头错误 $file" }
        Confirm-SaveChecksum $rawSave $save.Checksum $file
        $state = $save.State
        $preset = $state.Settings
        $clock = $state.Scheduler
        $events = $state.RadioHistory
        $messages = $state.Messages
        if (!$preset.Interstellar -or $preset.Cautious -or $preset.Opposite -or $preset.FirstTransmissionSeconds -ne 0 -or
            ($state.HomePlanets -join ',') -cne '2,3' -or !$state.Stations[1].Active -or !$state.Stations[2].Active -or
            $state.Seconds -notin 275,31537274 -or $state.Memories.Count -ne 0 -or $state.SkyHistory.Count -ne 0 -or
            $clock.NextCommandId -ne 1 -or @($state.Events | Where-Object { $null -ne $_.CommandId }).Count -ne 0 -or
            $clock.NextMessageId -ne $messages.Count + 1 -or $clock.InFlight.Count -ne 0 -or
            $clock.NextMessageSeconds -ne [long]::MaxValue -or !$state.RadioRelations.Contacted -or
            $state.RadioRelations.Alert -ne 0) { throw "M7 初始参数、在途队列或本地目击异常 $file" }
        if ($state.Seconds -eq 275) {
            if ($state.Digest -cne $Ends.Delivered -or $state.Reports.Count -ne 0 -or $messages.Count -ne 1 -or
                ($events.Kind -join ',') -cne 'Send,Deliver' -or ($events.Seconds -join ',') -cne '0,275' -or
                ($clock.AwaitingDecision -join ',') -cne '1' -or $state.RadioRelations.Trust -ne 5) {
                throw "M7 来信送达档应恰有一封待表决的信号 $file"
            }
        } else {
            if ($state.Digest -cne $Ends.Replied -or $state.Reports.Count -ne 1 -or $messages.Count -ne 2 -or
                ($events.Kind -join ',') -cne 'Send,Deliver,Reply,Return,Receive' -or
                ($events.Seconds -join ',') -cne '0,275,31536000,31536000,31537274' -or
                $clock.AwaitingDecision.Count -ne 0 -or $state.RadioRelations.Trust -ne 15 -or
                $events[2].Respond.Score -le $events[2].KeepSilent.Score) {
                throw "M7 已回信档的表决、回传、队列或关系不符 $file"
            }
        }
        for ($i = 0; $i -lt $events.Count; $i++) {
            $event = $events[$i]
            $endpoint = if ($i -in 0,4) { 0 } else { 1 }
            $letterId = if ($i -lt 3) { 1 } else { 2 }
            if ($event.Source -cne 'Interstellar' -or $event.Id -ne $i + 1 -or
                ($i -eq 0 -and $null -ne $event.PreviousId) -or ($i -gt 0 -and $event.PreviousId -ne $i) -or
                $event.MessageId -ne $letterId -or $event.CivId -ne $endpoint -or
                $event.PlanetId -ne $endpoint + 2 -or $event.RegionId -ne $endpoint * 4) {
                throw "M7 历史来源、节点或文明端点错误 $file"
            }
        }
        for ($i = 0; $i -lt $messages.Count; $i++) {
            $letter = $messages[$i]
            $dx = $letter.FromX - $letter.ToX
            $dy = $letter.FromY - $letter.ToY
            $distance = [Math]::Sqrt($dx * $dx + $dy * $dy)
            if ($letter.Source -cne 'Interstellar' -or $letter.Status -cne 'Delivered' -or $letter.Pattern -ne 0 -or
                $letter.Id -ne $i + 1 -or $letter.FromCivId -ne $i -or $letter.ToCivId -ne 1 - $i -or
                $letter.FromPlanetId -ne 2 + $i -or $letter.ToPlanetId -ne 3 - $i -or
                $letter.SentSeconds -ne $events[$i * 3].Seconds -or $letter.ArrivalSeconds -ne $events[$i * 3 + 1].Seconds -or
                [Math]::Abs($distance - $letter.Distance) -gt 1e-12 -or
                [Math]::Ceiling($distance * 500) -ne $letter.ArrivalSeconds - $letter.SentSeconds -or
                ($i -eq 0 -and $null -ne $letter.ReplyToId) -or ($i -eq 1 -and $letter.ReplyToId -ne 1)) {
                throw "M7 发射编号、坐标光程、到达刻度或回信引用异常 $file"
            }
        }
        $seen[$state.Digest] = $true
    }
    if ($seen.Count -ne 2) { throw 'M7 两份远汐来信样档重复' }
}

function Confirm-M7Evidence([string] $Report, [string] $Logs, [string] $Folder) {
    $null = Confirm-OrbitLog $Report $Logs 'M7'
    $ends = Confirm-RadioRuns $Report
    $result = [regex]::Matches($Logs, '(?m)^M7_RADIO_OK   send=0   deliver=275   decision=31536000   receive=31537274   replies=1   silent=1   sky=3   hash=([A-F0-9]{64})\r?$')
    $read = [regex]::Matches($Logs, '(?m)^M7_HANDOFF_READ   delivered=([A-F0-9]{64})   replied=([A-F0-9]{64})\r?$')
    if ([regex]::Matches($Logs, '(?m)^M7_(?:RADIO_OK|HANDOFF_WRITE|HANDOFF_READ)').Count -ne 10 -or
        [regex]::Matches($Logs, '(?m)^M7_EDGE_OK   lostCouncil=closed   repeatRegion=4   witness=1\r?$').Count -ne 5 -or
        $result.Count -ne 5 -or @($result.Value | Sort-Object -Unique).Count -ne 1 -or
        $result[0].Groups[1].Value -cne $ends.Replied -or
        [regex]::Matches($Logs, '(?m)^M7_HANDOFF_WRITE   delivered\+replied\r?$').Count -ne 2 -or
        $read.Count -ne 3 -or @($read.Value | Sort-Object -Unique).Count -ne 1 -or
        $read[0].Groups[1].Value -cne $ends.Delivered -or $read[0].Groups[2].Value -cne $ends.Replied) {
        throw 'M7 五次场景回归、两次跨进程写出或三次读回与通信基准不一致'
    }
    Confirm-RadioSamples $Folder $ends
    Write-Output 'M7 已核对演化与建站回归、十处通信读盘断点、五次场景验证、两份远汐样档及跨进程读回。'
}

if (!$Stage) { $Stage = if ($pending.Count) { $pending[0].阶段 } else { 'M8' } }
$Stage = $Stage.ToUpperInvariant()
Write-Output "规划 v$($baseline.version) 两份 SHA-256 一致，21 章，64 项规格、依赖和证据检查通过。实测通过 $passed/64，用户免除 $waived 项。"
if ($SelfTest) {
    function Assert-Rejected([string] $Label, [scriptblock] $Action, [string] $Expected) {
        try { & $Action } catch {
            if ($_.Exception.Message -notlike "*$Expected*") { throw }
            Write-Output "已拦截 $Label"
            return
        }
        throw "未拦截 $Label"
    }
    foreach ($source in @($plan,$tasks)) {
        $sample = [IO.File]::ReadAllBytes((Join-Path $docs $source))
        $sample[8] = $sample[8] -bxor 1
        Assert-Rejected "$source 单字节变更" { Confirm-Source $source $sample } '原件校验失败'
    }
    $copy = @($progress | ForEach-Object { $_.PSObject.Copy() })
    $copy[0].状态 = '用户免除'
    Assert-Rejected '任意免除其他任务' { Confirm-Progress $copy } '用户免除依据'
    $copy[0] = $progress[0].PSObject.Copy()
    $copy[11].验收方法 += '改写'
    Assert-Rejected '改写验收条件' { Confirm-Progress $copy } '验收方法'
    $copy[11] = $progress[11]
    $copy[0].状态 = '未开始'
    Assert-Rejected '跳过依赖' { Confirm-Progress $copy } '前置任务'
    $copy[0] = $progress[0].PSObject.Copy()
    $copy[0].验收记录 = ''
    Assert-Rejected '缺失验证证据' { Confirm-Progress $copy } '缺少验收记录'
    Assert-Rejected '漏掉末项' { Confirm-Progress $copy[0..62] } '任务行数'
    Assert-Rejected '接续记录过期' { Confirm-Checkpoint '验收进度  0/64  ·  最早未通过  T01' } '接续记录不同步'
    Assert-Rejected '更新规划缺页' { Confirm-UpdateSource '文明演化更新规划.md' '节选' } '更新规划原件不一致'
    $editedUpdates = @($updates | ForEach-Object { $_.PSObject.Copy() })
    $editedUpdates[4].验收方法 = '修改测试'
    Assert-Rejected '更新验收方法改写' { Confirm-UpdateProgress $editedUpdates } '验收方法'
    $editedUpdates[4].验收方法 = $updates[4].验收方法
    $editedUpdates[4].状态 = '已验证'
    $editedUpdates[4].证据 = ''
    Assert-Rejected '更新缺少实测证据' { Confirm-UpdateProgress $editedUpdates } '缺少更新证据'
    foreach ($section in 1..21) {
        if (!$parts[$section].StartsWith(('## {0:00} ' -f $section))) { throw "章节号错误 $section" }
    }
    foreach ($milestone in $baseline.chapters.Keys) {
        $blocks = @(& $PSCommandPath -Stage $milestone -Full | Where-Object {
            $_ -match '^## [0-9]{2} ' -and $_.Contains([char]10)
        })
        $expected = $baseline.chapters[$milestone]
        if ($blocks.Count -ne $expected.Count) { throw "$milestone 恢复的章节数错误" }
        for ($i = 0; $i -lt $blocks.Count; $i++) {
            if ($blocks[$i] -cne $parts[$expected[$i]] -or !$raw.Contains($blocks[$i])) {
                throw "$milestone 第 $($expected[$i]) 章内容与原件不符"
            }
        }
        Write-Output "$milestone 已按序逐字复核 $($blocks.Count) 个原文章节"
    }
    . "$PSScriptRoot\CheckMilestoneM8.ps1"
    foreach ($m in 'M1','M2','M3','M4','M5','M6','M7','M8') {
        # M8 可先核验反馈和无障碍，T57 仍需完整长跑，T63 留给用户最终验收。
        $threshold = if ($m -in 'M3','M7') { 7 } elseif ($m -eq 'M8') { 2 } else { 8 }
        if (@($progress | Where-Object { $_.阶段 -eq $m -and $_.状态 -eq '已通过' }).Count -lt $threshold) { continue }
        $benchmark = Get-Content -LiteralPath "$project\Reports\$m-模拟基准.md" -Raw -Encoding utf8
        $logs = (Get-Content -LiteralPath "$project\Reports\$m-客户端验证.txt","$project\Reports\$m-渲染记录.txt" -Encoding utf8) -join "`n"
        $minimum = @{ M1 = 11; M2 = 20; M3 = 28; M4 = 38; M5 = 50; M6 = 63; M7 = 75; M8 = 78 }[$m]
        if ($benchmark -notmatch '通过 (\d+)/\1 组，失败 0 组' -or [int]$Matches[1] -lt $minimum) { throw "$m 内核报告缺失通过依据" }
        $hashes = [regex]::Matches($logs, 'COSMOS_VERIFY_OK[^\r\n]*digest=([A-F0-9]{64})') | ForEach-Object { $_.Groups[1].Value }
        if (@($hashes).Count -ne 5 -or @($hashes | Sort-Object -Unique).Count -ne 1 -or
            !$logs.Contains('(1280, 720)') -or !$logs.Contains('(1920, 1080)')) { throw "$m 客户端验收环境或摘要不符" }
        if ($m -in 'M2','M3','M4','M5','M6','M7','M8' -and [regex]::Matches($logs, 'M2_WINTER_OK   A=20   B=760\+240   ridge=92   C=26   replays=3').Count -ne 5) {
            throw 'M2 白湾固定人口样本验证缺失'
        }
        if ($m -in 'M3','M4','M5','M6','M7','M8') {
            $replays = @([regex]::Matches($logs,'M3_SLICE_OK   firstFrame=forecast   aid=24\+60->84->26   empty=0   oral=2   anomaly=1   layers=4   replay=([A-F0-9]{64})') | ForEach-Object { $_.Groups[1].Value })
            $times = @([regex]::Matches($logs,'M3_FORECAST_MS=(\d+)') | ForEach-Object { [int]$_.Groups[1].Value })
            if ($replays.Count -ne 5 -or @($replays | Sort-Object -Unique).Count -ne 1 -or
                [regex]::Matches($logs,'M3_BOUNDARY_OK   partialAid=14   shortage=20   witnesses=0   laterArrival=240   oralFade=30y').Count -ne 5 -or
                $times.Count -ne 5 -or ($times | Measure-Object -Maximum).Maximum -ge 30000) {
                throw 'M3 首帧寒潮、四工具回放、跨年口述或定位边界校验缺失'
            }
            Write-Output "$m 已核对 T17–T23 五次场景回放与首帧时限。T24 三人独立试玩状态为「$($progress[23].状态)」。多人试玩以用户最新决定为准。"
        }
        if ($m -in 'M4','M5','M6','M7','M8') {
            $saved = @([regex]::Matches($logs,'M4_ARCHIVE_OK   cold=0   jump=240   B=240   C=26   synced=copy   replay=ordered   backup=isolated   rewind=nested   hash=([A-F0-9]{64})') | ForEach-Object { $_.Groups[1].Value })
            $branches = @([regex]::Matches($logs,'M4_HANDOFF_READ   B=([A-F0-9]{64})   C=([A-F0-9]{64})'))
            if ($saved.Count -ne 5 -or @($saved | Sort-Object -Unique).Count -ne 1 -or
                [regex]::Matches($logs,'M4_HANDOFF_WRITE   B\+C   10y').Count -ne 2 -or
                $branches.Count -ne 3 -or @($branches.Value | Sort-Object -Unique).Count -ne 1 -or
                $branches[0].Groups[1].Value -eq $branches[0].Groups[2].Value) {
                throw 'M4 快照回退、历史对照或跨进程重载证据不一致'
            }
            $points = [regex]::Matches($benchmark,'(?m)^\| (\d+) \| [\d,]+ \| [^|\r\n]+ \| ([A-F0-9]{12}) \| ([A-F0-9]{12}) \|\r?$')
            if ($points.Count -ne 10) { throw 'M4 应有两条历史各十个读盘断点' }
            for ($i = 0; $i -lt $points.Count; $i++) {
                $row = $points[$i].Groups
                if ([int]$row[1].Value -ne ($i+1) -or (($row[2].Value -eq $row[3].Value) -ne ($i -lt 3))) {
                    throw "M4 磁盘断点顺序或赐粮分歧位置不符，第 $($i+1) 行"
                }
            }
            Write-Output "$m 已核对两条历史各十个断点、五次分支回退与备份恢复、两次跨进程写出和三次重载。"
        }
        if ($m -eq 'M4') {
            $samples = Join-Path $project 'Reports/M4-存档样本'
            $manifest = @(Get-Content -LiteralPath "$samples/SHA256.txt" -Encoding utf8)
            if (@($manifest | Sort-Object -Unique).Count -ne 4) { throw 'M4 原始样档清单不完整' }
            foreach ($entry in $manifest) {
                if ($entry -cnotmatch '^([0-9A-F]{64})  ([0-9a-f]{32}\.json)$') { throw 'M4 样档文件名或校验值无效' }
                $path = Join-Path $samples $Matches[2]
                if ((Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash -cne $Matches[1]) { throw "M4 样档有变动 $path" }
            }
            Write-Output 'M4 已核对四份格式 1 的原始样档。'
        }
        if ($m -eq 'M5') {
            $samples = @(Get-ChildItem -LiteralPath "$project\Reports\M5-存档样本" -File -Filter '*.json')
            Confirm-M5Evidence $benchmark $logs $samples
        }
        if ($m -eq 'M6') {
            Confirm-M6Evidence $benchmark $logs "$project\Reports\M6-存档样本"
            Assert-Rejected '合作复现缺少一次快进' {
                Confirm-CooperationRuns ($benchmark.Replace('runs=3 checkpoints=10', 'runs=2 checkpoints=10'))
            } '缺少三次合作快进'
        }
        if ($m -eq 'M7') {
            Confirm-M7Evidence $benchmark $logs "$project\Reports\M7-存档样本"
            Assert-Rejected '通信报告出现重复回传' {
                Confirm-RadioRuns ($benchmark.Replace('replies=1 duplicates=0', 'replies=2 duplicates=1'))
            } '通信断点或时刻'
            Write-Output "T56 五人独立试玩状态为「$($progress[55].状态)」。两轮历史观察表均不计为实测成绩。"
        }
        if ($m -eq 'M8') { Confirm-EvidenceM8 $project $benchmark $logs }
        $archive = Join-Path $project "Builds\白湾寒潮-$m-win64.zip"
        $zipState = '压缩包不在当前检出目录'
        if (Test-Path -LiteralPath $archive -PathType Leaf) {
            $locked = Get-Content -LiteralPath "$project\Reports\$m-SHA256.txt" -Raw -Encoding utf8
            if (!$locked.StartsWith((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash)) { throw "$m 构建校验值不符" }
            $zipState = '压缩包 SHA-256 一致'
        }
        Write-Output "$m 已核对内核通过记录、五次客户端摘要与两种渲染尺寸，$zipState"
    }
    $vista = "$project\Reports\观察版"
    $runs = (Get-Content -LiteralPath "$vista-客户端验证.txt","$vista-渲染记录.txt" -Encoding utf8) -join "`n"
    $coverage = 'VISTA_OK  planet=1click  residents=pick+follow+pause+population  food=4  launch=13  edit=6  archive=save+restore  migration=follow  stories=5  F1+F2+CtrlS'
    if ([regex]::Matches($runs, [regex]::Escape($coverage)).Count -ne 5 -or
        $runs -notmatch 'VISTA_RUNTIME_OK  frames=779' -or $runs -match 'ERROR:|VERIFY_FAILED' -or
        $runs -notmatch 'RENDER[^\r\n]+\(1280, 720\)' -or $runs -notmatch 'RENDER[^\r\n]+\(1920, 1080\)' -or
        (Get-Content -LiteralPath "$vista-模拟基准.md" -Raw -Encoding utf8) -notmatch '通过 78/78 组，失败 0 组') {
        throw '观察版交互验证、渲染尺寸或模拟报告不全'
    }
    $timings = Import-Csv -LiteralPath "$vista-帧间隔.csv"
    if ($timings.Count -ne 779 -or @($timings | Where-Object { [double]$_.ms -le 0 }).Count) { throw '观察版帧间隔数据不完整' }
    $package = "$project\Builds\白湾寒潮-观察版-win64.zip"
    if ((Test-Path -LiteralPath $package) -and
        !(Get-Content -LiteralPath "$vista-SHA256.txt" -Raw -Encoding utf8).StartsWith((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash)) {
        throw '观察版压缩包 SHA-256 不符'
    }
    Write-Output '观察版用户原话、78 组回归、五次交互验证、两种尺寸和独立帧间隔记录已核对。'

    $orbit = "$project\Reports\轨道版"
    $runs = (Get-Content -LiteralPath "$orbit-客户端验证.txt","$orbit-渲染记录.txt" -Encoding utf8) -join "`n"
    $coverage = 'VISTA_OK  planet=1click  residents=pick+follow+pause+population  food=4  launch=13  edit=6  archive=save+restore  migration=follow  stories=5  F1+F2+CtrlS'
    $perspective = 'ORBIT_OK  perspective=3D  fixed-center=1  coast=moved  moon=occluded  horizon=low  sun=hidden+risen  world=unchanged'
    if ([regex]::Matches($runs, [regex]::Escape($perspective)).Count -ne 5 -or
        [regex]::Matches($runs, [regex]::Escape($coverage)).Count -ne 5 -or
        $runs -notmatch 'VISTA_RUNTIME_OK  frames=1259' -or $runs -match 'ERROR:|VERIFY_FAILED' -or
        $runs -notmatch 'RENDER[^\r\n]+\(1280, 720\)' -or $runs -notmatch 'RENDER[^\r\n]+\(1920, 1080\)' -or
        (Get-Content -LiteralPath "$orbit-模拟基准.md" -Raw -Encoding utf8) -notmatch '通过 78/78 组，失败 0 组') {
        throw '轨道版交互验证、渲染尺寸或模拟报告不全'
    }
    $timings = Import-Csv -LiteralPath "$orbit-帧间隔.csv"
    if ($timings.Count -ne 1259 -or @($timings | Where-Object { [double]$_.ms -le 0 }).Count) { throw '轨道版帧间隔数据不完整' }
    $package = "$project\Builds\白湾寒潮-轨道版-win64.zip"
    if ((Test-Path -LiteralPath $package) -and
        !(Get-Content -LiteralPath "$orbit-SHA256.txt" -Raw -Encoding utf8).StartsWith((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash)) {
        throw '轨道版压缩包 SHA-256 不符'
    }
    Write-Output '轨道版用户原话、78 组回归、五次轨道及地表交互验证、两种尺寸和独立帧间隔记录已核对。'

    $survey = "$project\Reports\星系版"
    $runs = (Get-Content -LiteralPath "$survey-客户端验证.txt","$survey-渲染记录.txt" -Encoding utf8) -join "`n"
    $coverage = 'VISTA_OK  planet=1click  residents=pick+follow+pause+population  food=4  launch=13  edit=6  archive=save+restore  migration=follow  stories=5  F1+F2+CtrlS'
    $perspective = 'ORBIT_OK  perspective=3D  fixed-center=1  coast=moved  moon=occluded  horizon=low  sun=hidden+risen  world=unchanged'
    $depth = 'CHART_OK  world=locked  view=orbit+dolly  depth=front+back  controls=G+H+Home'
    if ([regex]::Matches($runs, [regex]::Escape($depth)).Count -ne 5 -or
        [regex]::Matches($runs, [regex]::Escape($perspective)).Count -ne 5 -or
        [regex]::Matches($runs, [regex]::Escape($coverage)).Count -ne 5 -or
        $runs -notmatch 'VISTA_RUNTIME_OK  frames=1619' -or $runs -match 'ERROR:|VERIFY_FAILED' -or
        $runs -notmatch 'RENDER[^\r\n]+\(1280, 720\)' -or $runs -notmatch 'RENDER[^\r\n]+\(1920, 1080\)' -or
        (Get-Content -LiteralPath "$survey-模拟基准.md" -Raw -Encoding utf8) -notmatch '通过 78/78 组，失败 0 组') {
        throw '星系版交互验证、渲染尺寸或模拟报告不全'
    }
    $timings = Import-Csv -LiteralPath "$survey-帧间隔.csv"
    if ($timings.Count -ne 1619 -or @($timings | Where-Object { [double]$_.ms -le 0 }).Count) { throw '星系版帧间隔数据不完整' }
    $package = "$project\Builds\白湾寒潮-星系版-win64.zip"
    if ((Test-Path -LiteralPath $package) -and
        !(Get-Content -LiteralPath "$survey-SHA256.txt" -Raw -Encoding utf8).StartsWith((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash)) {
        throw '星系版压缩包 SHA-256 不符'
    }
    Write-Output '星系版用户原话、78 组回归、五次星系、轨道及地表交互验证、两种尺寸和独立帧间隔记录已核对。'
}
& "$PSScriptRoot\ResumeOrbit.ps1"
if ($CheckOnly) { return }
if ($Stage -eq 'M8' -and $progress[56].状态 -ne '已通过') {
    Write-Output 'T24、T56 按用户原话免除多人记录，由用户在完整版本验收。T57 需完整 24 小时，禁止将短测或运行中样本视为通过。'
    if (Test-Path "$project\.local\QA07-current.txt") { & "$PSScriptRoot\Endurance.ps1" -Mode Status }
    if (Test-Path "$project\Reports\M8-QA07.txt") {
        try {
            Confirm-ArchivedEndurance "$project\Reports" (Get-Content "$project\Reports\M8-SHA256.txt" -Raw).Split(' ')[0]
            Write-Output '最新 24 小时证据可复核。按 QA05、QA06、T57–T62 依赖核实进度，并查看用户完整试玩反馈。'
        } catch { Write-Output "长跑尚未放行。$($_.Exception.Message)" }
    }
}
Write-Output $checkpoint
if ($pending.Count -and $pending[0].状态 -eq '待验收') {
    $ready = $pending | Where-Object {
        $_.状态 -in '进行中','未开始' -and !@($_.前置任务 -split '、' | Where-Object {
            $dep = $_
            $dep -ne '无' -and $dep -in $pending.任务ID
        }).Count
    } | Select-Object -First 1
    if ($ready -and $ready.阶段 -ne $pending[0].阶段) {
        Write-Output "最早待验收 $($pending[0].任务ID)。前置已通过的下一开发项为 $($ready.任务ID) $($ready.工作项)。按用户要求继续开发时，执行 .\Tools\Resume.ps1 -Stage $($ready.阶段) -Full 读取该阶段原文。"
    } elseif (!$ready -and $progress[55].状态 -eq '待验收') {
        Write-Output 'T56 待五人独立试玩。T57、T59 依赖 T56。接续时请核对 .\Tools\Resume.ps1 -Stage M7 -Chapters 9,10,18,19 和新增的真人记录。'
    }
}
Write-Output "任务与验收原文  $Stage"
foreach ($task in $progress | Where-Object 阶段 -eq $Stage) {
    Write-Output "$($task.任务ID)  $($task.工作项)  [$($task.状态)]  依赖 $($task.前置任务)  交付 $($task.交付物)  验收 $($task.验收方法)"
}
Write-Output '规划书原文章节索引'
foreach ($n in $baseline.chapters[$Stage]) { Write-Output ($parts[$n] -split '\r?\n',2)[0] }
if ($Full) { $Chapters = $baseline.chapters[$Stage] }
foreach ($n in @($Chapters)) { if ($null -ne $n) { Write-Output $parts[$n] } }
if (!$Chapters) { Write-Output "按需重读原文 .\Tools\Resume.ps1 -Stage $Stage -Full 或 -Chapters 4,6,8" }
