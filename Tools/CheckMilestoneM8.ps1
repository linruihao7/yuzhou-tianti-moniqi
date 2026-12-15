# Supplied to Resume.ps1. The two user exemptions cannot satisfy the stability or sign-off gate.
function Confirm-FeedbackM8([string]$Log) {
    foreach ($pattern in @(
        'COSMOS_READY 0\.8\.0   rules=M7\.1   seed=20261212   display=(?:headless|Windows)',
        'M8_FONT_OK  Noto Sans SC  岬湾汐',
        'M8_ACCESS_OK  font=100\+125  shortcuts=F1\+Esc\+arrows\+Enter  flash=linked  camera=off  volumes=3  prefs=isolated\+roundtrip\+invalid  world=unchanged',
        'M8_FEEDBACK_OK   driver=Dummy   tools=6   symbols=8   patterns=3   loops=2   alerts=3   interval=1000ms   pcm_sha256=[0-9A-F]{64}')) {
        if ([regex]::Matches($Log, "(?m)^$pattern\r?$").Count -ne 5) { throw "M8 五次反馈或无障碍验证不完整 $pattern" }
    }
    $pcm = [regex]::Matches($Log,'pcm_sha256=[0-9A-F]{64}').Value
    if (@($pcm | Sort-Object -Unique).Count -ne 1 -or $Log -match 'ERROR:|WARNING:|VERIFY_FAILED') { throw 'M8 声音摘要或退出信息异常' }
}

function Confirm-ArchiveM8([string]$Archive,[string]$Rollback,[string]$Package,[string]$Hash) {
    if (!$Archive.Contains("SHA256 $Hash") -or $Archive -notmatch 'QA04_OK original=unchanged backup=unchanged branch=1 outgoing=240 chronicle=1 digest=([A-F0-9]{64})') {throw 'M8 坏档恢复缺少证据'}
    $digest = $Matches[1]
    if (!$Rollback.Contains("migrated=240  entries=15  digest=$digest") -or
        !$Rollback.Contains('M8_ROLLBACK_OK  m7=0.7.0  handoff=8  sources_unchanged=10  copies_unchanged=10  audio=Dummy  display=headless')) {throw 'M8 回滚对照不一致'}
    if ($Archive -notmatch 'QA06_OK left=(\d+) right=(\d+) delta=60 catalog_ms=[\d.]+ load_ms=([\d.]+) pair_ms=([\d.]+) digest=([A-F0-9]{64})' -or
        [int]$Matches[1] -lt 100000 -or [int]$Matches[2] -ne [int]$Matches[1]+1 -or
        [double]$Matches[3] -ge 5000 -or [double]$Matches[4] -ge 10000 -or
        !$Archive.Contains("within_budget=True left_digest=$($Matches[5])")) { throw 'M8 十万条历史记录数量、计时或摘要不符' }
    if (!$Package.Contains("M8_PACKAGE_OK  sha256=$Hash  files=200  starts=3  reload=8") -or !$Package.Contains('M8_CLOSE_OK') -or
        [regex]::Matches($Package,'M[4567]_HANDOFF_READ').Count -ne 4) { throw 'M8 启动、关闭、重启或版本不符' }
}

function Confirm-FrameM8([string]$RootPath, [string]$Hash) {
    $text = Get-Content "$RootPath\Reports\M8-QA05.txt" -Raw
    $trace = "$RootPath\Reports\M8-QA05-逐帧.csv"
    if (!$text.Contains("SHA256 $Hash") -or $text -notmatch 'QA05_OK seconds=([\d.]+) size=1920x1080 frames=(\d+) zoom=(\d+) pauses=(\d+) p95_ms=([\d.]+) worst_pause_ms=([\d.]+)' -or
        [double]$Matches[1] -lt 600 -or [int]$Matches[3] -lt 2399 -or [int]$Matches[4] -lt 60 -or
        [double]$Matches[5] -gt 33 -or [double]$Matches[6] -ge 200) { throw 'M8 缩放、暂停或帧时间不达标' }
    $expected = $Matches
    $rows = Import-Csv -LiteralPath $trace
    [double[]]$times = $rows.frame_ms
    [Array]::Sort($times)
    $pause = @($rows | Where-Object { [double]$_.pause_ms -gt 0 })
    $max = ($pause | Measure-Object -Property pause_ms -Maximum).Maximum
    if ([double]$rows[-1].elapsed_ms -lt 600000 -or $rows.Count -ne [int]$expected[2] -or
        $rows.Count -ne [int]$rows[-1].frame -or [int]$rows[-1].zoom_steps -ne [int]$expected[3] -or $times[0] -le 0 -or
        $times[[int][Math]::Ceiling(.95 * $times.Count)-1] -ne [double]$expected[5] -or
        $pause.Count -ne [int]$expected[4] -or $max -ne [double]$expected[6]) { throw 'M8 逐帧记录与报告不一致' }
    Write-Output 'M8 已复算 1080p 十分钟逐帧记录、缩放次数与暂停最大延迟。'
}

function Confirm-EvidenceM8([string]$ProjectRoot,[string]$Benchmark,[string]$Logs) {
    $dest = Join-Path $ProjectRoot 'Reports'
    $hash = (Get-Content "$dest\M8-SHA256.txt" -Raw).Split(' ')[0]
    if ($hash -cnotmatch '^[A-F0-9]{64}$' -or $Benchmark -notmatch '通过 78/78 组，失败 0 组' -or
        !$Benchmark.Contains('100 条摘要逐年一致，累计援粮 48') -or !$Benchmark.Contains('19 种损坏或异常输入') -or
        !$Benchmark.Contains('白湾主档截断 71 字节')) { throw 'M8 版本与内核证据缺失' }
    $null = Confirm-M7Evidence $Benchmark $Logs "$dest\M7-存档样本"
    Confirm-FeedbackM8 $Logs
    $archive = Get-Content "$dest\M8-QA04-QA06.txt" -Raw
    $rollback = Get-Content "$dest\M8-回滚.txt" -Raw
    $package = Get-Content "$dest\M8-解压复测.txt" -Raw
    Confirm-ArchiveM8 $archive $rollback $package $hash
    Assert-Rejected 'M8 只有五种工具' { Confirm-FeedbackM8 ($Logs.Replace('tools=6','tools=5')) } '五次反馈'
    Assert-Rejected 'M8 退回普通字号' { Confirm-FeedbackM8 ($Logs.Replace('100+125','100')) } '五次反馈'
    Assert-Rejected 'M8 恢复过程中覆盖原档' { Confirm-ArchiveM8 ($archive.Replace('original=unchanged','original=lost')) $rollback $package $hash } '坏档恢复'
    Assert-Rejected 'M8 对照超过十秒' { Confirm-ArchiveM8 ($archive -replace 'pair_ms=[\d.]+','pair_ms=10001') $rollback $package $hash } '十万条历史记录'
    Write-Output 'M8 已核对 78 组回归、字体、六工具、八类符号、独立设置、十万条历史及旧版回滚。'
    if (Test-Path "$dest\M8-QA05.txt") { Confirm-FrameM8 $ProjectRoot $hash }
    elseif ($progress[56].状态 -eq '已通过') { throw 'T57 缺少帧报告' }
    else { Write-Output 'QA05 原始帧报告待归档。' }
}
