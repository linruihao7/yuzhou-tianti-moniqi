#requires -Version 7
param([int]$Chapter=0,[switch]$SkipFilm)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
. "$PSScriptRoot\ChapterEdition.ps1"
$release=Get-CosmosEdition $Chapter
$tag=$release.Name
$zip=Join-Path $Root "Builds\白湾寒潮-$tag-win64.zip"
$hash=(Get-FileHash $zip).Hash
if(!(Get-Content "$Reports\$tag-SHA256.txt" -Raw).StartsWith($hash)){throw '解压校验失败'}
$trial=Join-Path $Local ($tag+'-实机-'+[guid]::NewGuid().ToString('N').Substring(0,10))
Expand-Archive -LiteralPath $zip -DestinationPath $trial
if((Get-FileHash $zip).Hash -ne $hash){throw '解压期间压缩包变动'}
$program=Join-Path $trial "白湾寒潮-$tag\白湾寒潮.exe"
$env:APPDATA=Join-Path $trial 'profile'
$env:LOCALAPPDATA=Join-Path $trial 'local'
New-Item -ItemType Directory -Path $env:APPDATA,$env:LOCALAPPDATA|Out-Null
$env:PATH=$env:PATH.Replace("$env:DOTNET_ROOT;",'')
$env:DOTNET_ROOT=$null
$env:DOTNET_MULTILEVEL_LOOKUP='0'
$records=@("白湾寒潮 $($release.Version)  $($release.Rules)  SHA256 $hash")
$equivalence=$null
$filmMode=if($release.Number -ge 7){'1920x1080'}else{'1280x720'}
$filmRate=if($release.Number -ge 7){60}else{12}
$filmTime=if($release.Number -ge 7){80}else{24}
$filmCount=$filmRate*$filmTime
$sequence=if($release.Number -ge 7){'record-%04d.jpg'}else{'record-%03d.jpg'}
$modes=@('1280x720','1920x1080')
if($release.Number -ge 5){$modes+='3840x2160'}
foreach($mode in $modes){
    $frames=Join-Path $trial $mode
    $log=Join-Path $trial "$mode.log"
    $opts=@('--audio-driver','Dummy','--resolution',$mode,'--max-fps','60','--log-file',$log,'--','--frames',$frames,'--vista','--chaptercheck')
    if(!$SkipFilm -and $mode -eq $filmMode){ $opts+='--chapterfilm' }
    Write-Output "PRIVATE $mode   $log"
    try{ & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout 960 }
    finally{ if(Test-Path $log){Get-Content $log -Tail 10} }
    $body=Get-Content $log -Raw
    if($body -match 'ERROR:|VERIFY_FAILED|instances leaked|Unhandled exception' -or !$body.Contains('VISTA_FRAMES_OK') -or
        !$body.Contains("CHAPTER_CHECK_OK edition=$tag") -or !$body.Contains("COSMOS_READY $($release.Version)") -or
        !$body.Contains("($($mode.Replace('x',', ')))")){throw "实机异常 $mode"}
    if($release.Number -ge 5 -and !$body.Contains("GLOBE_PIXEL_OK native=($($mode.Replace('x',', ')))")){throw "3D 分辨率不匹配 $mode"}
    if($release.Number -ge 7 -and (!$body.Contains("PASSAGE_VIEW_OK ship=1 planet=3") -or
        !$body.Contains('PASSAGE_LOAD_OK') -or !$body.Contains('SIGNAL_VIEW_OK systems=2') -or
        !$body.Contains('SIGNAL_VIEW_OK systems=3') -or !$body.Contains('stories=8'))){throw "飞船、读档或接收端证据不足 $mode"}
    $visits=(Get-Content $log | Where-Object {$_ -match '^CHAPTER_VISIT '}) -join ','
    if(!$visits -or ($equivalence -and $equivalence -cne $visits)){throw '不同分辨率的历史不一致'}
    $equivalence=$visits
    $records+=$body.TrimEnd()
    $out=Join-Path $Reports "$tag-实地观察\$mode"
    New-Item -ItemType Directory -Force -Path $out|Out-Null
    $files=@(Get-ChildItem -LiteralPath $frames -File -Filter '*.png')
    if(($files | Where-Object Name -Like '*-125.png').Count -lt 4){throw '字号核对数量不足'}
    foreach($item in $files){
        $img=[Drawing.Image]::FromFile($item.FullName)
        try{if("$($img.Width)x$($img.Height)" -ne $mode){throw "视口尺寸异常 $item"}}
        finally{$img.Dispose()}
        Copy-Item -LiteralPath $item.FullName -Destination $out
    }
    $records+="VIEWPORT_OK mode=$mode shots=$($files.Count)"
    if(!$SkipFilm -and $mode -eq $filmMode){
        if(!$body.Contains('CHAPTER_CLIP_OK')){throw '实机片段不完整'}
        if($release.Number -ge 7){
            $tape=Join-Path $frames 'flight-frames.csv'
            $samples=@(Import-Csv -LiteralPath $tape)
            if($samples.Count -ne $filmCount -or $samples[-1].simulation_seconds -ne '315360000' -or
                $samples[-1].delivered -ne '1' -or $samples[-1].planet -ne '3'){throw '回放没有覆盖十年和补给'}
            $required='Building','Window','Ascent','Orbit','Docked','Survey','Cruise','Approach','Descent','Camp','Unloading','Received'
            foreach($phase in $required){if($phase -notin $samples.phase){throw "缺少航段 $phase"}}
            for($i=1;$i -lt $filmCount;$i++){
                if([long]$samples[$i].frame -ne $i -or
                   [long]$samples[$i].simulation_seconds -lt [long]$samples[$i-1].simulation_seconds){throw "第 $i 帧模拟时间异常"}
            }
            Copy-Item -LiteralPath $tape -Destination "$Reports\$tag-逐帧航程.csv"
        }
        $file=Join-Path $Reports "$tag-实机记录.mp4"
        & ffmpeg.exe -nostdin -hide_banner -loglevel error -y -threads 2 -framerate $filmRate -i "$frames\film\$sequence" -frames:v $filmCount -an -c:v libx264 -threads 3 -preset fast -crf 15 -pix_fmt yuv420p -colorspace bt709 -color_primaries bt709 -color_trc bt709 -vf scale=out_color_matrix=bt709 -movflags +faststart $file
        if($LASTEXITCODE){throw '实机片段编码失败'}
        $info=& ffprobe.exe -v error -select_streams v:0 -show_entries stream=width,height,nb_frames,duration,avg_frame_rate -of json $file | ConvertFrom-Json
        if($LASTEXITCODE -or [int]$info.streams[0].nb_frames -ne $filmCount -or [double]$info.streams[0].duration -ne $filmTime -or $info.streams[0].avg_frame_rate -ne "$filmRate/1"){throw '片段时长不符'}
        $records+=($info.streams[0]|ConvertTo-Json -Compress)
        $records+="MP4 SHA256 $((Get-FileHash $file).Hash)"
    }
}
$records|Set-Content -LiteralPath "$Reports\$tag-实地记录.txt" -Encoding utf8
Write-Output "VIEWPORT_OK report=$tag-实地记录.txt"
