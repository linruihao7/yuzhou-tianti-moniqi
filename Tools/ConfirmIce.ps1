#requires -Version 7
# Read-only consistency and timing checks on the archived S038 release.
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$project=Split-Path $PSScriptRoot
$report="$project\Reports\探冰版"
function Assert-IceResult([bool]$ok,[string]$what){if(!$ok){throw "探冰版验证异常　$what"}}
$zip=(Get-FileHash -LiteralPath "$project\Builds\白湾寒潮-探冰版-win64.zip").Hash
Assert-IceResult ($zip -ceq '7005A9D52AEB25AF7BDFE00FE7A63ED7788A9D6D277BD1DD055DEA6C3B25B3F0') 'S3.0 发行指纹'
$archive=[IO.Compression.ZipFile]::OpenRead("$project\Builds\白湾寒潮-探冰版-win64.zip")
try {
    $checked=0
    foreach($entry in $archive.Entries){
        if(!$entry.Name){continue}
        $local=Join-Path "$project\Builds" $entry.FullName
        $stream=$entry.Open()
        try{$expected=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}
        finally{$stream.Dispose()}
        Assert-IceResult ((Get-FileHash -LiteralPath $local).Hash -ceq $expected) $entry.FullName
        $checked++
    }
    "解压版与 ZIP 逐文件比对通过，共 $checked 项。"
} finally {$archive.Dispose()}
foreach($file in 'SHA256.txt','太空巡查\实机记录.txt','气象卫星\实机记录.txt','旧档与交互.txt','冰原核账\报告.txt',
          'QA04-QA06.txt','重启画面.txt','冰原巡视\实机记录.txt','站务巡查\实机记录.txt','冰原巡查\实机记录.txt','远汐双文明-600s.txt','4K高刷-600s.txt','复测步骤.txt'){
    Assert-IceResult (Get-Content -LiteralPath "$report-$file" -Raw).Contains($zip) $file
}
$steps=Get-Content -LiteralPath "$report-复测步骤.txt" -Raw
foreach($job in 'Ice','Station','Load','Migration','Archive','Boot','Survey','Weather','Surface','UHD'){
    Assert-IceResult ($steps.Contains(" OK $job") -and !$steps.Contains(" FAILED $job")) $job
}
Assert-IceResult ($steps.Contains('ICE_SUITE_OK')) '独立包复测'
$core=Get-ChildItem -LiteralPath "$project\Builds\白湾寒潮-探冰版" -Filter 'Cosmos.Core.dll' -Recurse -File | Get-FileHash
$proof=Get-Content -LiteralPath "$report-冰原核账\报告.txt" -Raw
Assert-IceResult ($proof.Contains("CORE 0.12.0 $($core.Hash)") -and $proof.Contains('ICE_PROOF_OK') -and $proof.Contains('SLOTS_OK count=27 until=220')) '核账内核'
Assert-IceResult (Get-Content -LiteralPath "$report-模拟基准.md" -Raw).Contains('通过 154/154 组，失败 0 组') '回归'
$old=Get-Content -LiteralPath "$report-旧档与交互.txt" -Raw
Assert-IceResult (([regex]::Matches($old,'(?m)^BRANCH .*source_sha256=[A-F0-9]{64} replay=[A-F0-9]{64} original=[A-F0-9]{64}')).Count -eq 79 -and $old.Contains('retainedOrbital=14 retainedSurvey=23 retainedStation=29 upgradedStation=1 duplicates=0')) '旧版分支'
$boot=Get-Content -LiteralPath "$report-重启画面.txt" -Raw
Assert-IceResult ($boot.Contains('DISPLAY_BOOT_OK cases=13 preserved=True') -and ([regex]::Matches($boot,'DISPLAY_LAND_OK')).Count -eq 13) '重启与首次降落'
$film="$report-冰原巡查\远汐的两处冰原.mp4"
$movie=(Get-FileHash -LiteralPath $film).Hash
$shots=Get-Content -LiteralPath "$report-冰原巡查\实机记录.txt" -Raw
Assert-IceResult ($shots.Contains("MP4 $movie") -and $shots.Contains('ICE_CENTURY_OK cameras=100') -and ([regex]::Matches($shots,'fonts=100,125 slot=probe mouse=True split=True lab=4')).Count -eq 3) '影片、交互与相机切换'
if(Get-Command ffprobe.exe -ErrorAction SilentlyContinue){
    $media=(& ffprobe.exe -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,nb_frames,duration -of json $film | ConvertFrom-Json).streams[0]
    Assert-IceResult ($media.width -eq 1280 -and $media.height -eq 720 -and $media.r_frame_rate -eq '24/1' -and [int]$media.nb_frames -eq 1440 -and [double]$media.duration -eq 60) '影片尺寸和时长'
}
$dir="$report-冰原核账"
$ledger=Import-Csv -LiteralPath "$dir\探冰落盘.csv"
$files=Get-ChildItem "$dir\样档" -File -Filter '*.json'|Get-FileHash
Assert-IceResult ($ledger.Count -eq 27 -and $files.Count -eq 27 -and ($ledger.样档SHA256|Sort-Object -Unique).Count -eq 27) '独立存档'
foreach($row in $ledger){
    Assert-IceResult ($row.样档SHA256 -cin $files.Hash) "样档 $($row.经过日)"
}
Assert-IceResult ((@($ledger|Where-Object {[int]$_.在途 -gt 0})).Count -gt 0 -and (@($ledger|Where-Object {[int]$_.签收 -gt [int]$_.解译})).Count -gt 0 -and (@($ledger|Where-Object {[int]$_.入库克 -gt 0})).Count -gt 0) '传输及签收存档'
$years=Import-Csv -LiteralPath "$dir\逐年重演.csv"
Assert-IceResult ($years.Count -eq 100 -and @($years|Where-Object {$_.逐日 -cne $_.逐年 -or $_.逐日 -cne $_.整段}).Count -eq 0) '百年'
$starts=Import-Csv -LiteralPath "$dir\自然开局.csv"
Assert-IceResult ($starts.Count -eq 12 -and @($starts|Where-Object 入库克 -eq 4).Count -eq 10 -and @($starts|Where-Object {$_.原因 -match '优先保留本地口粮' -and $_.种子 -eq '20261221'}).Count -eq 1) '普通开局'
$paths=Import-Csv -LiteralPath "$dir\考察结果.csv"
Assert-IceResult ($paths.Count -eq 15 -and $paths[0].调查方 -eq '冰穹' -and $paths[1].调查方 -eq '极辉' -and $paths[5].合作方 -eq '冰穹') '对照选址'
Assert-IceResult ($paths[0].到家秒 -eq $paths[1].到家秒 -and $paths[0].入库克 -eq 4 -and $paths[1].入库克 -eq 4 -and $paths[2].结果 -eq 'Wreck' -and $paths[3].目标 -eq '灰帆' -and $paths[4].返乡 -eq $paths[4].到家秒 -and [long]$paths[4].返乡 -gt 0) '返回与失败'
foreach($record in '足迹','车辙'){
    Assert-IceResult ((Get-FileHash "$dir\正常$record.csv").Hash -ceq (Get-FileHash "$dir\断联$record.csv").Hash) "中继不影响实际$record"
}
$audit=Import-Csv -LiteralPath "$dir\物料电力与样品.csv"
Assert-IceResult ($audit.Count -eq 315) '材料检查次数'
foreach($r in $audit){
    $t="$($r.航次) $($r.经过日)"
    Assert-IceResult ([int]$r.累计材料 -eq [int]$r.预留+[int]$r.已装载+[int]$r.消耗+[int]$r.母船+[int]$r.探测器+[int]$r.着陆器+[int]$r.独立采样舱+[int]$r.残骸) "货单 $t"
    Assert-IceResult ([int]$r.原始克 -eq [int]$r.现场克+[int]$r.车上克+[int]$r.舱内克+[int]$r.入库克) "样本 $t"
    Assert-IceResult ([int]$r.总电 -eq [int]$r.用电+[int]$r.余电+[int]$r.弃电 -and [int]$r.已用燃料 -le [int]$r.燃料 -and [int]$r.已用维生 -le [int]$r.维生 -and [int]$r.已耗口粮 -le [int]$r.口粮) "保障 $t"
}
$letters=Import-Csv -LiteralPath "$dir\通信时序.csv"
Assert-IceResult (@($letters|Group-Object 航次,接收方,原编号|Where-Object Count -ne 1).Count -eq 0) '重复投递'
foreach($s in $letters){
    $seq=[long[]]@($s.测量秒,$s.发报秒,$s.收到秒,$s.解译秒,$s.采用秒)
    for($j=1;$j -lt 5;$j++){if($seq[$j]){Assert-IceResult ($seq[$j-1] -gt 0 -and $seq[$j] -gt $seq[$j-1]) "通信时序 $($s.航次) $($s.原编号)"}}
}
$access=Import-Csv -LiteralPath "$dir\已知地图与选址.csv"
Assert-IceResult ($access.Count -eq 1260 -and @($access|Where-Object {
    ([int]$_.已解译 -eq 0 -and ($_.水冰上限 -or $_.水冰下限 -or $_.有效报告 -or $_.矿物 -or $_.坡度)) -or
    [int]$_.已采集 -lt [int]$_.已签收 -or [int]$_.已签收 -lt [int]$_.已解译 -or [int]$_.已解译 -lt [int]$_.采用
}).Count -eq 0) '未收信信息隔离'
foreach($case in @('正常 白湾 105.6 冰穹','断联 白湾 105.6 极辉','正常 石脊 105.6 极辉','共享 石脊 105.6 极辉','共享 石脊 109 冰穹')){
    $flight,$viewer,$day,$site=$case.Split(' ')
    $decision=@($access|Where-Object {$_.航次 -eq $flight -and $_.查看方 -eq $viewer -and $_.经过日 -eq $day -and $_.推荐地 -eq $site -and $_.理由})
    Assert-IceResult ($decision.Count -eq 2) "两地判断 $case"
}
Assert-IceResult ($shots.Contains('hidden=0 lodSteps=8') -and $shots.Contains('meshContacts=11')) '遮挡、细节及轮胎支脚检查'
"逐项复算 $($audit.Count) 条材料与样品、$($letters.Count) 份收信记录和 $($access.Count) 个知识状态。"
$totalShots=0
foreach($scene in '冰原巡查','站务巡查','太空巡查','气象卫星'){
    $log=Get-Content -LiteralPath "$report-$scene\实机记录.txt" -Raw
    foreach($mode in '1280x720','1920x1080','3840x2160'){
        Assert-IceResult ($log.Contains("pixels=($($mode.Replace('x',', ')))")) "$scene $mode"
        $pngs=Get-ChildItem -LiteralPath "$report-$scene\$mode" -File -Filter '*.png'
        $totalShots+=$pngs.Count
        $expected=if($scene -eq '冰原巡查'){if($mode -eq '1280x720'){104}else{39}}elseif($scene -eq '站务巡查'){if($mode -eq '1280x720'){82}else{28}}elseif($scene -eq '太空巡查'){if($mode -eq '1280x720'){117}else{21}}else{if($mode -eq '1280x720'){65}else{17}}
        Assert-IceResult ($pngs.Count -eq $expected) "视图 $scene $mode"
        foreach($image in $pngs){
            $s=[IO.File]::OpenRead($image.FullName)
            try{
                $reader=[IO.BinaryReader]::new($s)
                $s.Position=16
                $width=[Net.IPAddress]::NetworkToHostOrder($reader.ReadInt32())
                $height=[Net.IPAddress]::NetworkToHostOrder($reader.ReadInt32())
                Assert-IceResult ("$($width)x$height" -eq $mode) $image.Name
            }finally{$s.Dispose()}
        }
    }
}
"已核对本次发行指纹、27 个磁盘存档、79 个旧档、100 条年度对照、12 个普通开局、三条历史、影片和 $totalShots 张实机图。"
foreach($mode in '巡视'){
    $frames=[double[]]([IO.File]::ReadAllLines("$report-冰原巡视\3840x2160\$mode.csv") | Select-Object -Skip 1)
    [array]::Sort($frames)
    $sum=($frames | Measure-Object -Sum).Sum
    $speed=1000*$frames.Length/$sum
    $q=$frames[[int][Math]::Floor(.95*$frames.Length)]
    Assert-IceResult ($sum -ge 30000 -and $q -le 16.7 -and $speed -ge 120) "4K $mode 绘制"
    "$mode  $($frames.Length) 帧，累计 $([Math]::Round($sum,3)) 毫秒，平均 $([Math]::Round($speed,2)) 帧，P95 为 $q 毫秒。"
}
$memory=Import-Csv -LiteralPath "$report-进程内存.csv"
Assert-IceResult (@($memory | Where-Object 发行指纹 -cne $zip).Count -eq 0) '内存记录版本'
foreach($scene in '远汐双文明-600s','4K高刷-600s'){
    $uhd=$scene -eq '4K高刷-600s'
    $key=if($uhd){'UHD'}else{'Surface'}
    $samples=@($memory|Where-Object 场景 -eq $key)
    Assert-IceResult ($samples.Count -gt 0 -and [int]$samples[-1].启动后秒 -gt 590) "$key 进程记录"
    "$key  $($samples.Count) 条进程记录，截至启动后 $($samples[-1].启动后秒) 秒，系统记录的工作集峰值 $([Math]::Round([long]$samples[-1].自启动工作集峰值字节/1MB,1)) MiB。"
    $text=Get-Content -LiteralPath "$report-$scene.txt" -Raw
    Assert-IceResult ($text.Contains('PACE_OK ') -and $text.Contains('replay_equal=True')) "$scene 重演"
    $times=[Collections.Generic.List[double]]::new()
    $pauses=[Collections.Generic.List[double]]::new()
    $prior=0L
    $steps=0
    $elapsed=0.0
    $rates=@{1=0;4=0;12=0}
    $rateTimes=@{1=0.0;4=0.0;12=0.0}
    $slow=0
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
        $rateTimes[$rate]+=$ms
        if($ms -gt 33){$slow++}
        if($ms -le 0 -or [long]$cells[7] -lt $prior -or [int]$cells[0] -ne $times.Count){throw "帧记录异常 $line"}
        $prior=[long]$cells[7]
    }
    $times.Sort()
    $pauses.Sort()
    $p95=$times[[int][Math]::Ceiling(.95*$times.Count)-1]
    Assert-IceResult ($elapsed -ge 600000 -and $steps -ge 2399 -and $pauses.Count -ge 60 -and $pauses[-1] -lt 200 -and $p95 -le 33) "$scene 操作与延时"
    Assert-IceResult ($text.Contains("frames=$($times.Count) zoom=$steps pauses=$($pauses.Count)")) "$scene 帧表与实机"
    if($uhd){
        Assert-IceResult ($p95 -le 16.7 -and 1000*$times.Count/$elapsed -ge 120) '4K 常规性能目标'
    }
    $p99=$times[[int][Math]::Ceiling(.99*$times.Count)-1]
    foreach($rate in 1,4,12){
        Assert-IceResult ([Math]::Abs($rateTimes[$rate]-200000) -lt 1000) "$scene 倍速 $rate"
        $fps=1000*$rates[$rate]/$rateTimes[$rate]
        "  $rate 倍速 $([Math]::Round($fps,2)) FPS，$($rates[$rate]) 帧。"
    }
    "  平均 $([Math]::Round(1000*$times.Count/$elapsed,2)) FPS，P99 $p99 毫秒，最长 $($times[-1]) 毫秒，超过 33 毫秒共 $slow 帧。"
    "$scene  帧数 $($times.Count)，实测 $elapsed 毫秒，缩放 $steps 次，暂停 $($pauses.Count) 次，P95 为 $p95 毫秒，最慢暂停 $($pauses[-1]) 毫秒。"
}
'CONFIRM_ICE_OK'
