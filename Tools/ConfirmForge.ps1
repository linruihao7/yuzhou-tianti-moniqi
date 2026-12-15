#requires -Version 7
# Read-only consistency and timing checks on the archived S050 release.
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$project=Split-Path $PSScriptRoot
$report="$project\Reports\锻星版"
function Assert-ForgeResult([bool]$ok,[string]$what){if(!$ok){throw "锻星版验证异常　$what"}}
$zip=(Get-FileHash -LiteralPath "$project\Builds\白湾寒潮-锻星版-win64.zip").Hash
Assert-ForgeResult ($zip -ceq '378E00A9ACFDDF7D1CEA5C54E16943AB717D6F43335E8D47F173CBE86B77BC9E') 'S4.0 发行指纹'
$archive=[IO.Compression.ZipFile]::OpenRead("$project\Builds\白湾寒潮-锻星版-win64.zip")
try {
    $checked=0
    foreach($entry in $archive.Entries){
        if(!$entry.Name){continue}
        $local=Join-Path "$project\Builds" $entry.FullName
        $stream=$entry.Open()
        try{$expected=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}
        finally{$stream.Dispose()}
        Assert-ForgeResult ((Get-FileHash -LiteralPath $local).Hash -ceq $expected) $entry.FullName
        $checked++
    }
    "解压版与 ZIP 逐文件比对通过，共 $checked 项。"
} finally {$archive.Dispose()}
foreach($file in 'SHA256.txt','太空巡查\实机记录.txt','气象卫星\实机记录.txt','旧档与交互.txt','工业核账\报告.txt',
          'QA04-QA06.txt','重启画面.txt','工业性能\实机记录.txt','站务巡查\实机记录.txt','冰原巡查\实机记录.txt','工业巡查\实机记录.txt','远汐双文明-600s.txt','4K高刷-600s.txt','复测步骤.txt'){
    Assert-ForgeResult (Get-Content -LiteralPath "$report-$file" -Raw).Contains($zip) $file
}
$steps=Get-Content -LiteralPath "$report-复测步骤.txt" -Raw
foreach($job in 'Forge','Ice','Station','Load','Migration','Archive','Boot','Survey','Weather','Surface','UHD'){
    Assert-ForgeResult ($steps.Contains(" OK $job") -and !$steps.Contains(" FAILED $job")) $job
}
Assert-ForgeResult ($steps.Contains('FORGE_SUITE_OK')) '独立包复测'
$core=Get-ChildItem -LiteralPath "$project\Builds\白湾寒潮-锻星版" -Filter 'Cosmos.Core.dll' -Recurse -File | Get-FileHash
$proof=Get-Content -LiteralPath "$report-工业核账\报告.txt" -Raw
Assert-ForgeResult ($proof.Contains("CORE 0.13.0 $($core.Hash)") -and $proof.Contains('FORGE_PROOF_OK') -and $proof.Contains('SLOTS_OK count=42 records=1748 segments=128 orders=64')) '核账内核'
Assert-ForgeResult (Get-Content -LiteralPath "$report-模拟基准.md" -Raw).Contains('通过 156/156 组，失败 0 组') '回归'
$old=Get-Content -LiteralPath "$report-旧档与交互.txt" -Raw
Assert-ForgeResult (([regex]::Matches($old,'(?m)^BRANCH .*source_sha256=[A-F0-9]{64} replay=[A-F0-9]{64} original=[A-F0-9]{64}')).Count -eq 106 -and $old.Contains('REVISION_ARCHIVE_OK version=0.13.0 rules=S4.0 format=18 stories=8 upgraded=4 retainedMidYear=1 retainedOrbital=14 retainedSurvey=23 retainedStation=29 upgradedStation=1 retainedIce=27 duplicates=0')) '旧版分支'
$boot=Get-Content -LiteralPath "$report-重启画面.txt" -Raw
Assert-ForgeResult ($boot.Contains('DISPLAY_BOOT_OK cases=13 preserved=True') -and ([regex]::Matches($boot,'DISPLAY_LAND_OK')).Count -eq 13) '重启与首次降落'
$film="$report-工业巡查\一块矿石的去向.mp4"
$movie=(Get-FileHash -LiteralPath $film).Hash
$shots=Get-Content -LiteralPath "$report-工业巡查\实机记录.txt" -Raw
Assert-ForgeResult ($shots.Contains("MP4 $movie") -and $shots.Contains('FORGE_CENTURY_OK cameras=100') -and ([regex]::Matches($shots,'fonts=100,125 slot=ferry mouse=True chain=True ships=32 modules=128')).Count -eq 3) '影片、交互与相机切换'
if(Get-Command ffprobe.exe -ErrorAction SilentlyContinue){
    $media=(& ffprobe.exe -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,nb_frames,duration -of json $film | ConvertFrom-Json).streams[0]
    Assert-ForgeResult ($media.width -eq 1280 -and $media.height -eq 720 -and $media.r_frame_rate -eq '24/1' -and [int]$media.nb_frames -eq 1440 -and [double]$media.duration -eq 60) '影片尺寸和时长'
}
Assert-ForgeResult ($shots.Contains('FORGE_FILM_OK frames=1440') -and $shots.Contains('FORGE_CHALLENGE azimuth=8 poles=2') -and $shots.Contains('hidden=0 lodSteps=8') -and ([regex]::Matches($shots,'(?m)^FORGE_MAP time=.*OreCarrier-26 ')).Count -eq 3) '星系拾取和可见性'
$dir="$report-工业核账"
$slots=Import-Csv "$dir\锻星落盘.csv"
$onDisk=@(Get-ChildItem "$dir\样档\*.json" -File | Get-FileHash)
Assert-ForgeResult ($slots.Count -eq 42 -and $onDisk.Count -eq 42 -and !(Compare-Object $slots.样档SHA256 $onDisk.Hash)) '落盘指纹'
$years=Import-Csv "$dir\逐年重演.csv"
Assert-ForgeResult ($years.Count -eq 100 -and ([regex]::Matches($proof,"CENTURY run=[123] digest=$($years[-1].整段)")).Count -eq 3) '重复百年'
for($i=0;$i -lt $years.Count;$i++){
    $a=$years[$i]
    Assert-ForgeResult ([int]$a.年 -eq (106+$i) -and $a.逐日 -ceq $a.逐年 -and $a.逐日 -ceq $a.整段 -and $a.整段 -cmatch '^[A-F0-9]{64}$') "重演 $i"
}
$starts=Import-Csv "$dir\自然开局.csv"
Assert-ForgeResult ($starts.Count -eq 12 -and @($starts|Where-Object { $_.造船 -eq 6 -and $_.返地工具 -eq 3 }).Count -eq 10) '普通开局'
for($i=0;$i -lt 12;$i++){Assert-ForgeResult ([int]$starts[$i].种子 -eq (20261212+$i)) '种子'}
$states=Import-Csv "$dir\情景对照.csv"
$goods=Import-Csv "$dir\质量平衡.csv"
$energy=Import-Csv "$dir\电力燃料与热.csv"
$last=@{}
Assert-ForgeResult ($states.Count -eq 18 -and $goods.Count -eq 1748 -and $goods.Count -eq $energy.Count) '逐日行数'
for($i=0;$i -lt $goods.Count;$i++){
    $r=$goods[$i]
    $p=$energy[$i]
    $key=$r.情景
    $day=if($last.ContainsKey($key)){1+[int]$last[$key].经过日}else{0}
    Assert-ForgeResult ($p.情景 -eq $key -and [int]$r.经过日 -eq $day -and $p.经过日 -eq $r.经过日) "样本连续性 $key $day"
    $last[$key]=$r
    $total=[int]$r.剩余+$r.料仓+$r.中转台+$r.在途+$r.入仓+$r.在炉+$r.金属+$r.零件+$r.装船+$r.送地中+$r.母城+$r.尾料
    Assert-ForgeResult ($total -eq $r.原矿 -and ([int]$r.余层+$r.剥离) -eq $r.初始覆盖层) "矿与覆盖层 $key $day"
    Assert-ForgeResult (([int]$p.耗电+$p.弃电+$p.储电) -eq $p.发电 -and ([int]$p.余热+$p.散热) -eq $p.产热) "电热 $key $day"
    Assert-ForgeResult (([int]$p.原料+$p.制成) -eq $p.初料 -and ([int]$p.站罐+$p.船存+$p.已用) -eq $p.制成) "制油 $key $day"
    Assert-ForgeResult (([int]$p.预留+$p.升空+$p.在途+$p.设备+$p.待装+$p.原料包) -eq $p.建材) "地表出库 $key $day"
}
foreach($s in $states){
    $r=$last[$s.情景]
    Assert-ForgeResult ($r.阶段 -eq $s.结局 -and $r.剩余 -eq $s.余矿 -and $r.母城 -eq $s.母城 -and $r.执勤 -eq 0 -and $r.预约 -eq 0 -and $s.完结 -eq 'True') $s.情景
}
$lots=Import-Csv "$dir\矿权与交接.csv"
$orders=@{}
$assigned=@{}
foreach($row in $lots){
    $key="$($row.情景)/$($row.批号)"
    $orders.Add($key,$row)
    Assert-ForgeResult ([int]$row.实采 -le $row.批复 -and [int]$row.批复 -le $row.申请) "超采 $key"
}
$positions=Import-Csv "$dir\货批位置.csv"
foreach($r in $positions){
    $total=[int]$r.持仓+$r.中转+$r.在途+$r.仓储+$r.在制+$r.金属+$r.零件+$r.已装+$r.尾料+$r.送地中+$r.母城
    $origin=$orders["$($r.情景)/$($r.批号)"]
    Assert-ForgeResult ($total -eq $r.开采 -and $total -le $origin.实采 -and $r.获配 -eq $origin.批复) "货批 $($r.情景) $($r.批号) $($r.经过日)"
}
$parts=Import-Csv "$dir\构件溯源.csv"
foreach($r in $parts){
    $key="$($r.情景)/$($r.来源货批)"
    $origin=$orders[$key]
    Assert-ForgeResult ($r.采矿点 -eq $origin.矿号 -and $r.承运船 -eq $origin.船号 -and $r.签收秒 -eq $origin.交付秒 -and $r.精炼秒 -eq $origin.精炼秒 -and [long]$r.装配秒 -gt $r.精炼秒 -and $r.建造编号 -eq $last[$r.情景].船籍) "溯源 $key"
    $assigned[$key]=[int]$assigned[$key]+$r.质量
}
foreach($key in $orders.Keys){ Assert-ForgeResult ([int]$assigned[$key] -eq $orders[$key].成船) "装船 $key" }
Assert-ForgeResult ($orders.Count -eq 64 -and $orders['造船/27'].成船 -eq 6 -and $orders['造船/27'].尾料 -eq 4 -and $orders['枯竭/27'].批复 -eq 8 -and $orders['枯竭/28'].批复 -eq 2 -and $last.枯竭.剩余 -eq 0 -and $last.枯竭.装船 -eq 5) '主脉与尾脉'
$fills=Import-Csv "$dir\加注凭证.csv"
$consumed=@{}
foreach($r in $fills){
    $amount=if($r.情景 -in '电梯','电梯停电'){3}else{4}
    Assert-ForgeResult (([int]$r.船后-$r.船前) -eq $amount -and ([int]$r.站前-$r.站后) -eq $amount) "加注 $($r.情景)"
    $consumed[$r.情景]=[int]$consumed[$r.情景]+$amount
}
foreach($g in $energy|Group-Object 情景){Assert-ForgeResult ([int]$consumed[$g.Name] -eq $g.Group[-1].已用 -and $g.Group[-1].船存 -eq 0) "耗油 $($g.Name)"}
Assert-ForgeResult ($fills.Count -eq 64 -and ($consumed.Values|Measure-Object -Sum).Sum -eq 252) '18 个样本加注次数与消耗总量'
$sections=Import-Csv "$dir\港口舱段.csv"
Assert-ForgeResult ($sections.Count -eq 128 -and @($sections|Group-Object 独立舱号).Count -eq 128 -and @($sections|Group-Object 泊位).Count -eq 8) '港口规模'
$receipts=$sections|Group-Object 货批
Assert-ForgeResult ($receipts.Count -eq 32) '签收数'
foreach($g in $receipts){
    Assert-ForgeResult ($g.Count -eq 4 -and ($g.Group|Measure-Object 签收 -Sum).Sum -eq $orders["繁忙港/$($g.Name)"].实采) "港区签收 $($g.Name)"
}
$records=Import-Csv "$report-工业性能\3840x2160\进港抽查.csv"
$checks=$records|Group-Object 模拟秒
Assert-ForgeResult ($checks.Count -eq 60 -and $records.Count -eq 1920) '进港频次'
foreach($g in $checks){
    $ids=@{}
    $docks=@{}
    $waiting=0
    foreach($r in $g.Group){
        $ids.Add($r.船号,$r.船籍)
        $cargo=$orders["繁忙港/$($r.批号)"]
        Assert-ForgeResult ($r.几何在场 -eq 1 -and $r.船号 -eq $cargo.船号 -and $r.航次 -eq $cargo.趟次 -and $r.船籍.EndsWith("OreCarrier-$([int]$r.船号+25)") -and [double]$r.屏幕X -ge 0 -and [double]$r.屏幕X -lt 3840 -and [double]$r.屏幕Y -ge 0 -and [double]$r.屏幕Y -lt 2160) "船舶与货批 $($r.船号) $($g.Name)"
        if($r.阶段 -eq 'Queue'){$waiting++}
        if([int]$r.泊位 -gt 0){$docks.Add($r.泊位,$r.船号)}
    }
    Assert-ForgeResult ($ids.Count -eq 32 -and $waiting -eq 24 -and $docks.Count -le 8) "班次 $($g.Name)"
}
"逐日物资与能耗 $($goods.Count) 行，货批位置 $($positions.Count) 行，独立运单 $($lots.Count) 笔，构件 $($parts.Count) 件，加注 $($fills.Count) 次。"
"繁忙港 128 舱段合计签收 $(($sections|Measure-Object 签收 -Sum).Sum)，60 次抽查逐船比对 $($records.Count) 项。"
$totalShots=0
foreach($scene in '工业巡查','冰原巡查','站务巡查','太空巡查','气象卫星'){
    $log=Get-Content -LiteralPath "$report-$scene\实机记录.txt" -Raw
    foreach($mode in '1280x720','1920x1080','3840x2160'){
        Assert-ForgeResult ($log.Contains("pixels=($($mode.Replace('x',', ')))")) "$scene $mode"
        $pngs=Get-ChildItem -LiteralPath "$report-$scene\$mode" -File -Filter '*.png'
        $totalShots+=$pngs.Count
        $expected=if($scene -eq '工业巡查'){if($mode -eq '1280x720'){283}else{50}}elseif($scene -eq '冰原巡查'){if($mode -eq '1280x720'){104}else{39}}elseif($scene -eq '站务巡查'){if($mode -eq '1280x720'){82}else{28}}elseif($scene -eq '太空巡查'){if($mode -eq '1280x720'){117}else{21}}else{if($mode -eq '1280x720'){65}else{17}}
        Assert-ForgeResult ($pngs.Count -eq $expected) "视图 $scene $mode"
        foreach($image in $pngs){
            $s=[IO.File]::OpenRead($image.FullName)
            try{
                $reader=[IO.BinaryReader]::new($s)
                $s.Position=16
                $width=[Net.IPAddress]::NetworkToHostOrder($reader.ReadInt32())
                $height=[Net.IPAddress]::NetworkToHostOrder($reader.ReadInt32())
                Assert-ForgeResult ("$($width)x$height" -eq $mode) $image.Name
            }finally{$s.Dispose()}
        }
    }
}
"已核对本次发行指纹、42 个磁盘存档、106 个旧档、100 条年度对照、12 个普通开局、18 组情景、影片和 $totalShots 张实机图。"
$performance=Get-Content "$report-工业性能\实机记录.txt" -Raw
foreach($mode in '造船厂','繁忙港'){
    $frames=[double[]]([IO.File]::ReadAllLines("$report-工业性能\3840x2160\$mode.csv") | Select-Object -Skip 1)
    [array]::Sort($frames)
    $sum=($frames | Measure-Object -Sum).Sum
    $speed=1000*$frames.Length/$sum
    $q=$frames[[int][Math]::Floor(.95*$frames.Length)]
    $q99=$frames[[int][Math]::Floor(.99*$frames.Length)]
    $slow=@($frames|Where-Object {$_ -gt 33}).Count
    Assert-ForgeResult ($sum -ge 30000 -and $frames[0] -gt 0 -and ($mode -ne '造船厂' -or ($q -le 16.7 -and $speed -ge 120))) "4K $mode 绘制"
    Assert-ForgeResult ($performance -match "FORGE_FPS scene=$mode samples=$($frames.Length) .*p95=$($q.ToString('F3')) p99=$($q99.ToString('F3')) max=$($frames[-1].ToString('F3')) slow=$slow .*replay=True") "$mode 日志和帧表"
    "$mode  $($frames.Length) 帧，累计 $([Math]::Round($sum,3)) 毫秒，平均 $([Math]::Round($speed,2)) 帧，P95 $q 毫秒，P99 $q99 毫秒，最长 $($frames[-1]) 毫秒，超过 33 毫秒共 $slow 帧。"
}
$memory=Import-Csv -LiteralPath "$report-进程内存.csv"
Assert-ForgeResult (@($memory | Where-Object 发行指纹 -cne $zip).Count -eq 0) '内存记录版本'
foreach($scene in '远汐双文明-600s','4K高刷-600s'){
    $uhd=$scene -eq '4K高刷-600s'
    $key=if($uhd){'UHD'}else{'Surface'}
    $samples=@($memory|Where-Object 场景 -eq $key)
    Assert-ForgeResult ($samples.Count -gt 0 -and [int]$samples[-1].启动后秒 -gt 590) "$key 进程记录"
    "$key  $($samples.Count) 条进程记录，截至启动后 $($samples[-1].启动后秒) 秒，系统记录的工作集峰值 $([Math]::Round([long]$samples[-1].自启动工作集峰值字节/1MB,1)) MiB。"
    $text=Get-Content -LiteralPath "$report-$scene.txt" -Raw
    Assert-ForgeResult ($text.Contains('PACE_OK ') -and $text.Contains('replay_equal=True')) "$scene 重演"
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
    Assert-ForgeResult ($elapsed -ge 600000 -and $steps -ge 2399 -and $pauses.Count -ge 60 -and $pauses[-1] -lt 200 -and $p95 -le 33) "$scene 操作与延时"
    Assert-ForgeResult ($text.Contains("frames=$($times.Count) zoom=$steps pauses=$($pauses.Count)")) "$scene 帧表与实机"
    if($uhd){
        Assert-ForgeResult ($p95 -le 16.7 -and 1000*$times.Count/$elapsed -ge 120) '4K 常规性能目标'
    }
    if($uhd){
        Assert-ForgeResult ($text.Contains('UHD_SETTINGS_OK pixels=(3840, 2160) native=(3840, 2160)') -and $text.Contains('UHD_CHECK_OK full=(3840, 2160) restored=(1280, 720) unchanged=True')) '4K 呈现和切窗'
        foreach($view in 'planet','system','docking','lights','signals'){Assert-ForgeResult ($text.Contains("UHD_ORBIT mode=$view ")) $view}
    }
    $p99=$times[[int][Math]::Ceiling(.99*$times.Count)-1]
    foreach($rate in 1,4,12){
        Assert-ForgeResult ([Math]::Abs($rateTimes[$rate]-200000) -lt 1000) "$scene 倍速 $rate"
        $fps=1000*$rates[$rate]/$rateTimes[$rate]
        "  $rate 倍速 $([Math]::Round($fps,2)) FPS，$($rates[$rate]) 帧。"
    }
    "  平均 $([Math]::Round(1000*$times.Count/$elapsed,2)) FPS，P99 $p99 毫秒，最长 $($times[-1]) 毫秒，超过 33 毫秒共 $slow 帧。"
    "$scene  帧数 $($times.Count)，实测 $elapsed 毫秒，缩放 $steps 次，暂停 $($pauses.Count) 次，P95 为 $p95 毫秒，最慢暂停 $($pauses[-1]) 毫秒。"
}
'CONFIRM_FORGE_OK'
