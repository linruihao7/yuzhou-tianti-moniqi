#requires -Version 7
# Read-only consistency and timing checks on the archived S016 release.
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$project=Split-Path $PSScriptRoot
$report="$project\Reports\巡天版"
function Assert-SurveyResult([bool]$ok,[string]$what){if(!$ok){throw "巡天版验证异常　$what"}}
$zip=(Get-FileHash -LiteralPath "$project\Builds\白湾寒潮-巡天版-win64.zip").Hash
Assert-SurveyResult ($zip -ceq '2D32A49730EDFF5ADD388EA5A87423B03E13AECFF774BDA0E2F3D005ECA3D392') 'S1.1 发行指纹'
$archive=[IO.Compression.ZipFile]::OpenRead("$project\Builds\白湾寒潮-巡天版-win64.zip")
try {
    $checked=0
    foreach($entry in $archive.Entries){
        if(!$entry.Name){continue}
        $local=Join-Path "$project\Builds" $entry.FullName
        $stream=$entry.Open()
        try{$expected=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}
        finally{$stream.Dispose()}
        Assert-SurveyResult ((Get-FileHash -LiteralPath $local).Hash -ceq $expected) $entry.FullName
        $checked++
    }
    "解压版与 ZIP 逐文件比对通过，共 $checked 项。"
} finally {$archive.Dispose()}
foreach($file in 'SHA256.txt','太空巡查\实机记录.txt','气象卫星\实机记录.txt','旧档与交互.txt','航天核账\报告.txt',
          'QA04-QA06.txt','重启画面.txt','轻载\实机记录.txt','远汐双文明-600s.txt','4K高刷-600s.txt'){
    Assert-SurveyResult (Get-Content -LiteralPath "$report-$file" -Raw).Contains($zip) $file
}
$movie=(Get-FileHash -LiteralPath "$report-太空巡查\三颗卫星与探路船.mp4").Hash
Assert-SurveyResult (Get-Content -LiteralPath "$report-太空巡查\实机记录.txt" -Raw).Contains("MP4 $movie") '影片'
$ledger=Import-Csv -LiteralPath "$report-航天核账\落盘和物料.csv"
$files=Get-ChildItem "$report-航天核账\样档" -File -Filter '*.json'|Get-FileHash
Assert-SurveyResult ($ledger.Count -eq 23 -and $files.Count -eq 23) '存档数'
foreach($row in $ledger){
    Assert-SurveyResult ($row.样档SHA256 -cin $files.Hash) $row.边界
    $actual=[int]$row.已耗用+[int]$row.预留+[int]$row.在途+[int]$row.在役与货舱+[int]$row.回收入库
    Assert-SurveyResult ($actual -eq [int]$row.支出+[int]$row.气象转入) "物料 $($row.边界)"
}
$years=Import-Csv -LiteralPath "$report-航天核账\百年逐年对照.csv"
Assert-SurveyResult ($years.Count -eq 100 -and @($years|Where-Object {$_.逐日推进 -cne $_.按年推进 -or $_.逐日推进 -cne $_.整段推进}).Count -eq 0) '百年'
$flights=Import-Csv -LiteralPath "$report-航天核账\自然开局.csv"
Assert-SurveyResult ($flights.Count -eq 12 -and @($flights|Where-Object {[long]$_.探测器抵达秒 -le [long]$_.释放秒}).Count -eq 0) '普通开局'
foreach($scene in '太空巡查','气象卫星'){
    $log=Get-Content -LiteralPath "$report-$scene\实机记录.txt" -Raw
    foreach($mode in '1280x720','1920x1080','3840x2160'){
        Assert-SurveyResult ($log.Contains("pixels=($($mode.Replace('x',', ')))")) "$scene $mode"
        $pngs=Get-ChildItem -LiteralPath "$report-$scene\$mode" -File -Filter '*.png'
        $expected=if($scene -eq '太空巡查'){if($mode -eq '1280x720'){117}else{21}}else{if($mode -eq '1280x720'){65}else{17}}
        Assert-SurveyResult ($pngs.Count -eq $expected) "视图 $scene $mode"
        foreach($image in $pngs){
            $s=[IO.File]::OpenRead($image.FullName)
            try{
                $reader=[IO.BinaryReader]::new($s)
                $s.Position=16
                $width=[Net.IPAddress]::NetworkToHostOrder($reader.ReadInt32())
                $height=[Net.IPAddress]::NetworkToHostOrder($reader.ReadInt32())
                Assert-SurveyResult ("$($width)x$height" -eq $mode) $image.Name
            }finally{$s.Dispose()}
        }
    }
}
'已核对本次发行指纹、23 个磁盘存档、100 条年度对照、12 个普通开局、影片和 258 张实机图。'
foreach($mode in '近轨','轻载'){
    $frames=[double[]]([IO.File]::ReadAllLines("$report-轻载\3840x2160\$mode.csv") | Select-Object -Skip 1)
    [array]::Sort($frames)
    $sum=($frames | Measure-Object -Sum).Sum
    $speed=1000*$frames.Length/$sum
    $q=$frames[[int][Math]::Floor(.95*$frames.Length)]
    Assert-SurveyResult ($sum -ge 30000 -and $q -le 16.7 -and $speed -ge 120) "4K $mode 绘制"
    "$mode  $($frames.Length) 帧，累计 $([Math]::Round($sum,3)) 毫秒，平均 $([Math]::Round($speed,2)) 帧，P95 为 $q 毫秒。"
}
$memory=Import-Csv -LiteralPath "$report-进程内存.csv"
Assert-SurveyResult (@($memory | Where-Object 发行指纹 -cne $zip).Count -eq 0) '内存记录版本'
foreach($scene in '远汐双文明-600s','4K高刷-600s'){
    $uhd=$scene -eq '4K高刷-600s'
    $key=if($uhd){'UHD'}else{'Surface'}
    $samples=@($memory|Where-Object 场景 -eq $key)
    Assert-SurveyResult ($samples.Count -gt 0 -and [int]$samples[-1].启动后秒 -gt 590) "$key 进程记录"
    "$key  $($samples.Count) 条进程记录，截至启动后 $($samples[-1].启动后秒) 秒，系统记录的工作集峰值 $([Math]::Round([long]$samples[-1].自启动工作集峰值字节/1MB,1)) MiB。"
    $text=Get-Content -LiteralPath "$report-$scene.txt" -Raw
    Assert-SurveyResult ($text.Contains('PACE_OK ') -and $text.Contains('replay_equal=True')) "$scene 重演"
    $times=[Collections.Generic.List[double]]::new()
    $pauses=[Collections.Generic.List[double]]::new()
    $prior=0L
    $steps=0
    $elapsed=0.0
    $rates=@{1=0;4=0;12=0}
    foreach($line in [IO.File]::ReadLines("$report-$scene.csv")){
        if($line.StartsWith('frame,')){continue}
        $cells=$line.Split(',')
        $ms=[double]$cells[2]
        $pause=[double]$cells[4]
        if($pause -gt 0){$pauses.Add($pause)}
        $times.Add($ms)
        $steps=[int]$cells[3]
        $elapsed=[double]$cells[1]
        $rate=[int]$cells[5]
        $rates[$rate]++
        if($ms -le 0 -or [long]$cells[7] -lt $prior -or [int]$cells[0] -ne $times.Count){throw "帧记录异常 $line"}
        $prior=[long]$cells[7]
    }
    $times.Sort()
    $pauses.Sort()
    $p95=$times[[int][Math]::Ceiling(.95*$times.Count)-1]
    Assert-SurveyResult ($elapsed -ge 600000 -and $steps -ge 2399 -and $pauses.Count -ge 60 -and $pauses[-1] -lt 200 -and $p95 -le 33) "$scene 操作与延时"
    Assert-SurveyResult ($text.Contains("frames=$($times.Count) zoom=$steps pauses=$($pauses.Count)")) "$scene 帧表与实机"
    if($uhd){
        Assert-SurveyResult ($p95 -le 16.7 -and 1000*$times.Count/$elapsed -ge 120) '4K 常规性能目标'
    }
    Assert-SurveyResult ($rates[1] -and $rates[4] -and $rates[12]) "$scene 速度"
    "$scene  帧数 $($times.Count)，实测 $elapsed 毫秒，缩放 $steps 次，暂停 $($pauses.Count) 次，P95 为 $p95 毫秒，最慢暂停 $($pauses[-1]) 毫秒。"
}
'CONFIRM_SURVEY_OK'
