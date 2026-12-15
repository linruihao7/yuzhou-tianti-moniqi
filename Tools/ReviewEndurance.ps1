#requires -Version 7
# Inspect the existing queue without creating a worker, taking the global
# engine lock, changing a pointer or updating a player's save.
[CmdletBinding()]
param([switch]$IncludePackage,[switch]$RequireAll,[switch]$AsObject)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
. "$PSScriptRoot\LongRunEvidence.ps1"
$project=Split-Path $PSScriptRoot
$cache=Join-Path $project '.local'
$reportsRoot=Join-Path $project 'Reports'
$buildRoot=Join-Path $project 'Builds'
$queue=[ordered]@{
    资源版='ecology';拓荒版='frontier';外交版='chapter3';家族版='chapter4'
    贸易版='chapter5';灾害版='chapter6';远航版='chapter7';M8=''
}
function Test-HandleHeld([string]$Path){
    if(!(Test-Path -LiteralPath $Path)){return $false}
    try {
        $opened=[IO.File]::Open($Path,'Open','Read','ReadWrite')
        $opened.Dispose()
        return $false
    } catch [IO.IOException] {
        if(($_.Exception.HResult -band 0xffff) -notin 32,33){throw}
        return $true
    }
}
function Read-EnduranceEntry([string]$Title,[string]$Key){
    $pointer=if($Key){"$cache\QA07-$Key-current.txt"}else{"$cache\QA07-current.txt"}
    $row=[ordered]@{版本=$Title;批次='';状态='未启动';时长='';采样=0;循环=0;说明=''}
    if(!(Test-Path -LiteralPath $pointer)){
        $mirror="$buildRoot\$Title-长跑状态.txt"
        if((Test-Path -LiteralPath $mirror) -and (Get-Content -LiteralPath $mirror -First 1) -like 'QA07 已取消*'){
            $row.状态='已取消';$row.说明='未启动'
        }
        return [pscustomobject]$row
    }
    $id=(Get-Content -LiteralPath $pointer -Raw).Trim()
    if($id -cnotmatch '^[a-f0-9]{12}$'){throw "批次索引无效 $Title"}
    $row.批次=$id
    $dir="$cache\QA07-$id"
    $fingerprint=((Get-Content -LiteralPath "$reportsRoot\$Title-SHA256.txt" -Raw) -split '\s+')[0]
    if($fingerprint -cnotmatch '^[A-F0-9]{64}$'){throw "缺少包校验值 $Title"}
    if($IncludePackage -and (Get-FileHash -LiteralPath "$buildRoot\白湾寒潮-$Title-win64.zip").Hash -cne $fingerprint){
        throw "发行包与记录不符 $Title"
    }
    $held=Test-HandleHeld "$dir\run.lock"
    if(Test-Path -LiteralPath "$dir\cancelled.txt"){
        if($held){throw "取消记录与进程锁冲突 $Title"}
        $row.状态='已取消'
        $row.说明='停止排队'
        if(Test-Path -LiteralPath "$dir\memory.csv"){
            $prior=@(Import-Csv -LiteralPath "$dir\memory.csv")
            $row.采样=$prior.Count
            $row.循环=[int]$prior[-1].cycle
            $row.时长=([TimeSpan]::FromSeconds([Math]::Floor([double]$prior[-1].elapsed_s))).ToString('c')
            $row.说明=if($Title -eq 'M8'){'旧批次中断，取消重跑'}else{'保留部分采样'}
        }
        return [pscustomobject]$row
    }
    $path="$dir\status.txt"
    $note=Get-Content -LiteralPath $path -Raw
    if(!$note){$note=Get-Content -LiteralPath $path -Raw}
    if(!$note -or !$note.Contains($id) -or !$note.Contains("包 SHA-256 $fingerprint")){
        $row.状态='需复查';$row.说明='状态与批次或包不符'
        return [pscustomobject]$row
    }
    if(Test-Path -LiteralPath "$dir\queue.pid"){
        if($held -and $note.Contains('排队中') -and !(Test-Path -LiteralPath "$dir\memory.csv")){
            $row.状态='排队中';$row.说明='等待不计时'
        }else{$row.状态='需复查';$row.说明='队列锁已释放或状态不符'}
        return [pscustomobject]$row
    }
    $done=Test-Path -LiteralPath "$dir\finished.txt"
    if(!(Test-Path -LiteralPath "$dir\memory.csv")){
        $row.状态=if($held -and !$done){'启动中'}else{'中断'}
        return [pscustomobject]$row
    }
    if((Get-Content -LiteralPath "$dir\package.sha" -Raw).Trim() -cne $fingerprint){throw "启动时使用的包不匹配 $Title"}
    if($done -and (Get-Content -LiteralPath "$dir\finished.txt" -Raw).Trim() -ceq 'QA07_OK'){
        $analysis=@(Measure-MemoryRun $dir -Tag $Title)
        $null=Confirm-ArchivedEndurance $reportsRoot $fingerprint -Tag $Title
        if($analysis[-1] -cne 'QA07_OK' -or
            (Get-FileHash -LiteralPath "$dir\memory.csv").Hash -cne (Get-FileHash -LiteralPath "$reportsRoot\$Title-QA07-内存.csv").Hash){
            throw "完整采样复算失败 $Title"
        }
        $row.状态='已复算';$row.说明='第 2、24 小时两项通过'
    }elseif(!$held -or $done){
        $row.状态=if($done){'未通过'}else{'中断'}
        $row.说明='本轮时长不可拼接'
    }else{$row.状态='运行中'}
    # An actively flushed final line may be incomplete while being read.
    $content=Get-Content -LiteralPath "$dir\memory.csv" -Raw
    if($held -and !$done -and $content -and !$content.EndsWith([char]10)){
        $content=$content.Substring(0,$content.LastIndexOf([char]10)+1)
    }
    $points=if(!$content){$null}else{ConvertFrom-Csv -InputObject $content}
    if(!$points -and $held -and !$done){$row.状态='启动中';return [pscustomobject]$row}
    $series=@($points)
    Confirm-MemorySequence $series
    $latest=$series[-1]
    $row.采样=$series.Count
    $row.时长=([TimeSpan]::FromSeconds([Math]::Floor([double]$latest.elapsed_s))).ToString('c')
    $row.循环=[int]$latest.cycle
    if($row.状态 -eq '运行中'){
        $age=([DateTimeOffset]::UtcNow-[DateTimeOffset]::Parse($latest.utc)).TotalSeconds
        if($age -lt -2 -or $age -gt 120){$row.状态='采样异常'}
        $row.说明="最近样本距今 $([Math]::Round($age,1)) 秒"
    }
    return [pscustomobject]$row
}
$rows=@(foreach($key in $queue.Keys){Read-EnduranceEntry $key $queue[$key]})
if($AsObject){$rows}else{$rows|Format-Table -AutoSize}
$engines=@($rows|Where-Object 状态 -in '启动中','运行中')
if($engines.Count -gt 1){throw '发现并行长跑，需核对进程'}
if($RequireAll){
    $faults=@($rows|Where-Object 状态 -notin '已复算','启动中','运行中','排队中')
    if($faults.Count){throw "存在未启动、中断或未通过的版本 $($faults.版本 -join '、')"}
    if($engines.Count -and !(Test-HandleHeld "$cache\QA07-global.lock")){throw '全局独占锁状态与运行记录不符'}
    $pending=@($rows|Where-Object 状态 -ne '已复算')
    if($engines.Count -and $pending[0].版本 -ne $engines[0].版本){throw '运行顺序不符'}
    if($pending.Count -and !$engines.Count){throw '处于交接期或队列异常，等待 30 秒后复查'}
}
