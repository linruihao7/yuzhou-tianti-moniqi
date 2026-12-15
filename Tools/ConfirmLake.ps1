#requires -Version 7
# Read-only consistency and timing checks on the archived S070 release.
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$project=Split-Path $PSScriptRoot
$report="$project\Reports\湖岸版"
function Assert-LakeResult([bool]$ok,[string]$what){if(!$ok){throw "湖岸版验证异常　$what"}}
$zip=(Get-FileHash -LiteralPath "$project\Builds\白湾寒潮-湖岸版-win64.zip").Hash
Assert-LakeResult (Get-Content -LiteralPath "$report-SHA256.txt" -Raw).StartsWith($zip) 'S6.0 发行指纹'
$archive=[IO.Compression.ZipFile]::OpenRead("$project\Builds\白湾寒潮-湖岸版-win64.zip")
try {
    $checked=0
    foreach($entry in $archive.Entries){
        if(!$entry.Name){continue}
        $local=Join-Path "$project\Builds" $entry.FullName
        $stream=$entry.Open()
        try{$expected=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}
        finally{$stream.Dispose()}
        Assert-LakeResult ((Get-FileHash -LiteralPath $local).Hash -ceq $expected) $entry.FullName
        $checked++
    }
    "解压版与 ZIP 逐文件比对通过，共 $checked 项。"
} finally {$archive.Dispose()}
foreach($file in 'SHA256.txt','太空巡查\实机记录.txt','气象卫星\实机记录.txt','旧档与交互.txt',
          'QA04-QA06.txt','重启画面.txt','湖岸性能\实机记录.txt','站务巡查\实机记录.txt','工业巡查\实机记录.txt','冰原巡查\实机记录.txt','湖岸巡查\实机记录.txt','三星六文明-600s.txt','远汐双文明-600s.txt','4K高刷-600s.txt','复测步骤.txt'){
    Assert-LakeResult (Get-Content -LiteralPath "$report-$file" -Raw).Contains($zip) $file
}
$steps=Get-Content -LiteralPath "$report-复测步骤.txt" -Raw
foreach($job in 'Haven','Lake','Speed','Forge','Ice','Station','Load','Migration','Archive','Boot','Survey','Weather','Surface','Expanded','UHD'){
    Assert-LakeResult ($steps.Contains(" OK $job") -and !$steps.Contains(" FAILED $job")) $job
}
Assert-LakeResult ($steps.Contains('LAKE_SUITE_OK')) '独立包复测'
$core=Get-ChildItem -LiteralPath "$project\Builds\白湾寒潮-湖岸版" -Filter 'Cosmos.Core.dll' -Recurse -File | Get-FileHash
$bound=Get-Content -LiteralPath "$report-发行核账\报告.txt" -Raw
Assert-LakeResult ($bound.Contains("ZIP $zip") -and $bound.Contains("LAKE_CROSSCHECK_OK core=$($core.Hash) tables=16")) '测试内核与发行内核'
Assert-LakeResult (Get-Content -LiteralPath "$report-模拟基准.md" -Raw).Contains('通过 160/160 组，失败 0 组') '规则回归'
$old=Get-Content -LiteralPath "$report-旧档与交互.txt" -Raw
Assert-LakeResult (([regex]::Matches($old,'(?m)^BRANCH .*source_sha256=[A-F0-9]{64} replay=[A-F0-9]{64} original=[A-F0-9]{64}')).Count -eq 183 -and $old.Contains('REVISION_ARCHIVE_OK version=0.15.0 rules=S6.0 format=20 stories=8') -and $old.Contains('retainedHaven=33 upgradedHaven=2 duplicates=0')) '旧版分支'
$qa=Get-Content -LiteralPath "$report-QA04-QA06.txt" -Raw
Assert-LakeResult ($qa.Contains('QA04_OK original=unchanged backup=unchanged') -and $qa -match 'QA06_OK left=(\d+) right=(\d+) delta=\d+ catalog_ms=([\d.]+) load_ms=([\d.]+) pair_ms=([\d.]+)') '隔离档恢复和读取'
Assert-LakeResult ([int]$Matches[1] -ge 100000 -and [int]$Matches[2] -ge 100000 -and [double]$Matches[3] -gt 0 -and [double]$Matches[4] -le 5000 -and [double]$Matches[5] -le 10000) '大历史读取'
$boot=Get-Content -LiteralPath "$report-重启画面.txt" -Raw
Assert-LakeResult ($boot.Contains('DISPLAY_BOOT_OK cases=13 preserved=True') -and ([regex]::Matches($boot,'DISPLAY_LAND_OK')).Count -eq 13) '重启与首次降落'
$film="$report-湖岸巡查\冰原上出现的第一片湖.mp4"
$movie=(Get-FileHash -LiteralPath $film).Hash
$shots=Get-Content -LiteralPath "$report-湖岸巡查\实机记录.txt" -Raw
Assert-LakeResult ($shots.Contains("MP4 $movie") -and $shots.Contains('LAKE_CENTURY_OK cameras=100') -and ([regex]::Matches($shots,'fonts=100,125 slot=newPort mouse=True generations=3 sides=3')).Count -eq 3) '影片、交互与相机切换'
if(Get-Command ffprobe.exe -ErrorAction SilentlyContinue){
    $media=(& ffprobe.exe -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,nb_frames,duration -of json $film | ConvertFrom-Json).streams[0]
    Assert-LakeResult ($media.width -eq 1280 -and $media.height -eq 720 -and $media.r_frame_rate -eq '24/1' -and [int]$media.nb_frames -eq 960 -and [double]$media.duration -eq 40) '影片尺寸和时长'
}
Assert-LakeResult ($shots.Contains('LAKE_FILM_OK frames=960') -and $shots.Contains('LAKE_GEOMETRY azimuth=8 poles=2') -and $shots.Contains('hidden=0 lodSteps=8') -and ([regex]::Matches($shots,'(?m)^LAKE_MAP t=')).Count -eq 3) '可见性和点选'
$archiveRoot="$report-发行核账\历史复核"
$records="$report-发行核账\地区台账"
foreach($table in '湖岸落盘','十万历史'){
    $rows=Import-Csv -LiteralPath "$archiveRoot\$table.csv"
    if($table -eq '湖岸落盘'){$sub='样档';$n=37}else{$sub=$table;$n=2}
    Assert-LakeResult ($rows.Count -eq $n) "$table 数量"
    foreach($row in $rows){
        Assert-LakeResult ((Get-FileHash -LiteralPath "$archiveRoot\$sub\$($row.文件)").Hash -ceq $row.SHA256) $row.文件
    }
}
$pressure=Get-Content -LiteralPath "$archiveRoot\压力实测.txt" -Raw
Assert-LakeResult ($pressure -match 'commands=100000 load_ms=([0-9.]+) pair_ms=([0-9.]+).*within_budget=True' -and [double]$Matches[1] -le 5000 -and [double]$Matches[2] -le 10000) '湖岸十万历史'
$years=Import-Csv -LiteralPath "$archiveRoot\逐年重演.csv"
$lines=Import-Csv -LiteralPath "$records\三线百年.csv"
Assert-LakeResult ($years.Count -eq 300 -and $lines.Count -eq 300) '三条百年历史'
$index=@{}
foreach($y in $years){
    $name=if($y.路线 -eq '工程'){'维持'}else{$y.路线}
    $index["$name-$($y.工程年)"]=$y
    Assert-LakeResult ($y.逐日 -ceq $y.快进 -and $y.逐日 -ceq $y.落盘续跑) "复演 $name $($y.工程年)"
}
foreach($line in $lines){
    $key="$($line.历史)-$($line.工程年)"
    $y=$index[$key]
    Assert-LakeResult ($line.岸线 -eq $y.岸线 -and $line.水量 -eq $y.水量 -and $line.人口 -eq $y.人口 -and $line.世界秒 -eq $y.世界秒) "分次导出复核 $key"
}
$nat=Import-Csv -LiteralPath "$archiveRoot\自然开局.csv"
$cross=Import-Csv -LiteralPath "$records\交叉干预.csv"
Assert-LakeResult ($nat.Count -eq 12 -and $cross.Count -eq 5) '自然及干预试验'
foreach($row in ($nat+$cross)){Assert-LakeResult ($row.摘要 -ceq $row.重演摘要) '摘要异常'}
$stars=Import-Csv -LiteralPath "$records\三恒星自然发展.csv"
Assert-LakeResult (($stars|Group-Object 恒星).Count -eq 3 -and $stars.Count -ge 500) '三恒星'
foreach($row in $stars){Assert-LakeResult ($row.年度摘要 -ceq $row.重演摘要 -and $row.终点摘要 -ceq $row.终点重演) '三星复演'}
$energy=Import-Csv -LiteralPath "$records\分区环境.csv"
Assert-LakeResult ($energy.Count -eq 600) '两区年表'
foreach($r in $energy){
    Assert-LakeResult (([long]$r.恒星输入-[long]$r.遮光+[long]$r.调入-[long]$r.调出含损耗) -eq [long]$r.收到光量) '地区能量'
}
foreach($r in Import-Csv -LiteralPath "$records\供电.csv"){
    Assert-LakeResult ([long]$r.发电 -eq [long]$r.用电+[long]$r.弃电) '配电'
}
foreach($r in Import-Csv -LiteralPath "$records\航次.csv"){
    Assert-LakeResult ([int]$r.数量 -eq [int]$r.损耗+[int]$r.在途+[int]$r.签收) '运输'
}
$camera=Import-Csv -LiteralPath "$report-湖岸巡查\1280x720\百次切镜.csv"
Assert-LakeResult ($camera.Count -eq 100) '百次切镜'
foreach($r in $camera){
    Assert-LakeResult ($r.显示摘要 -ceq $r.独立摘要 -and $r.显示摘要 -ceq $index["维持-$($r.工程年)"].逐日) '切镜与逐日'
}
foreach($size in '1280x720','1920x1080','3840x2160'){
    $dir="$report-湖岸巡查\$size"
    foreach($picture in '00-入口','01-原貌','07-暗段','08-镜面','10-落区','16-磁暴','19-旧址','20-新港','22-十年','23-飞临','24-轨道','28-断能','29-退化','31-三代','32-点击','34-读档','100年-持续工程'){
        $png=[IO.File]::ReadAllBytes("$dir\$picture.png")
        $w=[System.Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($png,16))
        $height=[System.Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($png,20))
        Assert-LakeResult ("${w}x$height" -eq $size) "$size $picture"
    }
}
"37 处落盘和 2 个十万历史，183 旧档，三线 300 个年度，600 条地区光照，三星 $($stars.Count) 条，5 次交叉干预对照，三种分辨率。"

$performance=Get-Content "$report-湖岸性能\实机记录.txt" -Raw
foreach($mode in '行星镜','新港湖岸'){
    $frames=[double[]]([IO.File]::ReadAllLines("$report-湖岸性能\3840x2160\$mode.csv") | Select-Object -Skip 1)
    [array]::Sort($frames)
    $sum=($frames | Measure-Object -Sum).Sum
    $speed=1000*$frames.Length/$sum
    $q=$frames[[int][Math]::Floor(.95*$frames.Length)]
    $q99=$frames[[int][Math]::Floor(.99*$frames.Length)]
    $slow=@($frames|Where-Object {$_ -gt 33}).Count
    Assert-LakeResult ($sum -ge 30000 -and $frames[0] -gt 0 -and $q -le 16.7 -and $speed -ge 120) "4K $mode 绘制"
    Assert-LakeResult ($performance -match "LAKE_FPS scene=$mode samples=$($frames.Length) .*p95=$($q.ToString('F3')) p99=$($q99.ToString('F3')) max=$($frames[-1].ToString('F3')) slow=$slow .*replay=True") "$mode 日志和帧表"
    "$mode  $($frames.Length) 帧，累计 $([Math]::Round($sum,3)) 毫秒，平均 $([Math]::Round($speed,2)) 帧，P95 $q 毫秒，P99 $q99 毫秒，最长 $($frames[-1]) 毫秒，超过 33 毫秒共 $slow 帧。"
}
$benchmarks="$report-实机\$($zip.Substring(0,10))\Speed"
$counts=@{space=2;haven=2;station=1;forge=2}
foreach($screen in $counts.Keys){
    $out=Get-Content -LiteralPath "$benchmarks\$screen\验证.txt"
    $values=@($out | Where-Object {$_ -match '^(SPACE_PERF|HAVEN_FPS|STATION_FPS|FORGE_FPS) '})
    Assert-LakeResult ($values.Count -eq $counts[$screen] -and ($out -contains "SHA256 $zip") -and ($out -contains 'VISTA_FRAMES_OK')) "$screen 版本"
    foreach($value in $values){
        Assert-LakeResult ($value -match 'fps=([\d.]+) p95=([\d.]+)' -and [double]$Matches[1] -ge 120 -and [double]$Matches[2] -le 16.7) "4K $screen"
    }
}
$memory=Import-Csv -LiteralPath "$report-进程内存.csv"
Assert-LakeResult (@($memory | Where-Object 发行指纹 -cne $zip).Count -eq 0) '内存记录版本'
foreach($scene in '远汐双文明-600s','三星六文明-600s','4K高刷-600s'){
    $uhd=$scene -eq '4K高刷-600s'
    $key=if($uhd){'UHD'}elseif($scene -eq '三星六文明-600s'){'Expanded'}else{'Surface'}
    $samples=@($memory|Where-Object 场景 -eq $key)
    Assert-LakeResult ($samples.Count -gt 0 -and [int]$samples[-1].启动后秒 -gt 590) "$key 进程记录"
    "$key  $($samples.Count) 条进程记录，截至启动后 $($samples[-1].启动后秒) 秒，系统记录的工作集峰值 $([Math]::Round([long]$samples[-1].自启动工作集峰值字节/1MB,1)) MiB。"
    $text=Get-Content -LiteralPath "$report-$scene.txt" -Raw
    Assert-LakeResult ($text.Contains('PACE_OK ') -and $text.Contains('replay_equal=True')) "$scene 重演"
    if($key -eq 'Expanded'){Assert-LakeResult ($text.Contains('PACE_EXPANDED stars=3 districts=108')) '三恒星六文明扩容'}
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
    Assert-LakeResult ($elapsed -ge 600000 -and $steps -ge 2399 -and $pauses.Count -ge 60 -and $pauses[-1] -lt 200 -and $p95 -le 33) "$scene 操作与延时"
    Assert-LakeResult ($text.Contains("frames=$($times.Count) zoom=$steps pauses=$($pauses.Count)")) "$scene 帧表与实机"
    if($uhd){
        Assert-LakeResult ($p95 -le 16.7 -and 1000*$times.Count/$elapsed -ge 120) '4K 常规性能目标'
    }
    if($uhd){
        Assert-LakeResult ($text.Contains('UHD_SETTINGS_OK pixels=(3840, 2160) native=(3840, 2160)') -and $text.Contains('UHD_CHECK_OK full=(3840, 2160) restored=(1280, 720) unchanged=True')) '4K 呈现和切窗'
        foreach($view in 'planet','system','docking','lights','signals'){Assert-LakeResult ($text.Contains("UHD_ORBIT mode=$view ")) $view}
    }
    $p99=$times[[int][Math]::Ceiling(.99*$times.Count)-1]
    foreach($rate in 1,4,12){
        Assert-LakeResult ([Math]::Abs($rateTimes[$rate]-200000) -lt 1000) "$scene 倍速 $rate"
        $fps=1000*$rates[$rate]/$rateTimes[$rate]
        "  $rate 倍速 $([Math]::Round($fps,2)) FPS，$($rates[$rate]) 帧。"
    }
    "  平均 $([Math]::Round(1000*$times.Count/$elapsed,2)) FPS，P99 $p99 毫秒，最长 $($times[-1]) 毫秒，超过 33 毫秒共 $slow 帧。"
    "$scene  帧数 $($times.Count)，实测 $elapsed 毫秒，缩放 $steps 次，暂停 $($pauses.Count) 次，P95 为 $p95 毫秒，最慢暂停 $($pauses[-1]) 毫秒。"
}
'CONFIRM_LAKE_OK'
