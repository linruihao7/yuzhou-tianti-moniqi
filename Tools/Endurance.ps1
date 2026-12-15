#requires -Version 7
[CmdletBinding()]
param(
    [switch]$Ecology,
    [switch]$Frontier,
    # Recheck the original M8 package only after all requested updates.
    [switch]$AfterUpdates,
    [ValidateSet(0,3,4,5,6,7)][int]$Chapter=0,
    [ValidateSet('Status','Start','Smoke','Worker','Verify')][string]$Mode = 'Status',
    [ValidatePattern('^[a-f0-9]{12}$')][string]$Id
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot\Env.ps1"
if ($AfterUpdates -and ($Frontier -or $Ecology -or $Chapter -or $Mode -notin 'Start','Worker')) {
    throw 'AfterUpdates 仅用于把原 M8 重新排在更新版之后'
}
$pointer = Join-Path $Local 'QA07-current.txt'
$summary = Join-Path $Root 'Builds\M8-长跑状态.txt'
$archive = "$Build-win64.zip"
$edition = if ($Ecology) { '资源版' } else { 'M8' }
$version = if ($Ecology) { '0.9.12' } else { '0.8.0' }
if ($Ecology) {
    $pointer = Join-Path $Local 'QA07-ecology-current.txt'
    $summary = Join-Path $Root 'Builds\资源版-长跑状态.txt'
    $archive = Join-Path $Root 'Builds\白湾寒潮-资源版-win64.zip'
}

if ($Frontier) {
    if ($Ecology) { throw '请选择一个独立版本' }
    $edition = '拓荒版'
    $version = '0.9.13'
    $pointer = Join-Path $Local 'QA07-frontier-current.txt'
    $summary = Join-Path $Root 'Builds\拓荒版-长跑状态.txt'
    $archive = Join-Path $Root 'Builds\白湾寒潮-拓荒版-win64.zip'
}
. "$PSScriptRoot\LongRunEvidence.ps1"

if ($Chapter) {
    if($Ecology -or $Frontier){throw '一次只能选择一个版本'}
    . "$PSScriptRoot\ChapterEdition.ps1"
    $release=Get-CosmosEdition $Chapter
    $edition=$release.Name
    $version=$release.Version
    $pointer=Join-Path $Local "QA07-chapter$Chapter-current.txt"
    $summary=Join-Path $Root "Builds\$edition-长跑状态.txt"
    $archive=Join-Path $Root "Builds\白湾寒潮-$edition-win64.zip"
}

# A queued test owns its own lock, never the engine lock. Respect the order
# in which older candidates were submitted, even between two runs.
function Test-EarlierRun {
    if (!$Chapter -and !$AfterUpdates) { return $false }
    $list=@('ecology','frontier')
    $position=if($AfterUpdates){8}else{$Chapter}
    for($n=3;$n -lt $position;$n++){ $list+="chapter$n" }
    foreach($entry in $list){
        $file="$Local\QA07-$entry-current.txt"
        if(!(Test-Path -LiteralPath $file)){continue}
        $run=(Get-Content -LiteralPath $file -Raw).Trim()
        if($run -cnotmatch '^[a-f0-9]{12}$'){throw '旧测试编号无效'}
        $prior="$Local\QA07-$run"
        if((Test-Path "$prior\finished.txt") -or !(Test-Path "$prior\run.lock")){continue}
        try {
            $alive=[IO.File]::Open("$prior\run.lock",'Open','Read','ReadWrite')
            $alive.Dispose()
        } catch [IO.IOException] {
            if (($_.Exception.HResult -band 0xffff) -notin 32,33) {throw}
            return $true
        }
    }
    return $false
}

function Find-CurrentRun {
    if (!(Test-Path -LiteralPath $pointer)) { return }
    $key = (Get-Content -LiteralPath $pointer -Raw).Trim()
    if ($key -cnotmatch '^[a-f0-9]{12}$') { throw 'QA07 索引损坏' }
    return (Join-Path $Local "QA07-$key")
}

if ($Mode -eq 'Status') {
    $current = Find-CurrentRun
    if (!$current) {
        if((Test-Path -LiteralPath $summary) -and (Get-Content -LiteralPath $summary -First 1) -like 'QA07 已取消*'){
            Get-Content -LiteralPath $summary
        }else{'尚未启动 QA07'}
        return
    }
    if(Test-Path -LiteralPath "$current\cancelled.txt"){
        Get-Content -LiteralPath "$current\cancelled.txt"
        return
    }
    Get-Content -LiteralPath "$current\status.txt"
    if (Test-Path -LiteralPath "$current\queue.pid") {
        # The worker owns this handle even before it obtains the global lock.
        # A sandboxed status reader may not see the worker in Get-Process.
        try {
            $watch = [IO.File]::Open("$current\run.lock",'Open','Read','ReadWrite')
            $watch.Dispose()
            '排队锁已释放，请重新确认状态。'
        } catch [IO.IOException] {
            if (($_.Exception.HResult -band 0xffff) -notin 32,33) { throw }
        }
        return
    }
    if (!(Test-Path -LiteralPath "$current\finished.txt")) {
        $sample = Get-Item -LiteralPath "$current\memory.csv" -ErrorAction SilentlyContinue
        $line = if ($sample) {Get-Content -LiteralPath $sample.FullName -Tail 1} else {''}
        if (!$sample -or $line -notmatch '^[\d.]+,([^,]+),' -or
            [DateTimeOffset]::Parse($Matches[1]) -lt [DateTimeOffset]::UtcNow.AddMinutes(-3)) {
            '注意，采样尚未开始或已中断。不可据此放行。'
        } else { "最新采样  $(Get-Content -LiteralPath $sample.FullName -Tail 1)" }
    }
    return
}
if ($Mode -eq 'Verify') {
    $current = Find-CurrentRun
    if (!$current -or !(Test-Path -LiteralPath "$current\finished.txt") -or
        (Get-Content "$current\finished.txt" -Raw).Trim() -cne 'QA07_OK' -or
        (Get-Content "$current\package.sha" -Raw).Trim() -cne (Get-FileHash $archive).Hash) { throw '当前构建尚未通过完整 QA07' }
    Confirm-ArchivedEndurance $Reports (Get-FileHash $archive).Hash -Tag $edition
    $review = @(Measure-MemoryRun $current -Tag $edition)
    if ($review[-1] -ne 'QA07_OK') { throw '复算内存增长未达标' }
    $review
    return
}

if ($Mode -eq 'Start') {
    # Only one unattended test. The worker holds this exclusive handle until the engine has exited.
    $old = Find-CurrentRun
    if ($old -and (Test-Path -LiteralPath "$old\run.lock")) {
        $check = [IO.File]::Open("$old\run.lock",'Open','ReadWrite','None')
        $check.Dispose()
    }
    $Id = [guid]::NewGuid().ToString('N').Substring(0,12)
    $folder = Join-Path $Local "QA07-$Id"
    New-Item -ItemType Directory -Path $folder | Out-Null
    $runner = @('-NoLogo','-NoProfile','-NonInteractive','-File',('"' + $PSCommandPath + '"'),'-Mode','Worker','-Id',$Id)
    if ($Ecology) { $runner += '-Ecology' }
    if ($Frontier) { $runner += '-Frontier' }
    if ($Chapter) { $runner+=@('-Chapter',$Chapter) }
    if ($AfterUpdates) { $runner+='-AfterUpdates' }
    $proc = Start-Process -FilePath "$PSHOME\pwsh.exe" -ArgumentList $runner -WorkingDirectory $Root -PassThru -WindowStyle Hidden -RedirectStandardOutput "$folder\runner.stdout" -RedirectStandardError "$folder\runner.stderr"
    for ($i=0;$i -lt 90;$i++) {
        if ($proc.HasExited) {Get-Content "$folder\runner.stderr"; throw 'QA07 后台进程提前退出'}
        if ((Test-Path "$folder\queue.pid") -and (Test-Path "$folder\status.txt")) {
            Get-Content "$folder\status.txt"
            return
        }
        if ((Test-Path "$folder\memory.csv") -and (Get-Content "$folder\memory.csv" -Tail 1) -match '^\d+\.' -and (Test-Path "$folder\status.txt")) {
            Get-Content "$folder\status.txt"
            return
        }
        Start-Sleep -Seconds 1
    }
    throw "尚未取得首个样本，请检查 $folder"
}

$short = $Mode -eq 'Smoke'
if ($short) {
    $Id = [guid]::NewGuid().ToString('N').Substring(0,12)
    $folder = Join-Path $Local "短测-$Id"
    New-Item -ItemType Directory -Path $folder | Out-Null
} else {
    if (!$Id) { throw '后台运行需要独立编号' }
    $folder = Join-Path $Local "QA07-$Id"
}
$lock = [IO.File]::Open("$folder\run.lock",'CreateNew','ReadWrite','None')
function Write-RunState([string[]]$Lines) {
    $Lines | Set-Content "$folder\status.txt" -Encoding utf8
    if (!$short) {
        # A reader can temporarily lock the user-facing mirror. Never interrupt a test for that.
        for ($attempt=0; $attempt -lt 4; $attempt++) {
            try {
                [IO.File]::WriteAllLines("$folder\progress.tmp", $Lines)
                [IO.File]::Move("$folder\progress.tmp",$summary,$true)
                break
            } catch [System.IO.IOException],[UnauthorizedAccessException] { Start-Sleep -Milliseconds 150 }
        }
    }
}
$game = $mutex = $null
try {
    $hash = (Get-FileHash $archive).Hash
    if (!$short) {
        $slots=if($AfterUpdates){8}else{[Math]::Max(1,$Chapter)}
        $until = [DateTimeOffset]::UtcNow.AddHours(25*$slots)
        while (!$mutex) {
            if(!(Test-EarlierRun)){
                try { $mutex = [IO.File]::Open("$Local\QA07-global.lock",'OpenOrCreate','ReadWrite','None') }
                catch [IO.IOException] { if (($_.Exception.HResult -band 0xffff) -notin 32,33){throw} }
            }
            if(!$mutex){
                if ((!$Frontier -and !$Chapter -and !$AfterUpdates) -or [DateTimeOffset]::UtcNow -gt $until) { throw '已有独占长跑，等待超时' }
                if (!(Test-Path "$folder\queue.pid")) {
                    $PID | Set-Content "$folder\queue.pid"
                    $Id | Set-Content -LiteralPath $pointer
                    Write-RunState @("白湾寒潮 $version    QA07    $Id","排队中，等待现有独立长跑结束。尚未计时。","包 SHA-256 $hash","监测进程 $PID   排队开始 $([DateTimeOffset]::Now.ToString('yyyy-MM-dd HH:mm:ss zzz'))")
                }
                Start-Sleep -Seconds 30
            }
        }
        if (Test-Path "$folder\queue.pid") { Rename-Item -LiteralPath "$folder\queue.pid" -NewName 'queue-ended.pid' }
        if ((Get-FileHash $archive).Hash -cne $hash) { throw '排队期间压缩包已变更，取消旧包排队。' }
    }
    if (!(Get-Content "$Reports\$edition-SHA256.txt" -Raw).StartsWith($hash)) { throw '包校验不符' }
    $hash | Set-Content "$folder\package.sha"
    Expand-Archive -LiteralPath $archive -DestinationPath $folder
    if ($hash -ne (Get-FileHash $archive).Hash) { throw '解压期间构建已更换' }
    $engine = Join-Path $folder "白湾寒潮-$edition\白湾寒潮.exe"
    $env:APPDATA = Join-Path $folder 'profile'
    $env:LOCALAPPDATA = Join-Path $folder 'local'
    New-Item -ItemType Directory -Path $env:APPDATA,$env:LOCALAPPDATA | Out-Null
    $env:PATH = $env:PATH.Replace("$env:DOTNET_ROOT;", '')
    $env:DOTNET_ROOT = $null
    $env:DOTNET_MULTILEVEL_LOOKUP = '0'
    $fps = if ($short) { '30' } else { '5' }
    $opts = @('--headless','--audio-driver','Dummy','--single-threaded-scene','--max-fps',$fps,
        '--log-file',"$folder\game.log",'--','--verify','--qa07',$folder)
    if ($short) { $opts += '--smoke' }
    $argv = ($opts | ForEach-Object { '"' + $_ + '"' }) -join ' '
    $game = Start-Process -FilePath $engine -WorkingDirectory (Split-Path $engine) -ArgumentList $argv -PassThru -WindowStyle Hidden -RedirectStandardOutput "$folder\engine.stdout" -RedirectStandardError "$folder\engine.stderr"
    $game.PriorityClass = 'BelowNormal'
    $start = [DateTimeOffset]::Now
    $heading = @("白湾寒潮 $version    QA07    $Id","Windows x64  无窗口  Dummy  $fps FPS  PID $($game.Id)  监测进程 $PID",
        "开始 $($start.ToString('yyyy-MM-dd HH:mm:ss zzz'))    预计结束 $($start.AddDays(1).ToString('yyyy-MM-dd HH:mm:ss zzz'))",
        "包 SHA-256 $hash","远汐来信 20261212，固定 120 年一轮。每 30 秒采样。")
    if (!$short) { $Id | Set-Content -LiteralPath $pointer }
    Write-RunState ($heading + '启动中，等待首个样本。')
    $pulse = [Diagnostics.Stopwatch]::StartNew()
    $previous = ''
    while (!$game.WaitForExit(3000)) {
        $sample = Get-Item -LiteralPath "$folder\memory.csv" -ErrorAction SilentlyContinue
        if ($sample -and (Get-Content $sample.FullName -Tail 1) -match '^([\d.]+),([^,]+),(\d+),(\d+),(\d+),(\d+),') {
            if ($previous -ne $Matches[1]) {
                $previous = $Matches[1]
                $pulse.Restart()
                Write-RunState ($heading + @("运行中    已持续 $([TimeSpan]::FromSeconds([double]$previous).ToString('c'))    完成 $($Matches[3]) 轮",
                    "最近样本 $($Matches[2])    进程专用内存 $([Math]::Round([double]$Matches[5]/1MB,1)) MiB",
                    '正式结果须等完整进程退出后复算。若关机、睡眠或进程中断，不拼接不同批次的时间。'))
            }
        }
        if ($pulse.Elapsed.TotalMinutes -gt 4 -or [DateTimeOffset]::Now -gt $start.AddHours(25)) {
            if (!$game.HasExited) { $game.Kill(); $game.WaitForExit() }
            throw '本轮出现持续无采样或超时，已停止本次测试进程'
        }
    }
    if ($game.ExitCode -ne 0 -or (Get-Content "$folder\engine.stderr" -Raw) -match 'ERROR:|VERIFY_FAILED|instances leaked') {
        throw "游戏进程异常，退出码 $($game.ExitCode)，查看 $folder\engine.stderr"
    }
    if ($short) {
        if (!(Get-Content "$folder\game.log" -Raw).Contains('QA07_SMOKE')) { throw '短测无结果' }
        Get-Content "$folder\game.log" -Tail 1
        if($Chapter){
            $checkLog=Get-Content "$folder\game.log" -Raw
            if(!$checkLog.Contains("COSMOS_READY $version") -or !$checkLog.Contains("opening=$($release.Rules)") -or $checkLog -match 'VERIFY_FAILED|ERROR:|instances leaked'){
                throw '短测使用了不匹配的包或遇到错误'
            }
            @("白湾寒潮 $version   短测，仅验证启动、采样和关闭   SHA256 $hash",$checkLog.TrimEnd()) |
                Set-Content -LiteralPath "$Reports\$edition-QA07-短测.txt" -Encoding utf8
        }
        return
    }
    $outcome = @(Measure-MemoryRun $folder -Tag $edition)
    if ($hash -ne (Get-FileHash $archive).Hash) { throw '测试对应旧版本，不能用于当前构建放行' }
    Copy-Item "$folder\memory.csv" -Destination "$Reports\$edition-QA07-内存.csv"
    ($heading + $outcome) | Set-Content "$Reports\$edition-QA07.txt" -Encoding utf8
    Write-RunState ($heading + $outcome)
    $outcome[-1] | Set-Content "$folder\finished.txt"
    if ($outcome[-1] -ne 'QA07_OK') { exit 1 }
} catch {
    if ($game -and !$game.HasExited) { $game.Kill(); $game.WaitForExit() }
    'QA07_FAIL' | Set-Content "$folder\finished.txt"
    if (Test-Path "$folder\queue.pid") { Rename-Item -LiteralPath "$folder\queue.pid" -NewName 'queue-ended.pid' }
    if ($mutex -or $short -or $Frontier -or $Chapter -or $AfterUpdates) { Write-RunState @("QA07 未通过    $Id", $_.Exception.Message, "诊断目录 $folder") }
    throw
} finally {
    if ($mutex) { $mutex.Dispose() }
    $lock.Dispose()
}
