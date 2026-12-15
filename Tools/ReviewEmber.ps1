param([switch]$Stress,[switch]$OrbitLong,[switch]$Speed,[switch]$FromSource,[switch]$SkipFilm)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
. "$PSScriptRoot\ChapterEdition.ps1"
$edition=Get-CosmosEdition
$tag=$edition.Name
$trial=Join-Path $Local ('重光画面-'+[guid]::NewGuid().ToString('N').Substring(0,9))
New-Item -ItemType Directory -Path $trial|Out-Null
$opts=@()
$dest=$trial
$modes=@('1280x720')
if($FromSource){
    Invoke-CosmosDotnet build Client/Cosmos.csproj -c Debug --verbosity quiet
    $program=$Godot
    $opts=@('--path',$Client)
}else{
    $zip=Join-Path $Root "Builds\白湾寒潮-$tag-win64.zip"
    $hash=(Get-FileHash $zip).Hash
    if(!(Get-Content "$Reports\$tag-SHA256.txt" -Raw).StartsWith($hash)){throw '发行包散列不一致'}
    Expand-Archive -LiteralPath $zip -DestinationPath $trial
    $program=Join-Path $trial "白湾寒潮-$tag\白湾寒潮.exe"
    $env:PATH=$env:PATH.Replace("$env:DOTNET_ROOT;",'')
    $env:DOTNET_ROOT=$null
    $env:DOTNET_MULTILEVEL_LOOKUP='0'
    $dest=Join-Path $Reports "$tag-重光巡查"
    if(Test-Path -LiteralPath $dest){$dest=Join-Path $trial '复测'}
    $modes=@('1280x720','1920x1080','3840x2160')
}
$env:APPDATA=Join-Path $trial 'profile'
$env:LOCALAPPDATA=Join-Path $trial 'local'
New-Item -ItemType Directory -Path $env:APPDATA,$env:LOCALAPPDATA|Out-Null
if($Stress -or $OrbitLong){$Speed=$true}
if($Speed){
    $kind=if($Stress){'万台压力'}elseif($OrbitLong){'轨道持续'}else{'重光性能'}
    $modes=@('3840x2160')
    $SkipFilm=$true
    if(!$FromSource){$dest=Join-Path $Reports "$tag-$kind"}
    if(Test-Path $dest){$dest=Join-Path $trial $kind}
}
$summary=@("$($edition.Version) / $($edition.Rules) $hash")
foreach($mode in $modes){
    $frames=Join-Path $dest $mode
    $log=Join-Path $trial "$mode.log"
    $arguments=$opts+@('--audio-driver','Dummy','--resolution',$mode,'--disable-vsync','--max-fps',$(if($Speed){'240'}else{'60'}),'--log-file',$log,'--','--frames',$frames,'--vista','--ember-check')
    $film=!$SkipFilm -and $mode -eq '1280x720'
    if($Stress){$arguments+=@('--ember-stress')}
    elseif($OrbitLong){
        $table="$Reports\$tag-重光性能\实机记录.txt"
        $rates=@(Get-Content $table | ForEach-Object {
            if($_ -match 'EMBER_FPS scene=(\S+) .* fps=([0-9.]+) '){[pscustomobject]@{name=$Matches[1];rate=[double]$Matches[2]}}
        })
        if($rates.Count -ne 3){throw '需先测普通轨道机位'}
        $heavy=($rates|Sort-Object rate|Select-Object -First 1).name
        $arguments+=@('--ember-long',$heavy)
    }
    elseif($Speed){$arguments+=@('--ember-speed')}
    if($film){$arguments+=@('--ember-film')}
    Write-Output "PRIVATE $log"
    try{ & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $arguments -Timeout $(if($OrbitLong){960}else{540}) }
    finally{ if(Test-Path $log){Get-Content $log -Tail 13} }
    $body=Get-Content $log -Raw
    if($body -match 'ERROR:|VERIFY_FAILED|instances leaked|Unhandled exception' -or !$body.Contains('VISTA_FRAMES_OK') -or
       !$body.Contains("EMBER_OK version=$($edition.Version) pixels=($($mode.Replace('x',', ')))")){throw "私有桌面验证失败 $mode"}
    $summary+=Get-Content $log|Where-Object {$_ -match 'RENDER |SURVEY |EMBER_|VISTA_FRAMES_OK|OpenGL API'}
    if($film){
        if(!$body.Contains("EMBER_FILM_OK frames=1440")){throw '影片不完整'}
        $video=Join-Path $dest '熄灭后又亮起的码头.mp4'
        & ffmpeg.exe -nostdin -hide_banner -loglevel error -y -threads 2 -framerate 24 -i "$frames\film\ember-%04d.jpg" -frames:v 1440 -an -c:v libx264 -threads 3 -preset fast -crf 15 -pix_fmt yuv420p -colorspace bt709 -color_primaries bt709 -color_trc bt709 -vf scale=out_color_matrix=bt709 -movflags +faststart $video
        if($LASTEXITCODE){throw '编码失败'}
        $summary+="MP4 $((Get-FileHash $video).Hash)"
        Move-Item -LiteralPath "$frames\film" -Destination "$trial\film"
    }
}
$summary|Set-Content -Encoding utf8 "$dest\实机记录.txt"
Write-Output "实机证据 $dest"
