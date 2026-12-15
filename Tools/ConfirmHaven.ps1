#requires -Version 7
# Read-only consistency and timing checks on the archived S060 release.
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$project=Split-Path $PSScriptRoot
$report="$project\Reports\旋城版"
function Assert-HavenResult([bool]$ok,[string]$what){if(!$ok){throw "旋城版验证异常　$what"}}
$zip=(Get-FileHash -LiteralPath "$project\Builds\白湾寒潮-旋城版-win64.zip").Hash
Assert-HavenResult ($zip -ceq 'E7761B1CF04E1DADEE6B8BB1E75D92DEB1A29A209026A63DE36EF152E76F1445') 'S5.0 发行指纹'
$archive=[IO.Compression.ZipFile]::OpenRead("$project\Builds\白湾寒潮-旋城版-win64.zip")
try {
    $checked=0
    foreach($entry in $archive.Entries){
        if(!$entry.Name){continue}
        $local=Join-Path "$project\Builds" $entry.FullName
        $stream=$entry.Open()
        try{$expected=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}
        finally{$stream.Dispose()}
        Assert-HavenResult ((Get-FileHash -LiteralPath $local).Hash -ceq $expected) $entry.FullName
        $checked++
    }
    "解压版与 ZIP 逐文件比对通过，共 $checked 项。"
} finally {$archive.Dispose()}
foreach($file in 'SHA256.txt','太空巡查\实机记录.txt','气象卫星\实机记录.txt','旧档与交互.txt','人口核账\报告.txt',
          'QA04-QA06.txt','重启画面.txt','旋城性能\实机记录.txt','站务巡查\实机记录.txt','工业巡查\实机记录.txt','冰原巡查\实机记录.txt','旋城巡查\实机记录.txt','三星六文明-600s.txt','远汐双文明-600s.txt','4K高刷-600s.txt','复测步骤.txt'){
    Assert-HavenResult (Get-Content -LiteralPath "$report-$file" -Raw).Contains($zip) $file
}
$steps=Get-Content -LiteralPath "$report-复测步骤.txt" -Raw
foreach($job in 'Haven','Forge','Ice','Station','Load','Migration','Archive','Boot','Survey','Weather','Surface','Expanded','UHD'){
    Assert-HavenResult ($steps.Contains(" OK $job") -and !$steps.Contains(" FAILED $job")) $job
}
Assert-HavenResult ($steps.Contains('HAVEN_SUITE_OK')) '独立包复测'
$core=Get-ChildItem -LiteralPath "$project\Builds\白湾寒潮-旋城版" -Filter 'Cosmos.Core.dll' -Recurse -File | Get-FileHash
$proof=Get-Content -LiteralPath "$report-人口核账\报告.txt" -Raw
Assert-HavenResult ($proof.Contains("CORE 0.14.0 $($core.Hash)") -and $proof.Contains('HAVEN_PROOF_OK') -and $proof.Contains('slots=35 cases=12 routes=7')) '核账内核'
Assert-HavenResult (Get-Content -LiteralPath "$report-模拟基准.md" -Raw).Contains('通过 158/158 组，失败 0 组') '回归'
$old=Get-Content -LiteralPath "$report-旧档与交互.txt" -Raw
Assert-HavenResult (([regex]::Matches($old,'(?m)^BRANCH .*source_sha256=[A-F0-9]{64} replay=[A-F0-9]{64} original=[A-F0-9]{64}')).Count -eq 148 -and $old.Contains('REVISION_ARCHIVE_OK version=0.14.0 rules=S5.0 format=19 stories=8 upgraded=4 retainedMidYear=1 retainedOrbital=14 retainedSurvey=23 retainedStation=29 upgradedStation=1 retainedIce=27 retainedForge=42 duplicates=0')) '旧版分支'
$qa=Get-Content -LiteralPath "$report-QA04-QA06.txt" -Raw
Assert-HavenResult ($qa.Contains('QA04_OK original=unchanged backup=unchanged') -and $qa -match 'QA06_OK left=(\d+) right=(\d+) delta=\d+ catalog_ms=([\d.]+) load_ms=([\d.]+) pair_ms=([\d.]+)') '隔离档恢复和读取'
Assert-HavenResult ([int]$Matches[1] -ge 100000 -and [int]$Matches[2] -ge 100000 -and [double]$Matches[3] -gt 0 -and [double]$Matches[4] -le 5000 -and [double]$Matches[5] -le 10000) '大历史读取'
$geo=Get-Content "$report-几何预检.txt" -Raw
Assert-HavenResult ($geo.Contains('buried=0 inside=0 overlaps=0') -and $geo.Contains('tris=3364424 invalid=0 reversed=0')) '几何预检'
$boot=Get-Content -LiteralPath "$report-重启画面.txt" -Raw
Assert-HavenResult ($boot.Contains('DISPLAY_BOOT_OK cases=13 preserved=True') -and ([regex]::Matches($boot,'DISPLAY_LAND_OK')).Count -eq 13) '重启与首次降落'
$film="$report-旋城巡查\出生在旋转城的孩子.mp4"
$movie=(Get-FileHash -LiteralPath $film).Hash
$shots=Get-Content -LiteralPath "$report-旋城巡查\实机记录.txt" -Raw
Assert-HavenResult ($shots.Contains("MP4 $movie") -and $shots.Contains('HAVEN_CENTURY_OK cameras=100') -and ([regex]::Matches($shots,'fonts=100,125 slot=passenger mouse=True generations=3 sides=2')).Count -eq 3) '影片、交互与相机切换'
if(Get-Command ffprobe.exe -ErrorAction SilentlyContinue){
    $media=(& ffprobe.exe -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,nb_frames,duration -of json $film | ConvertFrom-Json).streams[0]
    Assert-HavenResult ($media.width -eq 1280 -and $media.height -eq 720 -and $media.r_frame_rate -eq '24/1' -and [int]$media.nb_frames -eq 1440 -and [double]$media.duration -eq 60) '影片尺寸和时长'
}
Assert-HavenResult ($shots.Contains('HAVEN_FILM_OK frames=1440') -and $shots.Contains('HAVEN_CHALLENGE azimuth=8 poles=2') -and $shots.Contains('hidden=0 lodSteps=8') -and ([regex]::Matches($shots,'(?m)^HAVEN_MAP t=.*HavenShuttle-32 ')).Count -eq 3) '星系拾取和可见性'
Assert-HavenResult (([regex]::Matches($shots,'HAVEN_WINDOW ticket=41 cargo=cancelled loaded=False')).Count -eq 3) '熄灯窗口追查'
$dir="$report-人口核账"
$slots=Import-Csv "$dir\旋城落盘.csv"
$onDisk=@(Get-ChildItem "$dir\样档\*.json" -File)
Assert-HavenResult ($slots.Count -eq 35 -and $onDisk.Count -eq 35 -and !(Compare-Object $slots.文件 $onDisk.Name)) '样档路径'
foreach($s in $slots){
    Assert-HavenResult ((Get-FileHash -LiteralPath "$dir\样档\$($s.文件)").Hash -ceq $s.SHA256) $s.文件
}
$years=Import-Csv "$dir\逐年重演.csv"
Assert-HavenResult ($years.Count -eq 100 -and ([regex]::Matches($proof,"CENTURY run=[123] digest=$($years[-1].整段)")).Count -eq 3) '重复百年'
for($i=0;$i -lt $years.Count;$i++){
    $a=$years[$i]
    Assert-HavenResult ([int]$a.年 -eq (107+$i) -and $a.整段 -cmatch '^[A-F0-9]{64}$' -and $a.逐日 -ceq $a.逐年 -and $a.整段 -ceq $a.逐年) "年度 $i"
}
$natural=Import-Csv "$dir\自然开局.csv"
Assert-HavenResult ($natural.Count -eq 12 -and !(Compare-Object (20261212..20261223) ([int[]]$natural.种子))) '普通开局'
$choices=Import-Csv "$dir\方向对照.csv"
Assert-HavenResult ($choices.Count -eq 7 -and ($choices.方向|Sort-Object -Unique).Count -eq 7 -and !($choices|Where-Object {$_.转向 -eq $_.方向})) '偏好与改道'
$cases=Import-Csv "$dir\情景对照.csv"
Assert-HavenResult ($cases.Count -eq 12 -and ($cases.情景|Sort-Object -Unique).Count -eq 12) '情景'
$families=@{}
foreach($p in Import-Csv "$dir\家谱.csv"){
    $id=$p.情景+'/'+$p.编号
    Assert-HavenResult (!$families.ContainsKey($id) -and [long]$p.出生秒 -gt 0 -and ([long]$p.离世秒 -eq 0 -or [long]$p.离世秒 -gt [long]$p.出生秒)) $id
    $families[$id]=$p
}
foreach($item in '三代/168','留城/168','返乡/168'){
    $person=$families[$item]
    $homes=@{'三代/168'=2;'留城/168'=1;'返乡/168'=0}
    Assert-HavenResult ($person.代 -eq '3' -and $person.出生地 -eq '1' -and [int]$person.居所 -eq $homes[$item]) $item
}
$ports=Import-Csv "$dir\聚落.csv"
foreach($day in 120,240,390){
    $port=@($ports|Where-Object {$_.情景 -eq '三代' -and $_.编号 -eq '1' -and [int]$_.经过日 -eq $day})
    Assert-HavenResult ($port.Count -eq 1 -and [int]$port[0].当班 -gt 0 -and [int]$port[0].居民 -gt 0) "三级后各舱功能 $day"
}
$rows=Import-Csv "$dir\人口收支.csv"
$last=@{}
foreach($a in $rows){
    $k=$a.情景
    $n=[int]$a.期初+[int]$a.离开地表+[int]$a.出生-[int]$a.离世-[int]$a.返回地表
    if($n -ne [int]$a.人数 -or $n -ne [int]$a.在外+[int]$a.在途 -or [int]$last[$k] -ne [int]$a.期初){throw "人口不连续 $k $($a.世界秒)"}
    $last[$k]=$n
}
$stars=Import-Csv "$dir\星系收支.csv"
Assert-HavenResult ($stars.Count -eq 6) '规模对照'
foreach($a in $stars){
    $n=[int]$a.离港+[int]$a.出生-[int]$a.离世-[int]$a.返回
    Assert-HavenResult ($n -eq [int]$a.在外+[int]$a.在途 -and $n -eq [int]$last[$a.场景] -and $a.世界摘要 -ceq $a.重演摘要 -and [int]$a.文明 -eq 2*[int]$a.星系数) $a.场景
}
$balances=Import-Csv "$dir\货物与能流.csv"
foreach($a in $balances){
    if([int]$a.母港拨粮+[int]$a.收成 -ne [int]$a.库存粮+[int]$a.船载粮+[int]$a.用粮 -or
       [int]$a.母港拨件+[int]$a.本地制件 -ne [int]$a.库存件+[int]$a.船载件+[int]$a.用件 -or
       [int]$a.发电 -ne [int]$a.耗电+[int]$a.弃电+[int]$a.储电){throw "供需不平 $($a.情景) $($a.经过日)"}
}
$trips=@{}
foreach($a in Import-Csv "$dir\航班交割.csv"){
    $id=$a.情景+'/'+$a.航次
    if($trips.ContainsKey($id) -or ([int]$a.乘员 -gt 0 -and !$families.ContainsKey($a.情景+'/'+$a.乘员))){throw $id}
    if($a.阶段 -eq 'Arrived'){
        Assert-HavenResult ([long]$a.开单秒 -lt [long]$a.离港秒 -and [long]$a.离港秒 -lt [long]$a.对接秒 -and [long]$a.对接秒 -lt [long]$a.交付秒) $id
    }
    $trips[$id]=$a
}
Assert-HavenResult ($trips['断件/41'].阶段 -eq 'Cancelled' -and [int]$trips['断件/41'].件 -gt 0 -and [long]$trips['断件/41'].离港秒 -eq 0 -and $trips['断件/52'].乘员 -eq '110') '停航和撤离'
foreach($a in Import-Csv "$dir\构件去向.csv"){
    $id=$a.情景+'/'+$a.原始运单
    $n=[int]$a.实际签收
    Assert-HavenResult ($n -eq [int]$a.入舱+[int]$a.余存+[int]$a.转运+[int]$a.消耗 -and $n -eq [int]$trips[$id].件 -and $trips[$id].阶段 -eq 'Arrived') $id
}
foreach($a in Import-Csv "$dir\舱史.csv"){
    Assert-HavenResult ([long]$a.建造秒 -lt [long]$a.安装秒 -and [long]$a.安装秒 -lt [long]$a.投用秒 -and [int]$a.住户 -le [int]$a.床位) "$($a.情景) $($a.舱) 级舱"
}
foreach($a in Import-Csv "$dir\来信.csv"){
    if([long]$a.执行秒 -gt 0){
        Assert-HavenResult ([long]$a.收信秒 -gt [long]$a.发信秒 -and [long]$a.执行秒 -gt [long]$a.收信秒) $a.说明
    }
}
"逐行核实 $($rows.Count) 次人口变动、$($balances.Count) 份供需快照、$($trips.Count) 张运单与 6 份星系结算。"
$totalShots=0
foreach($scene in '旋城巡查','工业巡查','冰原巡查','站务巡查','太空巡查','气象卫星'){
    $log=Get-Content -LiteralPath "$report-$scene\实机记录.txt" -Raw
    foreach($mode in '1280x720','1920x1080','3840x2160'){
        Assert-HavenResult ($log.Contains("pixels=($($mode.Replace('x',', ')))")) "$scene $mode"
        $pngs=Get-ChildItem -LiteralPath "$report-$scene\$mode" -File -Filter '*.png'
        $totalShots+=$pngs.Count
        $expected=if($scene -in '旋城巡查','工业巡查'){if($mode -eq '1280x720'){283}else{50}}elseif($scene -eq '冰原巡查'){if($mode -eq '1280x720'){104}else{39}}elseif($scene -eq '站务巡查'){if($mode -eq '1280x720'){82}else{28}}elseif($scene -eq '太空巡查'){if($mode -eq '1280x720'){117}else{21}}else{if($mode -eq '1280x720'){65}else{17}}
        Assert-HavenResult ($pngs.Count -eq $expected) "视图 $scene $mode"
        foreach($image in $pngs){
            $s=[IO.File]::OpenRead($image.FullName)
            try{
                $reader=[IO.BinaryReader]::new($s)
                $s.Position=16
                $width=[Net.IPAddress]::NetworkToHostOrder($reader.ReadInt32())
                $height=[Net.IPAddress]::NetworkToHostOrder($reader.ReadInt32())
                Assert-HavenResult ("$($width)x$height" -eq $mode) $image.Name
            }finally{$s.Dispose()}
        }
    }
}
"已核对本次发行指纹、35 个磁盘存档、148 个旧档、100 条年度对照、12 个普通开局、12 组情景、影片和 $totalShots 张实机图。"
$performance=Get-Content "$report-旋城性能\实机记录.txt" -Raw
foreach($mode in '旋转城','接驳换班'){
    $frames=[double[]]([IO.File]::ReadAllLines("$report-旋城性能\3840x2160\$mode.csv") | Select-Object -Skip 1)
    [array]::Sort($frames)
    $sum=($frames | Measure-Object -Sum).Sum
    $speed=1000*$frames.Length/$sum
    $q=$frames[[int][Math]::Floor(.95*$frames.Length)]
    $q99=$frames[[int][Math]::Floor(.99*$frames.Length)]
    $slow=@($frames|Where-Object {$_ -gt 33}).Count
    Assert-HavenResult ($sum -ge 30000 -and $frames[0] -gt 0 -and $q -le 16.7 -and $speed -ge 120) "4K $mode 绘制"
    Assert-HavenResult ($performance -match "HAVEN_FPS scene=$mode samples=$($frames.Length) .*p95=$($q.ToString('F3')) p99=$($q99.ToString('F3')) max=$($frames[-1].ToString('F3')) slow=$slow .*replay=True") "$mode 日志和帧表"
    "$mode  $($frames.Length) 帧，累计 $([Math]::Round($sum,3)) 毫秒，平均 $([Math]::Round($speed,2)) 帧，P95 $q 毫秒，P99 $q99 毫秒，最长 $($frames[-1]) 毫秒，超过 33 毫秒共 $slow 帧。"
}
$memory=Import-Csv -LiteralPath "$report-进程内存.csv"
Assert-HavenResult (@($memory | Where-Object 发行指纹 -cne $zip).Count -eq 0) '内存记录版本'
foreach($scene in '远汐双文明-600s','三星六文明-600s','4K高刷-600s'){
    $uhd=$scene -eq '4K高刷-600s'
    $key=if($uhd){'UHD'}elseif($scene -eq '三星六文明-600s'){'Expanded'}else{'Surface'}
    $samples=@($memory|Where-Object 场景 -eq $key)
    Assert-HavenResult ($samples.Count -gt 0 -and [int]$samples[-1].启动后秒 -gt 590) "$key 进程记录"
    "$key  $($samples.Count) 条进程记录，截至启动后 $($samples[-1].启动后秒) 秒，系统记录的工作集峰值 $([Math]::Round([long]$samples[-1].自启动工作集峰值字节/1MB,1)) MiB。"
    $text=Get-Content -LiteralPath "$report-$scene.txt" -Raw
    Assert-HavenResult ($text.Contains('PACE_OK ') -and $text.Contains('replay_equal=True')) "$scene 重演"
    if($key -eq 'Expanded'){Assert-HavenResult ($text.Contains('PACE_EXPANDED stars=3 districts=108')) '三恒星六文明扩容'}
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
    Assert-HavenResult ($elapsed -ge 600000 -and $steps -ge 2399 -and $pauses.Count -ge 60 -and $pauses[-1] -lt 200 -and $p95 -le 33) "$scene 操作与延时"
    Assert-HavenResult ($text.Contains("frames=$($times.Count) zoom=$steps pauses=$($pauses.Count)")) "$scene 帧表与实机"
    if($uhd){
        Assert-HavenResult ($p95 -le 16.7 -and 1000*$times.Count/$elapsed -ge 120) '4K 常规性能目标'
    }
    if($uhd){
        Assert-HavenResult ($text.Contains('UHD_SETTINGS_OK pixels=(3840, 2160) native=(3840, 2160)') -and $text.Contains('UHD_CHECK_OK full=(3840, 2160) restored=(1280, 720) unchanged=True')) '4K 呈现和切窗'
        foreach($view in 'planet','system','docking','lights','signals'){Assert-HavenResult ($text.Contains("UHD_ORBIT mode=$view ")) $view}
    }
    $p99=$times[[int][Math]::Ceiling(.99*$times.Count)-1]
    foreach($rate in 1,4,12){
        Assert-HavenResult ([Math]::Abs($rateTimes[$rate]-200000) -lt 1000) "$scene 倍速 $rate"
        $fps=1000*$rates[$rate]/$rateTimes[$rate]
        "  $rate 倍速 $([Math]::Round($fps,2)) FPS，$($rates[$rate]) 帧。"
    }
    "  平均 $([Math]::Round(1000*$times.Count/$elapsed,2)) FPS，P99 $p99 毫秒，最长 $($times[-1]) 毫秒，超过 33 毫秒共 $slow 帧。"
    "$scene  帧数 $($times.Count)，实测 $elapsed 毫秒，缩放 $steps 次，暂停 $($pauses.Count) 次，P95 为 $p95 毫秒，最慢暂停 $($pauses[-1]) 毫秒。"
}
'CONFIRM_HAVEN_OK'
