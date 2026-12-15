function Read-PrivateMedian([object[]]$Block, [string]$Column) {
    [long[]]$n = $Block.$Column
    [array]::Sort($n)
    $half = $n.Count -shr 1
    if ($n.Count % 2) { return $n[$half] }
    return ($n[$half-1]+$n[$half]) / 2.0
}

# Read-only check for both an in-progress sequence and a final archive.
# A current prefix alone can never produce QA07_OK.
function Confirm-MemorySequence([object[]]$data) {
    if ($data.Count -lt 1 -or $data.Count -gt 2881 -or [double]$data[0].elapsed_s -gt 5) {
        throw '采样数量或首个时间点不符'
    }
    $slot = 0
    $frames = 0L
    $lastTime = [DateTimeOffset]::Parse($data[0].utc).AddSeconds(-1)
    $prior = -1.0
    $cycle = 0
    foreach ($r in $data) {
        $t = [double]$r.elapsed_s
        $sampleTime = [DateTimeOffset]::Parse($r.utc)
        $steps = [long]$r.cycle * 120 + [int]$r.year
        if ($sampleTime -le $lastTime -or ($sampleTime - $lastTime).TotalSeconds -gt 120 -or $steps -le $frames -or
            $t -lt ($slot * 30) -or $t -gt ($slot * 30 + 120) -or
            ![double]::IsFinite([double]$r.largest_gap_s) -or [double]$r.largest_gap_s -lt 0 -or
            ![double]::IsFinite($t) -or $t -le $prior -or $t - $prior -gt 120 -or
            [long]$r.private_bytes -le 0 -or [long]$r.working_set_bytes -le 0 -or [double]$r.largest_gap_s -gt 120 -or
            [int]$r.cycle -lt $cycle -or [int]$r.year -notin (0..119)) { throw "采样断点或数值异常，运行秒 $t" }
        $slot++
        $lastTime = $sampleTime
        $frames = $steps
        $prior = $t
        $cycle = [int]$r.cycle
    }
}

function Measure-MemoryRun([string]$Folder, [switch]$Archived, [ValidateSet('M8','资源版','拓荒版','外交版','家族版','贸易版','灾害版','远航版')][string]$Tag='M8') {
    $csv = if ($Archived) { "$Folder\$Tag-QA07-内存.csv" } else { "$Folder\memory.csv" }
    $log = if ($Archived) { "$Folder\$Tag-QA07.txt" } else { "$Folder\game.log" }
    $data = @(Import-Csv -LiteralPath $csv)
    $body = Get-Content -LiteralPath $log -Raw
    $digest = if ($Tag -eq '拓荒版') { 'A696D455E8BD1B53D7DC83AB64981276F89BC25DDBE31D913C1AC239DE0969DD' } elseif ($Tag -eq 'M8') { 'F529A70DE70F8AD52636B939F9227DC62F74198E5DDD3F37300B09454F8AF1C7' } else { 'A57BDFAFF542A4A7149EC33ABC93063BB1DE10CC8483A7E58579F65024429750' }
    if ($Tag -notin 'M8','资源版','拓荒版') {
        $proof=Get-Content -LiteralPath (Join-Path $PSScriptRoot "..\Reports\$Tag-对账.txt") -Raw
        $digest=[regex]::Match($proof,'(?m)^ENDURANCE_RULES ([A-F0-9]{64}) radio=5 messages=2\r?$').Groups[1].Value
        if(!$digest -or !$proof.Contains("edition=$Tag ") -or !$proof.Contains('CHAPTER_PROOF_OK')){throw '完整跑测缺少发行内核的独立摘要'}
    }
    $end = [regex]::Match($body, ('(?m)^QA07_COMPLETE seconds=(\d+\.\d+) cycles=(\d+) samples=(\d+) digest=' + $digest + '\r?$'))
    if ($body -match 'ERROR:|VERIFY_FAILED|instances leaked' -or
        !$end.Success -or [double]$end.Groups[1].Value -lt 86400 -or [int]$end.Groups[2].Value -lt 2000 -or
        [int]$end.Groups[3].Value -ne $data.Count -or $data.Count -ne 2881 -or
        [Math]::Abs([double]$data[-1].elapsed_s - [double]$end.Groups[1].Value) -gt .001 -or
        [int]$end.Groups[2].Value -ne [int]$data[-1].cycle -or
        [double]$data[-1].elapsed_s -lt 86400 -or [double]$data[0].elapsed_s -gt 5) {
        throw '未取得完整的连续 24 小时运行记录'
    }
    Confirm-MemorySequence $data
    $first = @($data | Where-Object { [double]$_.elapsed_s -ge 3600 -and [double]$_.elapsed_s -lt 7200 })
    $last = @($data | Where-Object { [double]$_.elapsed_s -ge 82800 -and [double]$_.elapsed_s -lt 86400 })
    if ($first.Count -lt 119 -or $last.Count -lt 119) { throw '第 2 和第 24 小时采样不足' }
    $ok = $true
    "第 2 小时 $($first.Count) 点，第 24 小时 $($last.Count) 点。单位为字节。"
    foreach ($key in 'private_bytes','working_set_bytes') {
        $b = Read-PrivateMedian $first $key
        $e = Read-PrivateMedian $last $key
        $pct = ($e / [double]$b - 1) * 100
        if ($e * 10 -ge $b * 11) { $ok = $false }
        "$key  median2=$b  median24=$e  growth_pct=$([Math]::Round($pct,5))"
    }
    $body.Trim()
    if ($ok) { 'QA07_OK' } else { 'QA07_FAIL' }
}

function Confirm-ArchivedEndurance([string]$ReportsPath, [string]$PackageHash, [ValidateSet('M8','资源版','拓荒版','外交版','家族版','贸易版','灾害版','远航版')][string]$Tag='M8') {
    $report = Get-Content "$ReportsPath\$Tag-QA07.txt" -Raw
    if ($PackageHash -cnotmatch '^[A-F0-9]{64}$' -or !$report.Contains("包 SHA-256 $PackageHash") -or
        !$report.TrimEnd().EndsWith("QA07_OK")) { throw '24 小时记录对应版本或判定不符' }
    $recheck = @(Measure-MemoryRun $ReportsPath -Archived -Tag $Tag)
    if ($recheck[-1] -ne 'QA07_OK' -or !$report.Contains($recheck[1]) -or !$report.Contains($recheck[2])) {
        throw '第 2 和第 24 小时内存复算不符'
    }
    "QA07 已用 2881 个采样点复核起止、采样连续性、年度循环、摘要与两种内存中位数。"
}
