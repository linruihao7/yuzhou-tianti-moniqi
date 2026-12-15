#requires -Version 7
# Read-only consistency and timing checks on the archived S084 release.
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$project=Split-Path $PSScriptRoot
$report="$project\Reports\重光版"
function Assert-EmberResult([bool]$ok,[string]$what){if(!$ok){throw "重光版验证异常　$what"}}
$zip=(Get-FileHash -LiteralPath "$project\Builds\白湾寒潮-重光版-win64.zip").Hash
Assert-EmberResult (Get-Content -LiteralPath "$report-SHA256.txt" -Raw).StartsWith($zip) 'S7.0 发行指纹'
$archive=[IO.Compression.ZipFile]::OpenRead("$project\Builds\白湾寒潮-重光版-win64.zip")
try {
    $checked=0
    foreach($entry in $archive.Entries){
        if(!$entry.Name){continue}
        $local=Join-Path "$project\Builds" $entry.FullName
        $stream=$entry.Open()
        try{$expected=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}
        finally{$stream.Dispose()}
        Assert-EmberResult ((Get-FileHash -LiteralPath $local).Hash -ceq $expected) $entry.FullName
        $checked++
    }
    "解压版与 ZIP 逐文件比对通过，共 $checked 项。"
} finally {$archive.Dispose()}
foreach($file in 'SHA256.txt','太空巡查\实机记录.txt','气象卫星\实机记录.txt','旧档与交互.txt',
          'QA04-QA06.txt','重启画面.txt','湖岸性能\实机记录.txt','重光性能\实机记录.txt','轨道持续\实机记录.txt','万台压力\实机记录.txt','湖岸巡查\实机记录.txt','站务巡查\实机记录.txt','工业巡查\实机记录.txt','冰原巡查\实机记录.txt','重光巡查\实机记录.txt','三星六文明-600s.txt','远汐双文明-600s.txt','4K高刷-600s.txt','复测步骤.txt'){
    Assert-EmberResult (Get-Content -LiteralPath "$report-$file" -Raw).Contains($zip) $file
}
$steps=Get-Content -LiteralPath "$report-复测步骤.txt" -Raw
foreach($job in 'Ember','Stress','OrbitLong','Haven','Lake','Mirror','Speed','Forge','Ice','Station','Load','Migration','Archive','Boot','Survey','Weather','Surface','Expanded','UHD'){
    Assert-EmberResult ($steps.Contains(" OK $job") -and !$steps.Contains(" FAILED $job")) $job
}
Assert-EmberResult ($steps.Contains('EMBER_SUITE_OK')) '独立包复测'
$core=Get-ChildItem -LiteralPath "$project\Builds\白湾寒潮-重光版" -Filter 'Cosmos.Core.dll' -Recurse -File | Get-FileHash
$bound=Get-Content -LiteralPath "$report-发行核账\报告.txt" -Raw
Assert-EmberResult ($bound.Contains("ZIP $zip") -and $bound.Contains("EMBER_CROSSCHECK_OK core=$($core.Hash) tables=23")) '测试内核与发行内核'
Assert-EmberResult (Get-Content -LiteralPath "$report-模拟基准.md" -Raw).Contains('通过 162/162 组，失败 0 组') '规则回归'
$old=Get-Content -LiteralPath "$report-旧档与交互.txt" -Raw
Assert-EmberResult (([regex]::Matches($old,'(?m)^BRANCH .*source_sha256=[A-F0-9]{64} replay=[A-F0-9]{64} original=[A-F0-9]{64}')).Count -eq 220 -and $old.Contains('REVISION_ARCHIVE_OK version=0.16.0 rules=S7.0 format=21 stories=8') -and $old.Contains('retainedHaven=33 upgradedHaven=2 retainedLake=33 upgradedLake=4 duplicates=0')) '旧版分支'
$qa=Get-Content -LiteralPath "$report-QA04-QA06.txt" -Raw
Assert-EmberResult ($qa.Contains('QA04_OK original=unchanged backup=unchanged') -and $qa -match 'QA06_OK left=(\d+) right=(\d+) delta=\d+ catalog_ms=([\d.]+) load_ms=([\d.]+) pair_ms=([\d.]+)') '隔离档恢复和读取'
Assert-EmberResult ([int]$Matches[1] -ge 100000 -and [int]$Matches[2] -ge 100000 -and [double]$Matches[3] -gt 0 -and [double]$Matches[4] -le 5000 -and [double]$Matches[5] -le 10000) '大历史读取'
$boot=Get-Content -LiteralPath "$report-重启画面.txt" -Raw
Assert-EmberResult ($boot.Contains('DISPLAY_BOOT_OK cases=13 preserved=True') -and ([regex]::Matches($boot,'DISPLAY_LAND_OK')).Count -eq 13) '重启与首次降落'
$film="$report-重光巡查\熄灭后又亮起的码头.mp4"
$movie=(Get-FileHash -LiteralPath $film).Hash
$shots=Get-Content -LiteralPath "$report-重光巡查\实机记录.txt" -Raw
Assert-EmberResult ($shots.Contains("MP4 $movie") -and $shots.Contains('EMBER_CENTURY_OK cameras=100') -and ([regex]::Matches($shots,'fonts=100,125 slot=ark mouse=True scales=5 sides=5')).Count -eq 3) '影片、交互与相机切换'
if(Get-Command ffprobe.exe -ErrorAction SilentlyContinue){
    $media=(& ffprobe.exe -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,nb_frames,duration -of json $film | ConvertFrom-Json).streams[0]
    Assert-EmberResult ($media.width -eq 1280 -and $media.height -eq 720 -and $media.r_frame_rate -eq '24/1' -and [int]$media.nb_frames -eq 1440 -and [double]$media.duration -eq 60) '影片尺寸和时长'
}
Assert-EmberResult ($shots.Contains('EMBER_FILM_OK frames=1440') -and $shots.Contains('EMBER_GEOMETRY azimuth=8 poles=2') -and $shots.Contains('hidden=0 lodSteps=8') -and ([regex]::Matches($shots,'(?m)^EMBER_ZOOM changes=')).Count -eq 3) '可见性和点选'
$archiveRoot="$report-发行核账\历史复核"
$records="$report-发行核账\恒星台账"
foreach($table in '重光落盘','十万历史'){
    $rows=Import-Csv -LiteralPath "$archiveRoot\$table.csv"
    if($table -eq '重光落盘'){$sub='样档';$n=34}else{$sub=$table;$n=2}
    Assert-EmberResult ($rows.Count -eq $n) "$table 数量"
    foreach($row in $rows){
        Assert-EmberResult ((Get-FileHash -LiteralPath "$archiveRoot\$sub\$($row.文件)").Hash -ceq $row.SHA256) $row.文件
    }
}
$pressure=Get-Content -LiteralPath "$archiveRoot\压力实测.txt" -Raw
Assert-EmberResult ($pressure -match 'commands=100000 load_ms=([0-9.]+) pair_ms=([0-9.]+).*within_budget=True' -and [double]$Matches[1] -le 5000 -and [double]$Matches[2] -le 10000) '重光十万历史'
$years=Import-Csv -LiteralPath "$archiveRoot\逐年重演.csv"
$index=@{}
Assert-EmberResult ($years.Count -eq 300) '三线百年'
foreach($y in $years){
    $index["$($y.路线)-$($y.工程年)"]=$y.逐日
    Assert-EmberResult ($y.逐日 -ceq $y.快进 -and $y.逐日 -ceq $y.落盘续跑) "复演 $($y.路线) $($y.工程年)"
}
$nat=Import-Csv -LiteralPath "$archiveRoot\自然开局.csv"
Assert-EmberResult ($nat.Count -eq 12) '自然开局'
foreach($row in $nat){Assert-EmberResult ($row.摘要 -ceq $row.重演摘要) '自然开局摘要'}
$mill=Import-Csv -LiteralPath "$archiveRoot\千年边界.csv"
Assert-EmberResult ($mill.Count -eq 1000 -and [long]$mill[-1].修复 -gt 0) '千年边界'
foreach($row in $mill){Assert-EmberResult ($row.快进 -ceq $row.按事件推进) '长期重演摘要'}
$stars=Import-Csv -LiteralPath "$records\跨恒星对照.csv"
Assert-EmberResult ($stars.Count -eq 35) '跨星重演'
foreach($pair in ($stars|Group-Object 总系数,工程年)){
    $k=[int]$pair.Group[0].总系数
    Assert-EmberResult ($pair.Count -eq $k -and ($pair.Group|Measure-Object 地区 -Sum).Sum -eq 36*$k -and ($pair.Group|Measure-Object 文明 -Sum).Sum -eq 2*$k) $pair.Name
}
$observation=Import-Csv -LiteralPath "$records\观测与逐日.csv"
Assert-EmberResult ($observation.Count -eq 400) '交互式查询对照'
foreach($r in $observation){
    Assert-EmberResult ($r.快进 -ceq $r.查图年结 -and $r.快进 -ceq $r.逐日) "观测影响历史 $($r.开局) $($r.世界年)"
}
$energy=Import-Csv -LiteralPath "$records\恒星收支.csv"
foreach($r in $energy){
    Assert-EmberResult (([long]$r.截获+[long]$r.期初) -eq ([long]$r.转换损耗+[long]$r.外送+[long]$r.期末+[long]$r.弃电) -and
        [long]$r.在途到达 -eq ([long]$r.终端+[long]$r.线路损耗+[long]$r.拒收) -and
        [long]$r.总废热 -eq ([long]$r.转换损耗+[long]$r.线路损耗+[long]$r.弃电+[long]$r.拒收)) "能量 $($r.分支) $($r.时刻)"
}
foreach($r in Import-Csv -LiteralPath "$records\总账.csv"){
    Assert-EmberResult ([int]$r.材料输入 -eq [int]$r.材料去向 -and [int]$r.食物输入 -eq [int]$r.食物去向 -and
        [int]$r.拨入人口+[int]$r.出生-[int]$r.死亡 -eq [int]$r.母港人口+[int]$r.在途人口+[int]$r.殖地人口+[int]$r.返乡人口) "总账 $($r.分支)"
}
$camera=Import-Csv -LiteralPath "$report-重光巡查\1280x720\百次切镜.csv"
Assert-EmberResult ($camera.Count -eq 100) '百次切镜'
foreach($r in $camera){
    # World.Digest() includes the active partial year. The sealed annual
    # digest is compared separately between daily, jumped and loaded worlds.
    Assert-EmberResult ($r.显示摘要 -ceq $r.独立摘要) "观察 $($r.立项年)"
}
foreach($size in '1280x720','1920x1080','3840x2160'){
    $dir="$report-重光巡查\$size"
    foreach($picture in '00-入口','01-初见','04-Lock','04-Unload','04-Return','05-并网','10-航线','11-戴森群','14-单板','15-镜间','18-码头','19-方舟','22-日照','22-入影','24-远方城市','25-失联','27-重联','29-熄灯','31-勘查','32-重光','33-溯源','34-矿山','37-大字7','38-续航'){
        $png=[IO.File]::ReadAllBytes("$dir\$picture.png")
        $w=[System.Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($png,16))
        $height=[System.Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($png,20))
        Assert-EmberResult ("${w}x$height" -eq $size) "$size $picture"
    }
}
$assets=Import-Csv "$report-重光巡查\1280x720\实体巡查.csv"
Assert-EmberResult ($assets.Count -eq 13) '实体清单'
foreach($a in $assets){
    foreach($i in 0..12){
        Assert-EmberResult (Test-Path "$report-重光巡查\1280x720\结构-$($a.类型)-$($i.ToString('00')).png") "结构 $($a.类型) $i"
    }
}
"34 处落盘和 2 个十万历史，220 旧档，300 个年界及千年复算，$($energy.Count) 条能量收支，$($stars.Count) 条多星摘要，三档画面。"
$stress=Import-Csv "$records\压力预设.csv"
$units=Import-Csv "$report-万台压力\3840x2160\单元核对.csv"
Assert-EmberResult ($stress.Count -eq 4 -and $units.Count -eq 11101) '压力轨位总数'
foreach($t in $stress){
    $set=@($units|Where-Object 轨位数 -eq $t.独立单元)
    $lit=@($set|Where-Object 在线 -eq 'True')
    $gaps=@($set|Where-Object 实际可见几何 -eq 'False')
    Assert-EmberResult ($set.Count -eq [int]$t.独立单元 -and $gaps.Count -eq [int]$t.空段 -and $lit.Count -eq [int]$t.正常 -and
        $set.Count-$gaps.Count-$lit.Count -eq [int]$t.已失效未移除) '压力可见实体'
}
foreach($kind in '湖岸性能','重光性能','万台压力','轨道持续'){
    $performance=Get-Content "$report-$kind\实机记录.txt" -Raw
    $matchesList=[regex]::Matches($performance,'(?m)^(?:LAKE|EMBER)_FPS scene=(\S+) samples=(\d+) .*')
    $expect=@{'湖岸性能'=2;'重光性能'=3;'万台压力'=4;'轨道持续'=1}
    Assert-EmberResult ($matchesList.Count -eq $expect[$kind]) "$kind 场景数"
    foreach($case in $matchesList){
        $mode=$case.Groups[1].Value
        $log=$case.Value
        $frames=[double[]]([IO.File]::ReadAllLines("$report-$kind\3840x2160\$mode.csv") | Select-Object -Skip 1)
        [array]::Sort($frames)
        $sum=($frames | Measure-Object -Sum).Sum
        $speed=1000*$frames.Length/$sum
        $q=$frames[[int][Math]::Floor(.95*$frames.Length)]
        $q99=$frames[[int][Math]::Floor(.99*$frames.Length)]
        $slow=@($frames|Where-Object {$_ -gt 33}).Count
        $duration=if($kind -eq '轨道持续'){600000}elseif($kind -eq '万台压力'){10000}else{30000}
        Assert-EmberResult ($sum -ge $duration-1 -and $frames[0] -gt 0 -and $frames.Length -eq [int]$case.Groups[2].Value) "4K $mode 绘制"
        Assert-EmberResult ($log -match "p95=$($q.ToString('F3')) p99=$($q99.ToString('F3')) max=$($frames[-1].ToString('F3')) slow=$slow .*replay=True" -and ($kind -eq '湖岸性能' -or $log.Contains('native=3840x2160'))) "$mode 日志和帧表"
        $target=if($kind -eq '万台压力'){$speed -ge 60}else{$q -le 16.7 -and $speed -ge 120}
        "$kind $mode  $($frames.Length) 帧，累计 $([Math]::Round($sum,3)) 毫秒，平均 $([Math]::Round($speed,2)) 帧，P95 $q 毫秒，P99 $q99 毫秒，最长 $($frames[-1]) 毫秒，超过 33 毫秒共 $slow 帧。达到建议目标 $target"
    }
}
$benchmarks="$report-实机\$($zip.Substring(0,10))\Speed"
$counts=@{space=2;haven=2;station=1;forge=2}
foreach($screen in $counts.Keys){
    $out=Get-Content -LiteralPath "$benchmarks\$screen\验证.txt"
    $values=@($out | Where-Object {$_ -match '^(SPACE_PERF|HAVEN_FPS|STATION_FPS|FORGE_FPS) '})
    Assert-EmberResult ($values.Count -eq $counts[$screen] -and ($out -contains "SHA256 $zip") -and ($out -contains 'VISTA_FRAMES_OK')) "$screen 版本"
    foreach($value in $values){
        Assert-EmberResult ($value -match 'fps=([\d.]+) p95=([\d.]+)' -and [double]$Matches[1] -ge 120 -and [double]$Matches[2] -le 16.7) "4K $screen"
    }
}
$memory=Import-Csv -LiteralPath "$report-进程内存.csv"
Assert-EmberResult (@($memory | Where-Object 发行指纹 -cne $zip).Count -eq 0) '内存记录版本'
foreach($scene in '远汐双文明-600s','三星六文明-600s','4K高刷-600s'){
    $uhd=$scene -eq '4K高刷-600s'
    $key=if($uhd){'UHD'}elseif($scene -eq '三星六文明-600s'){'Expanded'}else{'Surface'}
    $samples=@($memory|Where-Object 场景 -eq $key)
    Assert-EmberResult ($samples.Count -gt 0 -and [int]$samples[-1].启动后秒 -gt 590) "$key 进程记录"
    "$key  $($samples.Count) 条进程记录，截至启动后 $($samples[-1].启动后秒) 秒，系统记录的工作集峰值 $([Math]::Round([long]$samples[-1].自启动工作集峰值字节/1MB,1)) MiB。"
    $text=Get-Content -LiteralPath "$report-$scene.txt" -Raw
    Assert-EmberResult ($text.Contains('PACE_OK ') -and $text.Contains('replay_equal=True')) "$scene 重演"
    if($key -eq 'Expanded'){Assert-EmberResult ($text.Contains('PACE_EXPANDED stars=3 districts=108')) '三恒星六文明扩容'}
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
    Assert-EmberResult ($elapsed -ge 600000 -and $steps -ge 2399 -and $pauses.Count -ge 60 -and $pauses[-1] -lt 200 -and $p95 -le 33) "$scene 操作与延时"
    Assert-EmberResult ($text.Contains("frames=$($times.Count) zoom=$steps pauses=$($pauses.Count)")) "$scene 帧表与实机"
    if($uhd){
        Assert-EmberResult ($p95 -le 16.7 -and 1000*$times.Count/$elapsed -ge 120) '4K 常规性能目标'
    }
    if($uhd){
        Assert-EmberResult ($text.Contains('UHD_SETTINGS_OK pixels=(3840, 2160) native=(3840, 2160)') -and $text.Contains('UHD_CHECK_OK full=(3840, 2160) restored=(1280, 720) unchanged=True')) '4K 呈现和切窗'
        foreach($view in 'planet','system','docking','lights','signals'){Assert-EmberResult ($text.Contains("UHD_ORBIT mode=$view ")) $view}
    }
    $p99=$times[[int][Math]::Ceiling(.99*$times.Count)-1]
    foreach($rate in 1,4,12){
        Assert-EmberResult ([Math]::Abs($rateTimes[$rate]-200000) -lt 1000) "$scene 倍速 $rate"
        $fps=1000*$rates[$rate]/$rateTimes[$rate]
        "  $rate 倍速 $([Math]::Round($fps,2)) FPS，$($rates[$rate]) 帧。"
    }
    "  平均 $([Math]::Round(1000*$times.Count/$elapsed,2)) FPS，P99 $p99 毫秒，最长 $($times[-1]) 毫秒，超过 33 毫秒共 $slow 帧。"
    "$scene  帧数 $($times.Count)，实测 $elapsed 毫秒，缩放 $steps 次，暂停 $($pauses.Count) 次，P95 为 $p95 毫秒，最慢暂停 $($pauses[-1]) 毫秒。"
}
'CONFIRM_EMBER_OK'
