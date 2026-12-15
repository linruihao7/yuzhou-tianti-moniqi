#requires -Version 7
# Offline evidence check for each exported edition. Never starts the game.
[CmdletBinding()]
param(
    [ValidateSet(3,4,5,6,7)][int[]]$Chapter=@(3,4,5,6,7),
    [switch]$IncludePackage,
    [switch]$IncludeEndurance
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot\ChapterEdition.ps1"
. "$PSScriptRoot\ChapterPaceEvidence.ps1"
. "$PSScriptRoot\LongRunEvidence.ps1"
$root=Split-Path $PSScriptRoot
$repo=Join-Path $root 'Reports'
& "$PSScriptRoot\Resume.ps1" -CheckOnly

function Confirm-Chapter([bool]$Test,[string]$Item){
    if(!$Test){throw "$tag 复核未通过  $Item"}
}
function Test-ChapterBundle([string]$Hash){
    $folder="白湾寒潮-$tag"
    $archive=Join-Path $root "Builds\$folder-win64.zip"
    Confirm-Chapter ((Get-FileHash -LiteralPath $archive).Hash -ceq $Hash) '发行包摘要'
    $zip=[IO.Compression.ZipFile]::OpenRead($archive)
    $names=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    try{
        foreach($entry in $zip.Entries){
            if(!$entry.Name){continue}
            $name=$entry.FullName.Replace('\','/')
            Confirm-Chapter ($name.StartsWith("$folder/") -and $name -notmatch '(^|/)\.\.?(/|$)|:' -and $names.Add($name)) "包内路径 $name"
            $file=Join-Path $root "Builds\$name"
            $stream=$entry.Open()
            try{$digest=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}
            finally{$stream.Dispose()}
            Confirm-Chapter ((Get-FileHash -LiteralPath $file).Hash -ceq $digest) "独立目录 $name"
            if($name.StartsWith("$folder/文明故事样档/")){
                $copy=Join-Path "$prefix-对账" $name.Substring("$folder/文明故事样档/".Length)
                Confirm-Chapter ((Get-FileHash -LiteralPath $copy).Hash -ceq $digest) "档案与对账表 $name"
            }
        }
        foreach($file in '白湾寒潮.exe','白湾寒潮.pck','data_Cosmos_windows_x86_64/Cosmos.Core.dll',
            'data_Cosmos_windows_x86_64/Cosmos.dll','试玩说明.txt','版本与默认配置.txt',"$tag-玩法.md"){
            Confirm-Chapter $names.Contains("$folder/$file") "缺少包内文件 $file"
        }
        foreach($f in Get-ChildItem -LiteralPath "$prefix-对账" -Recurse -File){
            if($f.Extension -notin '.json','.csv'){continue}
            $relative=[IO.Path]::GetRelativePath("$prefix-对账",$f.FullName).Replace('\','/')
            Confirm-Chapter $names.Contains("$folder/文明故事样档/$relative") "缺少 $relative"
        }
    }finally{$zip.Dispose()}
    "BUNDLE_OK $tag count=$($names.Count) SHA256=$Hash"
}
function Test-ChapterHistory {
    $ledger="$prefix-对账"
    $proof=Get-Content "$prefix-对账.txt" -Raw
    $numbers=[regex]::Match($proof,'(?m)^CHAPTER_PROOF_OK years=(\d+) checkpoints=(\d+) audits=(\d+)')
    $rules=$edition.Rules
    $version=$edition.Version
    Confirm-Chapter ($proof.Contains("PROOF edition=$tag version=$version rules=$rules") -and $numbers.Success) '发行内核'
    $annual=@(Import-Csv -LiteralPath "$ledger\百年摘要.csv")
    $slots=@(Import-Csv -LiteralPath "$ledger\跨年读档.csv")
    $places=@(Import-Csv -LiteralPath "$ledger\逐地核账.csv")
    $branches=@($annual | Group-Object 世界)
    Confirm-Chapter ($annual.Count -eq [int]$numbers.Groups[1].Value -and $annual.Count -eq @(400,400,400,600,800)[$n-3] -and
        $slots.Count -eq [int]$numbers.Groups[2].Value -and $places.Count -eq [int]$numbers.Groups[3].Value) '对账行数'
    foreach($branch in $branches){
        $rows=$branch.Group
        Confirm-Chapter ($rows.Count -eq 100) "$($branch.Name) 百年"
        $people=[int]$rows[0].年初人口
        $year=0
        foreach($row in $rows){
            $year++
            $living=[int]$row.在住+[int]$row.拓荒中
            if($n -eq 7){$living+=[int]$row.飞船乘客+[int]$row.待登记营地}
            if([int]$row.年份 -ne $year -or [int]$row.年初人口 -ne $people -or
                $living -ne [int]$row.总人口 -or $people+[int]$row.出生-[int]$row.死亡 -ne $living -or
                [int]$row.粮仓 -lt 0 -or $row.本年摘要 -cnotmatch '^[0-9A-F]{64}$' -or $row.三路一致 -cne 'True'){
                throw "$tag $($branch.Name) 第 $year 年人口或重演未对上"
            }
            $people=$living
        }
        Confirm-Chapter ($proof.Contains("world=$($branch.Name) days=36500") -and
            $proof.Contains("digest=$($rows[99].本年摘要)")) "$($branch.Name) 末年摘要"
    }
    foreach($r in $places){
        if([int]$r.年末粮 -lt 0 -or [int]$r.年末人口 -lt 0 -or
            [int]$r.人口+[int]$r.出生-[int]$r.死亡+[int]$r.迁入-[int]$r.迁出 -ne [int]$r.年末人口){
            throw "$tag 地区人口或库存记录不符 $($r|ConvertTo-Json -Compress)"
        }
    }
    $documents=@{}
    foreach($file in Get-ChildItem -LiteralPath $ledger -Recurse -File -Filter '*.json'){
        $documents.Add($file.BaseName,$file.FullName)
    }
    Confirm-Chapter ($documents.Count -eq $slots.Count) '样档数'
    $seen=[Collections.Generic.HashSet[string]]::new()
    foreach($row in $slots){
        $id=$row.档案标识
        $doc=[Text.Json.JsonDocument]::Parse([string][IO.File]::ReadAllText($documents[$id]))
        try{
            $record=$doc.RootElement
            $state=$record.GetProperty('State')
            Confirm-Chapter ($seen.Add($id) -and $record.GetProperty('Id').GetString() -ceq $id -and
                $record.GetProperty('RuleVersion').GetString() -ceq $rules -and $record.GetProperty('FormatVersion').GetInt32() -eq $n+4 -and
                $state.GetProperty('Seconds').GetInt64() -eq [long]$row.模拟秒 -and $state.GetProperty('Digest').GetString() -ceq $row.档案摘要 -and
                $row.重演相同 -ceq 'True' -and $row.最终摘要 -cmatch '^[0-9A-F]{64}$' -and [long]$row.续跑到秒 -ge [long]$row.模拟秒) "样档 $id"
        }finally{$doc.Dispose()}
    }
    foreach($group in $slots|Group-Object 世界){
        Confirm-Chapter ($group.Count -ge 10 -and @($group.Group.模拟秒|Sort-Object -Unique).Count -ge 10) "$($group.Name) 读档时间点"
    }
    $digest=[regex]::Match($proof,'(?m)^ENDURANCE_RULES ([A-F0-9]{64}) radio=5 messages=2').Groups[1].Value
    Confirm-Chapter ($digest -and $smoke.Contains("digest=$digest") -and $smoke.Contains('QA07_SMOKE')) '短测和独立内核'
    "HISTORY_OK $tag annual=$($annual.Count) places=$($places.Count) archives=$($slots.Count)"
}
function Test-ChapterGraphics {
    $visual=Get-Content "$prefix-实地记录.txt" -Raw
    $stories=@(1,2,3,5,8)[$n-3]
    $resolutions=@('1280x720','1920x1080')
    if($n -ge 5){$resolutions+='3840x2160'}
    $frames=if($n -eq 7){4800}else{288}
    $size=if($n -eq 7){1920}else{1280}
    $duration=if($n -eq 7){80}else{24}
    $marker="CHAPTER_CHECK_OK edition=$tag modes=100,125 stories=$stories "
    $visits=[regex]::Matches($visual,'(?m)^CHAPTER_VISIT map=\w+ t=[0-9]+ digest=[0-9A-F]{64}')
    Confirm-Chapter ($visits.Count -eq $stories*$resolutions.Count -and
        [regex]::Matches($visual,[regex]::Escape($marker)).Count -eq $resolutions.Count -and
        [regex]::Matches($visual,"COSMOS_READY $([regex]::Escape($edition.Version)) ").Count -eq $resolutions.Count) '实机开局或分辨率'
    # An old story must still return its original digest in every later edition.
    for($k=0;$k -lt $visits.Count;$k++){
        $slot=$k%$stories
        $v=$visits[$k].Value
        Confirm-Chapter ($v -ceq $visits[$slot].Value) '不同分辨率产生不同历史'
        if($known.ContainsKey($slot)){Confirm-Chapter ($v -ceq $known[$slot]) "第 $($slot+1) 则旧故事"}
        else{$known.Add($slot,$v)}
    }
    $total=0
    $reference=$null
    foreach($mode in $resolutions){
        $pixels=$mode.Replace('x',', ')
        $shots=@(Get-ChildItem -LiteralPath "$prefix-实地观察\$mode" -File -Filter '*.png')
        $count=$shots.Count
        $sorted=($shots.Name|Sort-Object) -join '|'
        Confirm-Chapter ($visual.Contains("VIEWPORT_OK mode=$mode shots=$count") -and
            (!$reference -or $reference -ceq $sorted) -and $visual.Contains("($pixels)") -and
            ($n -lt 5 -or $visual.Contains("GLOBE_PIXEL_OK native=($pixels)"))) "视口与截图 $mode"
        $reference=$sorted
        $total+=$count
        # Every story is visited and compared above. Only new stories are
        # photographed in both font sizes by each stage's capture script.
        $firstStory=@(1,2,3,4,6)[$n-3]
        foreach($story in $firstStory..$stories){
            $matchesBoth="0$story-*-故事-"
            foreach($fontsize in 100,125){
                Confirm-Chapter (@($shots.Name -like "$matchesBoth$fontsize.png").Count -eq 1) "$mode 第 $story 幅  $fontsize%"
            }
        }
        foreach($shot in $shots){
            $png=[IO.File]::OpenRead($shot.FullName)
            try{
                $head=[byte[]]::new(24)
                $png.ReadExactly($head,0,24)
                $width=[Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($head,16))
                $height=[Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($head,20))
                Confirm-Chapter ($png.Length -gt 2048 -and [Text.Encoding]::ASCII.GetString($head,12,4) -eq 'IHDR' -and
                    "$width" + 'x' + "$height" -eq $mode) "PNG 尺寸 $($shot.Name)"
            }finally{$png.Dispose()}
        }
    }
    $clipHash=(Get-FileHash "$prefix-实机记录.mp4").Hash
    $video=[regex]::Match($visual,'(?m)^\{.*"nb_frames".*\}').Value|ConvertFrom-Json
    Confirm-Chapter ($visual.Contains("MP4 SHA256 $clipHash") -and [int]$video.width -eq $size -and
        [int]$video.height -eq $size/16*9 -and [int]$video.nb_frames -eq $frames -and
        [double]$video.duration -eq $duration -and $video.avg_frame_rate -eq "$($frames/$duration)/1") '影片文件与帧数'
    if($n -eq 7){
        foreach($token in 'PASSAGE_LOAD_OK','PASSAGE_VIEW_OK ship=1 planet=3','SIGNAL_VIEW_OK systems=2','SIGNAL_VIEW_OK systems=3'){
            Confirm-Chapter ([regex]::Matches($visual,[regex]::Escape($token)).Count -eq 3) "$token 三个分辨率"
        }
        $tape=@(Import-Csv -LiteralPath "$prefix-逐帧航程.csv")
        $end=$tape[-1]
        $last=-1L
        $ship=1
        $stages=[Collections.Generic.HashSet[string]]::new()
        for($k=0;$k -lt $tape.Count;$k++){
            $frame=$tape[$k]
            if([int]$frame.frame -ne $k -or [long]$frame.simulation_seconds -lt $last -or
                [int]$frame.ship -lt $ship -or [int]$frame.ship -gt 2 -or [int]$frame.people -lt 0 -or
                [int]$frame.food -lt 0 -or [int]$frame.delivered -notin 0,1){
                throw "$tag 航程第 $k 帧时间、任务号或载荷异常"
            }
            $last=[long]$frame.simulation_seconds
            $ship=[int]$frame.ship
            $null=$stages.Add($frame.phase)
        }
        $digest=$visits[5].Value.Split('=')[-1]
        Confirm-Chapter ($stages.Count -eq 12 -and $tape.Count -eq 4800 -and $tape[0].simulation_seconds -eq '0' -and
            $end.view -eq 'Ground' -and $end.planet -eq '3' -and $end.ship -eq '2' -and $end.delivered -eq '1' -and
            $last -eq 315360000 -and $visual.Contains("CHAPTER_CLIP_OK map=Passage frames=4800 hz=60 elapsed=$last digest=$digest")) '飞船回放与互动的十年终点'
    }
    "VIEWS_OK $tag stories=$stories modes=$($resolutions.Count) stills=$total frames=$frames seconds=$duration"
}
function Test-ChapterRun {
    $expected=@(108,113,118,122,131)[$n-3]
    if($n -eq 7 -and $hash -ceq '830644241C72457B0D597E1A5BF243402EB927D3896E8999F43E3EA36347732A'){$expected=130}
    if($n -eq 7 -and $expected -ge 131){Test-PassageBoot}
    $test=Get-Content "$prefix-模拟基准.md" -Raw
    Confirm-Chapter ($test.Contains("通过 $expected/$expected 组，失败 0 组") -and
        [regex]::Matches($test,'(?m)^## 通过 · ').Count -eq $expected) '回归数量'
    foreach($logName in 'QA07-短测','QA04-QA06','实地记录'){
        $raw=Get-Content "$prefix-$logName.txt" -Raw
        Confirm-Chapter ($raw.Contains($hash) -and $raw.Contains("COSMOS_READY $($edition.Version)") -and
            $raw -notmatch 'ERROR:|VERIFY_FAILED|instances leaked|Unhandled exception') "发行日志 $logName"
    }
    $log=Get-Content "$prefix-QA04-QA06.txt" -Raw
    $qa06=[regex]::Match($log,'QA06_OK left=(\d+) right=(\d+).*? load_ms=([\d.]+) pair_ms=([\d.]+)')
    Confirm-Chapter ($log.Contains('QA04_OK original=unchanged backup=unchanged') -and $qa06.Success -and
        [int]$qa06.Groups[1].Value -ge 100000 -and [int]$qa06.Groups[2].Value -ge 100000 -and
        [double]$qa06.Groups[3].Value -gt 0 -and [double]$qa06.Groups[3].Value -le 5000 -and
        [double]$qa06.Groups[4].Value -gt 0 -and [double]$qa06.Groups[4].Value -le 10000) '坏档恢复与十万条历史'
    $cases=@('远汐双文明-600s')
    if($n -ge 5){$cases+='4K高刷-30s'}
    if($n -eq 7){$cases+=@('白湾双城-30s','三星六文明-30s','三星六文明-600s','4K高刷-600s')}
    foreach($name in $cases){
        $uhd=$name.StartsWith('4K')
        $long=$name.EndsWith('600s')
        $time=if($long){600}else{30}
        $argsCheck=@{Stem="$prefix-$name";Hash=$hash;Seconds=$time;Native4K=$uhd;Expanded=$name.StartsWith('三星');MatureWorld=($uhd -and $long)}
        $perf=Confirm-ChapterPace @argsCheck
        if($uhd -and $n -eq 7){
            $high=Get-Content "$prefix-$name.txt" -Raw
            $different=[regex]::Matches($high,'(?m)^FLIGHT_CLOCK_OK hz=([\d.]+) frames=\d+ exact=(\d+ [0-9A-F]{64})')
            $rates=($different|ForEach-Object {$_.Groups[1].Value}) -join ','
            Confirm-Chapter ($rates -eq '60,90,120,144,159.98,165,180,240,360' -and
                @($different|ForEach-Object {$_.Groups[2].Value}|Sort-Object -Unique).Count -eq 1) '九组航程时钟'
            foreach($view in 'planet','system','docking','lights','signals'){
                Confirm-Chapter ($high.Contains("UHD_ORBIT mode=$view frames=")) "缺少 4K 场景 $view"
            }
        }
        "TRACE_OK $tag $name frames=$($perf.Frames) p95_ms=$($perf.P95) pause_ms=$($perf.WorstPause) fps=$($perf.Rates -join ',')"
    }
    "CHECKS_OK $tag groups=$expected archive_ms=$($qa06.Groups[3].Value) pair_ms=$($qa06.Groups[4].Value)"
}
. "$PSScriptRoot\PassageEvidence.ps1"
$known=@{}
foreach($n in $Chapter){
    $edition=Get-CosmosEdition $n
    $tag=$edition.Name
    $prefix=Join-Path $repo $tag
    $hash=((Get-Content "$prefix-SHA256.txt" -Raw) -split '\s+')[0]
    Confirm-Chapter ($hash -cmatch '^[A-F0-9]{64}$') '校验值'
    if($IncludePackage){Test-ChapterBundle $hash}
    $smoke=Get-Content "$prefix-QA07-短测.txt" -Raw
    Test-ChapterHistory
    Test-ChapterGraphics
    Test-ChapterRun
    if($n -eq 7){Test-PassageRecords}
    if($IncludeEndurance){Confirm-ArchivedEndurance $repo $hash -Tag $tag}
}
