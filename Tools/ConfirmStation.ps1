#requires -Version 7
# Read-only consistency and timing checks on the archived S028 release.
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$project=Split-Path $PSScriptRoot
$report="$project\Reports\合港版"
function Assert-StationResult([bool]$ok,[string]$what){if(!$ok){throw "合港版验证异常　$what"}}
$zip=(Get-FileHash -LiteralPath "$project\Builds\白湾寒潮-合港版-win64.zip").Hash
Assert-StationResult ($zip -ceq 'A1847F5C3ED0BDF7A97137C13668CBFB87CC8758E87E42F7AAD30150BDC0B522') 'S2.0 发行指纹'
$archive=[IO.Compression.ZipFile]::OpenRead("$project\Builds\白湾寒潮-合港版-win64.zip")
try {
    $checked=0
    foreach($entry in $archive.Entries){
        if(!$entry.Name){continue}
        $local=Join-Path "$project\Builds" $entry.FullName
        $stream=$entry.Open()
        try{$expected=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}
        finally{$stream.Dispose()}
        Assert-StationResult ((Get-FileHash -LiteralPath $local).Hash -ceq $expected) $entry.FullName
        $checked++
    }
    "解压版与 ZIP 逐文件比对通过，共 $checked 项。"
} finally {$archive.Dispose()}
foreach($file in 'SHA256.txt','太空巡查\实机记录.txt','气象卫星\实机记录.txt','旧档与交互.txt','站务核账\报告.txt',
          'QA04-QA06.txt','重启画面.txt','空间站施工\实机记录.txt','站务巡查\实机记录.txt','远汐双文明-600s.txt','4K高刷-600s.txt','复测步骤.txt'){
    Assert-StationResult (Get-Content -LiteralPath "$report-$file" -Raw).Contains($zip) $file
}
$steps=Get-Content -LiteralPath "$report-复测步骤.txt" -Raw
foreach($job in 'Station','Load','Migration','Archive','Boot','Survey','Weather','Surface','UHD'){
    Assert-StationResult ($steps.Contains(" OK $job") -and !$steps.Contains(" FAILED $job")) $job
}
Assert-StationResult ($steps.Contains('STATION_SUITE_OK')) '独立包复测'
$core=Get-ChildItem -LiteralPath "$project\Builds\白湾寒潮-合港版" -Filter 'Cosmos.Core.dll' -Recurse -File | Get-FileHash
$proof=Get-Content -LiteralPath "$report-站务核账\报告.txt" -Raw
Assert-StationResult ($proof.Contains("CORE 0.11.0 $($core.Hash)") -and $proof.Contains('STATION_PROOF_OK') -and $proof.Contains('SLOTS_OK count=30 until=370')) '核账内核'
Assert-StationResult (Get-Content -LiteralPath "$report-模拟基准.md" -Raw).Contains('通过 152/152 组，失败 0 组') '回归'
$old=Get-Content -LiteralPath "$report-旧档与交互.txt" -Raw
Assert-StationResult (([regex]::Matches($old,'(?m)^BRANCH .*source_sha256=[A-F0-9]{64} replay=[A-F0-9]{64} original=[A-F0-9]{64}')).Count -eq 49 -and $old.Contains('retainedOrbital=14 retainedSurvey=23 duplicates=0')) '旧版分支'
$boot=Get-Content -LiteralPath "$report-重启画面.txt" -Raw
Assert-StationResult ($boot.Contains('DISPLAY_BOOT_OK cases=13 preserved=True') -and ([regex]::Matches($boot,'DISPLAY_LAND_OK')).Count -eq 13) '重启与首次降落'
$film="$report-站务巡查\少到的一节舱段.mp4"
$movie=(Get-FileHash -LiteralPath $film).Hash
$shots=Get-Content -LiteralPath "$report-站务巡查\实机记录.txt" -Raw
Assert-StationResult ($shots.Contains("MP4 $movie") -and $shots.Contains('STATION_CENTURY_OK cameras=100') -and ([regex]::Matches($shots,'fonts=100,125 slot=6 mouse=True queue=True graduate=3')).Count -eq 3) '影片、交互与相机切换'
if(Get-Command ffprobe.exe -ErrorAction SilentlyContinue){
    $media=(& ffprobe.exe -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,nb_frames,duration -of json $film | ConvertFrom-Json).streams[0]
    Assert-StationResult ($media.width -eq 1280 -and $media.height -eq 720 -and $media.r_frame_rate -eq '24/1' -and [int]$media.nb_frames -eq 1152 -and [double]$media.duration -eq 48) '影片尺寸和时长'
}
$ledger=Import-Csv -LiteralPath "$report-站务核账\出资与落盘.csv"
$files=Get-ChildItem "$report-站务核账\样档" -File -Filter '*.json'|Get-FileHash
Assert-StationResult ($ledger.Count -eq 30 -and $files.Count -eq 30 -and ($ledger.样档SHA256|Sort-Object -Unique).Count -eq 30) '独立存档'
$topology=Import-Csv -LiteralPath "$report-站务核账\舱段拓扑.csv"
Assert-StationResult ($topology.Count -eq 210) '舱段快照'
foreach($row in $ledger){
    $day=$row.开工后天数
    Assert-StationResult ($row.样档SHA256 -cin $files.Hash) "样档 $day"
    Assert-StationResult ((@($topology|Where-Object 开工后天数 -eq $day|Select-Object -ExpandProperty 编号 -Unique)).Count -eq 7) "舱位 $day"
    $actual=[int]$row.候发在途+[int]$row.站内待装+[int]$row.已安装+[int]$row.备件+[int]$row.已耗
    Assert-StationResult ($actual -eq [int]$row.实付 -and $actual -eq [int]$row.首城+[int]$row.合作者) "物料 $day"
    Assert-StationResult ([int]$row.购粮 -eq [int]$row.船粮+[int]$row.站粮+[int]$row.耗粮) "口粮 $day"
    Assert-StationResult ([int]$row.累计发电 -eq [int]$row.用电+[int]$row.储能+[int]$row.弃电) "电力 $day"
}
$years=Import-Csv -LiteralPath "$report-站务核账\逐年重演.csv"
Assert-StationResult ($years.Count -eq 100 -and @($years|Where-Object {$_.逐日 -cne $_.逐年 -or $_.逐日 -cne $_.整段}).Count -eq 0) '百年'
$starts=Import-Csv -LiteralPath "$report-站务核账\自然开局.csv"
Assert-StationResult ($starts.Count -eq 12 -and @($starts|Where-Object 级别 -eq 3).Count -eq 11 -and @($starts|Where-Object {$_.原因 -match '优先保留本地口粮' -and $_.种子 -eq '20261221'}).Count -eq 1) '普通开局'
$paths=Import-Csv -LiteralPath "$report-站务核账\三条历史.csv"
Assert-StationResult ($paths.Count -eq 18) '三条历史'
$open=@{'如期'=3252830400L;'延误'=3254212800L;'停供'=0L}
foreach($name in $open.Keys){
    $items=@($paths|Where-Object 历史 -eq $name)
    Assert-StationResult (($items.开工天数 -join ',') -eq '55,70,124,184,260,370' -and [long]$items[-1].温室启用秒 -eq $open[$name]) "温室 $name"
    if($name -eq '停供'){
        Assert-StationResult ($items[3].缩减服务 -eq 'True' -and $items[4].封存 -eq 'True' -and [int]$items[4].成员在岗 -eq 0 -and [int]$items[4].成员在途 -eq 0) '撤离'
    }else{
        $trips=Import-Csv -LiteralPath "$report-站务核账\${name}船次.csv"
        $ship=@($trips|Where-Object 货批 -eq 14)
        Assert-StationResult ($ship.Count -eq 1 -and [long]$ship[0].锁定 -lt [long]$ship[0].签收 -and [long]$ship[0].签收 -lt $open[$name]) "唯一交付 $name"
    }
}
$totalShots=0
foreach($scene in '站务巡查','太空巡查','气象卫星'){
    $log=Get-Content -LiteralPath "$report-$scene\实机记录.txt" -Raw
    foreach($mode in '1280x720','1920x1080','3840x2160'){
        Assert-StationResult ($log.Contains("pixels=($($mode.Replace('x',', ')))")) "$scene $mode"
        $pngs=Get-ChildItem -LiteralPath "$report-$scene\$mode" -File -Filter '*.png'
        $totalShots+=$pngs.Count
        $expected=if($scene -eq '站务巡查'){if($mode -eq '1280x720'){82}else{28}}elseif($scene -eq '太空巡查'){if($mode -eq '1280x720'){117}else{21}}else{if($mode -eq '1280x720'){65}else{17}}
        Assert-StationResult ($pngs.Count -eq $expected) "视图 $scene $mode"
        foreach($image in $pngs){
            $s=[IO.File]::OpenRead($image.FullName)
            try{
                $reader=[IO.BinaryReader]::new($s)
                $s.Position=16
                $width=[Net.IPAddress]::NetworkToHostOrder($reader.ReadInt32())
                $height=[Net.IPAddress]::NetworkToHostOrder($reader.ReadInt32())
                Assert-StationResult ("$($width)x$height" -eq $mode) $image.Name
            }finally{$s.Dispose()}
        }
    }
}
"已核对本次发行指纹、30 个磁盘存档、49 个旧档、100 条年度对照、12 个普通开局、三条历史、影片和 $totalShots 张实机图。"
foreach($mode in '施工'){
    $frames=[double[]]([IO.File]::ReadAllLines("$report-空间站施工\3840x2160\$mode.csv") | Select-Object -Skip 1)
    [array]::Sort($frames)
    $sum=($frames | Measure-Object -Sum).Sum
    $speed=1000*$frames.Length/$sum
    $q=$frames[[int][Math]::Floor(.95*$frames.Length)]
    Assert-StationResult ($sum -ge 30000 -and $q -le 16.7 -and $speed -ge 120) "4K $mode 绘制"
    "$mode  $($frames.Length) 帧，累计 $([Math]::Round($sum,3)) 毫秒，平均 $([Math]::Round($speed,2)) 帧，P95 为 $q 毫秒。"
}
$memory=Import-Csv -LiteralPath "$report-进程内存.csv"
Assert-StationResult (@($memory | Where-Object 发行指纹 -cne $zip).Count -eq 0) '内存记录版本'
foreach($scene in '远汐双文明-600s','4K高刷-600s'){
    $uhd=$scene -eq '4K高刷-600s'
    $key=if($uhd){'UHD'}else{'Surface'}
    $samples=@($memory|Where-Object 场景 -eq $key)
    Assert-StationResult ($samples.Count -gt 0 -and [int]$samples[-1].启动后秒 -gt 590) "$key 进程记录"
    "$key  $($samples.Count) 条进程记录，截至启动后 $($samples[-1].启动后秒) 秒，系统记录的工作集峰值 $([Math]::Round([long]$samples[-1].自启动工作集峰值字节/1MB,1)) MiB。"
    $text=Get-Content -LiteralPath "$report-$scene.txt" -Raw
    Assert-StationResult ($text.Contains('PACE_OK ') -and $text.Contains('replay_equal=True')) "$scene 重演"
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
    Assert-StationResult ($elapsed -ge 600000 -and $steps -ge 2399 -and $pauses.Count -ge 60 -and $pauses[-1] -lt 200 -and $p95 -le 33) "$scene 操作与延时"
    Assert-StationResult ($text.Contains("frames=$($times.Count) zoom=$steps pauses=$($pauses.Count)")) "$scene 帧表与实机"
    if($uhd){
        Assert-StationResult ($p95 -le 16.7 -and 1000*$times.Count/$elapsed -ge 120) '4K 常规性能目标'
    }
    Assert-StationResult ($rates[1] -and $rates[4] -and $rates[12]) "$scene 速度"
    "$scene  帧数 $($times.Count)，实测 $elapsed 毫秒，缩放 $steps 次，暂停 $($pauses.Count) 次，P95 为 $p95 毫秒，最慢暂停 $($pauses[-1]) 毫秒。"
}
'CONFIRM_STATION_OK'
