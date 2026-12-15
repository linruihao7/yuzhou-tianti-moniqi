param([ValidateSet('Draft','Check','Uhd','Speed','Stress')][string]$SpaceArt,[string[]]$Scenes=@(),[ValidateSet('Layout','Draft','Compare','Film','Speed')][string]$HavenBlender,[switch]$Ember,[switch]$EmberSpeed,[switch]$EmberStress,[switch]$EmberLong,[switch]$EmberSuite,[switch]$LakeSuite,[switch]$Lake,[switch]$LakeSpeed,[switch]$Haven,[switch]$HavenSpeed,[switch]$Forge,[switch]$ForgeSpeed,[switch]$Ice,[switch]$IceSpeed,[switch]$Station,[switch]$StationSpeed,[ValidateSet('Archive','Boot','Surface','Expanded','UHD')][string]$SurveyTest, [switch]$Survey, [switch]$SurveySpeed, [switch]$Weather, [switch]$BayFilm, [switch] $Film, [switch] $EcologyOnly, [switch] $EcologyFilm, [switch] $FrontierOnly, [switch] $Chapters, [int]$Chapter=0, [switch]$PathsOnly, [switch]$FromSource, [switch]$SkipFilm)

$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\Resume.ps1" -CheckOnly
. "$PSScriptRoot\Env.ps1"
$ErrorActionPreference = 'Stop'
if ($SpaceArt -eq 'Stress') {
    & "$PSScriptRoot\ReviewSpaceStress.ps1"
    return
}
if ($SpaceArt) {
    & "$PSScriptRoot\ReviewSpaceArt.ps1" -Mode $SpaceArt -FromSource:$FromSource -Scenes $Scenes
    return
}
if ($HavenBlender) {
    & "$PSScriptRoot\ReviewHavenBlender.ps1" -Mode $HavenBlender
    return
}
if ($EmberSuite) {
    & "$PSScriptRoot\CheckEmberRelease.ps1"
    return
}
if ($Ember -or $EmberSpeed -or $EmberStress -or $EmberLong) {
    & "$PSScriptRoot\ReviewEmber.ps1" -FromSource:$FromSource -SkipFilm:$SkipFilm -Speed:$EmberSpeed -Stress:$EmberStress -OrbitLong:$EmberLong
    return
}
if ($LakeSuite) {
    & "$PSScriptRoot\CheckLakeRelease.ps1"
    return
}
if ($Lake -or $LakeSpeed) {
    & "$PSScriptRoot\ReviewLake.ps1" -FromSource:$FromSource -SkipFilm:$SkipFilm -Speed:$LakeSpeed
    return
}
if ($Haven -or $HavenSpeed) {
    & "$PSScriptRoot\ReviewHaven.ps1" -FromSource:$FromSource -SkipFilm:$SkipFilm -Speed:$HavenSpeed
    return
}
if ($Forge -or $ForgeSpeed) {
    & "$PSScriptRoot\ReviewForge.ps1" -FromSource:$FromSource -SkipFilm:$SkipFilm -Speed:$ForgeSpeed
    return
}
if ($Ice -or $IceSpeed) {
    & "$PSScriptRoot\ReviewIce.ps1" -FromSource:$FromSource -SkipFilm:$SkipFilm -Speed:$IceSpeed
    return
}
if ($Station -or $StationSpeed) {
    & "$PSScriptRoot\ReviewStation.ps1" -FromSource:$FromSource -SkipFilm:$SkipFilm -Speed:$StationSpeed
    return
}
if ($SurveyTest) {
    if(!$Chapter){$Chapter=11}
    switch ($SurveyTest) {
        'Archive' { & "$PSScriptRoot\MeasureChapterArchives.ps1" -Chapter $Chapter }
        'Boot' { & "$PSScriptRoot\DisplayBoot.ps1" -Chapter $Chapter }
        'Surface' { & "$PSScriptRoot\SurfacePace.ps1" -Chapter $Chapter }
        'Expanded' { & "$PSScriptRoot\SurfacePace.ps1" -Chapter $Chapter -Expanded }
        'UHD' { & "$PSScriptRoot\HighRefresh.ps1" -Chapter $Chapter -Long }
    }
    return
}
if ($Survey -or $SurveySpeed) {
    & "$PSScriptRoot\ReviewSurvey.ps1" -FromSource:$FromSource -SkipFilm:$SkipFilm -Speed:$SurveySpeed
    return
}
if ($Weather) {
    & "$PSScriptRoot\ReviewWeather.ps1" -FromSource:$FromSource -SkipFilm:$SkipFilm
    return
}
if ($BayFilm) {
    & "$PSScriptRoot\ReviewBayFilm.ps1"
    return
}
if ($PathsOnly) {
    & "$PSScriptRoot\ReviewPaths.ps1" -FromSource:$FromSource
    return
}
if ($Chapters -or $Chapter) {
    & "$PSScriptRoot\ReviewChapters.ps1" -Chapter $Chapter -SkipFilm:$SkipFilm
    return
}
$Build = Join-Path $Root 'Builds\白湾寒潮-拓荒版'
$zip = "$Build-win64.zip"
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
if (!(Get-Content "$Reports\拓荒版-SHA256.txt" -Raw).StartsWith($hash)) { throw 'Archive checksum mismatch' }
$trial = Join-Path $Local ("解压与重启验证-" + $hash.Substring(0,10))
Expand-Archive -LiteralPath $zip -DestinationPath $trial -Force
$program = Join-Path $trial '白湾寒潮-拓荒版\白湾寒潮.exe'
# Do not expose the tool SDK to the game.
$env:PATH = $env:PATH.Replace("$env:DOTNET_ROOT;", '')
$env:DOTNET_ROOT = $null
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
if ($FrontierOnly) {
    $records = @("白湾寒潮 0.9.13  F1.0  SHA256 $hash")
    foreach ($mode in '1280x720','1920x1080') {
        $frames = Join-Path $Reports "拓荒版-实地观察\$mode"
        $log = Join-Path $trial "frontier-$mode.log"
        $opts = @('--audio-driver','Dummy','--resolution',$mode,'--max-fps','60','--log-file',$log,'--','--frames',$frames,'--vista','--frontiercheck')
        try { & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout 330 }
        finally { if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 14 } }
        $body = Get-Content -LiteralPath $log -Raw
        if ($body -match 'ERROR:|instances leaked|VERIFY_FAILED' -or !$body.Contains('VISTA_FRAMES_OK') -or
            !$body.Contains('FRONTIER_CHECK_OK') -or !$body.Contains('FRONTIER_TRIAL_OK')) { throw "拓荒检查异常 $mode" }
        $records += $body.TrimEnd()
        if ($mode -eq '1280x720') {
            $file = "$Reports\拓荒版-矿镇的第二次选择.mp4"
            & ffmpeg.exe -nostdin -hide_banner -loglevel error -y -threads 2 -framerate 12 -i "$frames\film\camp-%03d.jpg" -frames:v 288 -an -c:v libx264 -threads 3 -preset fast -crf 15 -pix_fmt yuv420p -colorspace bt709 -color_primaries bt709 -color_trc bt709 -vf scale=out_color_matrix=bt709 -movflags +faststart $file
            if ($LASTEXITCODE) { throw '拓荒片段编码失败' }
            $info = & ffprobe.exe -v error -select_streams v:0 -show_entries stream=width,height,nb_frames,duration,avg_frame_rate -of json $file | ConvertFrom-Json
            if ($LASTEXITCODE -or $info.streams[0].nb_frames -ne '288' -or [double]$info.streams[0].duration -ne 24) { throw '影片时长异常' }
            $records += ($info.streams[0] | ConvertTo-Json -Compress)
            $records += "MP4 SHA256 $((Get-FileHash $file).Hash)"
        }
    }
    $records | Set-Content -LiteralPath "$Reports\拓荒版-实地记录.txt" -Encoding utf8
    return
}
if ($EcologyOnly -or $EcologyFilm) {
    $records = @("白湾寒潮 0.9.13  E1.0  SHA256 $hash")
    $modes = if ($EcologyFilm) { @('1280x720') } else { @('1280x720','1920x1080') }
    foreach ($mode in $modes) {
        $kind = if ($EcologyFilm) { '--ecofilm' } else { '--ecocheck' }
        $frames = if ($EcologyFilm) { Join-Path $trial 'film' } else { Join-Path $Reports "拓荒版-生态观察\$mode" }
        $log = Join-Path $trial "eco-$kind-$mode.log"
        $opts = @('--audio-driver','Dummy','--resolution',$mode,'--max-fps','60','--log-file',$log,'--','--frames',$frames,'--vista',$kind)
        try {
            & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout 450
        } finally {
            if (Test-Path $log) { Get-Content -LiteralPath $log -Tail 13 }
        }
        $body = Get-Content -LiteralPath $log -Raw
        if ($body -match 'ERROR:|instances leaked|VERIFY_FAILED' -or !$body.Contains('VISTA_FRAMES_OK')) { throw '生态复核异常' }
        $records += $body.TrimEnd()
        if ($EcologyFilm) {
            if (!$body.Contains('ECO_FILM_OK frames=3600 fps=12 seconds=300 proof=False') -or
                @(Get-ChildItem -LiteralPath $frames -Filter 'eco-*.jpg').Count -ne 3600) { throw '五分钟影像缺帧' }
            $file = "$Reports\拓荒版-林场的两种结局.mp4"
            & ffmpeg.exe -nostdin -hide_banner -loglevel error -y -threads 2 -framerate 12 -i "$frames\eco-%04d.jpg" -frames:v 3600 -an -c:v libx264 -threads 3 -preset fast -crf 15 -pix_fmt yuv420p -colorspace bt709 -color_primaries bt709 -color_trc bt709 -vf scale=out_color_matrix=bt709 -movflags +faststart $file
            if ($LASTEXITCODE) { throw '影片编码失败' }
            $info = & ffprobe.exe -v error -select_streams v:0 -show_entries stream=width,height,nb_frames,duration,avg_frame_rate -of json $file | ConvertFrom-Json
            if ($LASTEXITCODE -or $info.streams[0].nb_frames -ne '3600' -or [double]$info.streams[0].duration -ne 300) { throw '影片时长异常' }
            $records += ($info.streams[0] | ConvertTo-Json -Compress)
            $records += "MP4 SHA256 $((Get-FileHash $file).Hash)"
        } elseif (!$body.Contains('ECO_TRIAL_OK') -or !$body.Contains('ECO_WATER_OK hulls=730') -or !$body.Contains('ECO_CHECK_OK')) {
            throw '资源对照或航道复核不完整'
        }
    }
    $report = if ($EcologyFilm) { '拓荒版-影片记录.txt' } else { '拓荒版-观察记录.txt' }
    $records | Set-Content -LiteralPath "$Reports\$report" -Encoding utf8
    return
}
$pairDir = Join-Path $trial ('分支重载-' + [guid]::NewGuid().ToString('N').Substring(0,10))
Invoke-CosmosHeadless $program @('--quit-after','360','--','--verify','--probe',$trial,'--write-pair',$pairDir) 'unpacked'
$expected = [regex]::Match((Get-Content "$Reports\拓荒版-客户端验证.txt" -Raw), 'digest=[A-F0-9]{64}').Value
function Confirm-Slice([string] $text, [switch] $WritePair) {
    $reference = Get-Content "$Reports\拓荒版-客户端验证.txt" -Raw
    if (!$text.Contains('CHART_OK') -or !$text.Contains('ORBIT_OK') -or !$text.Contains('VISTA_OK') -or !$text.Contains('M8_ACCESS_OK') -or !$text.Contains('M8_FEEDBACK_OK') -or !$text.Contains('M8_FONT_OK')) { throw "Missing M8 tests" }
    $archive = [regex]::Match($reference, 'M4_ARCHIVE_OK[^\r\n]*hash=[A-F0-9]{64}').Value
    $handoff = if ($WritePair) { 'M4_HANDOFF_WRITE   B+C   10y' } else {
        [regex]::Match($reference, 'M4_HANDOFF_READ   B=[A-F0-9]{64}   C=[A-F0-9]{64}').Value
    }
    if (!$archive -or !$handoff -or !$text.Contains($archive) -or !$text.Contains($handoff)) { throw 'M4 branch replay failed' }
    $era = [regex]::Match($reference, 'M5_ERA_OK[^\r\n]*hash=[A-F0-9]{64}').Value
    $transfer = if ($WritePair) { 'M5_HANDOFF_WRITE   ecology+industry' } else {
        [regex]::Match($reference, 'M5_HANDOFF_READ   ecology=[A-F0-9]{64}   industry=[A-F0-9]{64}').Value
    }
    if (!$era -or !$transfer -or !$text.Contains($era) -or !$text.Contains($transfer)) { throw 'M5 era replay failed' }
    $station = [regex]::Match($reference, 'M6_QUALITY_OK[^\r\n]*hash=[A-F0-9]{64}').Value
    $roundTrip = if ($WritePair) { 'M6_HANDOFF_WRITE   construction+online' } else {
        [regex]::Match($reference, 'M6_HANDOFF_READ   construction=[A-F0-9]{64}   online=[A-F0-9]{64}').Value
    }
    if (!$station -or !$roundTrip -or !$text.Contains($station) -or !$text.Contains($roundTrip)) { throw 'M6 orbital replay failed' }
    $radio = [regex]::Match($reference, 'M7_RADIO_OK[^\r\n]*hash=[A-F0-9]{64}').Value
    $mail = if ($WritePair) { 'M7_HANDOFF_WRITE   delivered+replied' } else {
        [regex]::Match($reference, 'M7_HANDOFF_READ   delivered=[A-F0-9]{64}   replied=[A-F0-9]{64}').Value
    }
    if (!$radio -or !$mail -or !$text.Contains($radio) -or !$text.Contains($mail)) { throw 'M7 radio replay failed' }
    $slice = [regex]::Match($reference, 'M3_SLICE_OK[^\r\n]*replay=[A-F0-9]{64}').Value
    if (!$slice -or !$text.Contains($slice) -or !$text.Contains('M3_BOUNDARY_OK')) { throw 'M3 replay failed' }
}
Confirm-Slice (Get-Content "$Local\unpacked.log" -Raw) -WritePair
if (!$expected -or !(Get-Content "$Local\unpacked.log" -Raw).Contains($expected)) { throw 'Unpacked check failed.' }
$evidence = Join-Path $Reports '拓荒版-渲染记录.txt'
Get-Content "$Local\unpacked.log" -Encoding utf8 | Set-Content $evidence -Encoding utf8
foreach ($mode in @('1280x720', '1920x1080')) {
    $folder = Join-Path $Local "拓荒版-$mode"
    $log = Join-Path $Local "render-$mode.log"
    $opts = @('--audio-driver','Dummy','--resolution',$mode,'--max-fps','30','--log-file',$log,'--','--frames',$folder,'--read-pair',$pairDir)
    & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout 180
    $body = Get-Content $log -Encoding utf8 -Raw
    Write-Host $body
    if (!$body.Contains('COSMOS_VERIFY_OK') -or !$body.Contains($expected) -or $body -match 'ERROR:|instances leaked|VERIFY_FAILED') { throw "Render failed: $mode" }
    if (!$body.Contains('MAP_LABELS_OK')) { throw "Map labels failed: $mode" }
    Confirm-Slice $body
    $body.TrimEnd() | Add-Content -LiteralPath $evidence -Encoding utf8
}
foreach ($shot in @('01-orbit','02-coast','04-system','20-rotate','21-clouds','22-night','23-sunrise','24-horizon','25-chart','26-space','27-transit')) {
    Copy-Item -LiteralPath "$Local\拓荒版-1280x720\$shot.png" -Destination "$Reports\拓荒版-$shot.png"
}
Copy-Item -LiteralPath "$Local\拓荒版-1920x1080\24-horizon.png" -Destination "$Reports\拓荒版-日出1080p.png"
foreach ($mode in @('1280x720','1920x1080')) {
    Copy-Item -LiteralPath "$Local\拓荒版-$mode\17-arrival.png" -Destination "$Reports\拓荒版-南谷$mode.png"
    Copy-Item -LiteralPath "$Local\拓荒版-$mode\14-large.png" -Destination "$Reports\拓荒版-大字$mode.png"
}
$cities=Join-Path $Reports '拓荒版-八时代'
$log=Join-Path $Local 'cities-verify.log'
$opts=@('--audio-driver','Dummy','--resolution','1280x720','--max-fps','40','--log-file',$log,'--','--frames',$cities,'--vista','--cities')
& "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout 120
$body=Get-Content -LiteralPath $log -Raw -Encoding utf8
if (!$body.Contains('CITY_AGES_OK') -or !$body.Contains('VISTA_FRAMES_OK') -or $body -match 'ERROR:|instances leaked|VERIFY_FAILED') {throw 'City capture failed'}
$body.TrimEnd() | Add-Content -LiteralPath $evidence -Encoding utf8
$styles=Join-Path $Reports '拓荒版-风格'
$log=Join-Path $Local 'styles-verify.log'
$opts=@('--audio-driver','Dummy','--resolution','1280x720','--max-fps','40','--log-file',$log,'--','--frames',$styles,'--vista','--styles')
& "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout 140
$body=Get-Content -LiteralPath $log -Raw -Encoding utf8
if (!$body.Contains('STREET_OK') -or !$body.Contains('STYLES_OK') -or !$body.Contains('VISTA_FRAMES_OK') -or $body -match 'ERROR:|instances leaked|VERIFY_FAILED') {throw 'Architecture capture failed'}
$body.TrimEnd() | Add-Content -LiteralPath $evidence -Encoding utf8
$fields=Join-Path $Reports '拓荒版-城外'
$log=Join-Path $Local 'fields-verify.log'
$opts=@('--audio-driver','Dummy','--resolution','1280x720','--max-fps','40','--log-file',$log,'--','--frames',$fields,'--vista','--fields')
& "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout 140
$body=Get-Content -LiteralPath $log -Raw -Encoding utf8
if (!$body.Contains('WORKSTATIONS_OK') -or !$body.Contains('SHORE_OK') -or !$body.Contains('TERRAIN_OK plots=108') -or !$body.Contains('HABITAT_OK') -or !$body.Contains('construction=9 expansions=9') -or !$body.Contains('INDUSTRY_OK') -or !$body.Contains('OUTPOSTS_OK') -or !$body.Contains('VISTA_FRAMES_OK') -or $body -match 'ERROR:|instances leaked|VERIFY_FAILED') {throw 'Outpost verification failed'}
$body.TrimEnd() | Add-Content -LiteralPath $evidence -Encoding utf8
$surface=Join-Path $Reports '拓荒版-地表复测'
$log=Join-Path $Local 'surface-verify.log'
$opts=@('--audio-driver','Dummy','--resolution','1280x720','--max-fps','40','--log-file',$log,'--','--frames',$surface,'--vista','--surface')
& "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout 140
$body=Get-Content -LiteralPath $log -Raw -Encoding utf8
if (!$body.Contains('SURFACE_OK near=0') -or !$body.Contains('PICK_OK') -or !$body.Contains('MERGE_OK carriers=5') -or !$body.Contains('ROAD_LAYOUT lanes=324 joins=0 wet=0 touch=0 bay_conflicts=0 same_phase=0') -or !$body.Contains('VISTA_FRAMES_OK') -or $body -match 'ERROR:|instances leaked|VERIFY_FAILED') {throw 'Surface verification failed'}
$body.TrimEnd() | Add-Content -LiteralPath $evidence -Encoding utf8
$folder = Join-Path $Local '拓荒版-实跑'
$log = Join-Path $Local 'system-runtime.log'
$opts = @('--audio-driver','Dummy','--resolution','1920x1080','--max-fps','60','--log-file',$log,'--','--frames',$folder,'--vista','--realtime')
& "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout 120
$body = Get-Content $log -Encoding utf8 -Raw
if (!$body.Contains('VISTA_RUNTIME_OK') -or $body -match 'ERROR:|instances leaked|VERIFY_FAILED') { throw 'Live simulation failed.' }
$body.TrimEnd() | Add-Content -LiteralPath $evidence -Encoding utf8
Copy-Item -LiteralPath "$folder\frames.csv" -Destination "$Reports\拓荒版-帧间隔.csv"
if ($Film) {
    $frames = Join-Path $Local 'film-system'
    $log = Join-Path $Local "system-film.log"
    $opts = @('--audio-driver','Dummy','--resolution','1920x1080','--max-fps','30','--log-file',$log,'--','--frames',$frames,'--film','--vista','--chart')
    & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout 300
    $body = Get-Content $log -Encoding utf8 -Raw
    if (!$body.Contains('SYSTEM_FILM_OK  576 frames') -or $body -match 'ERROR:|instances leaked|VERIFY_FAILED') { throw 'Frame capture failed.' }
    & ffmpeg.exe -nostdin -hide_banner -loglevel error -y -framerate 24 -i "$frames\chart-%03d.jpg" -frames:v 576 -an -c:v libx264 -threads 3 -crf 15 -preset fast -colorspace bt709 -color_primaries bt709 -color_trc bt709 -vf scale=out_color_matrix=bt709 -pix_fmt yuv420p -movflags +faststart "$Reports\拓荒版-实机演示.mp4"
    if ($LASTEXITCODE) { throw 'Video encoding failed.' }
    Copy-Item -LiteralPath "$frames\key-062.png" -Destination "$Reports\拓荒版-全景1080p.png"
    Copy-Item -LiteralPath "$frames\key-351.png" -Destination "$Reports\拓荒版-侧视1080p.png"
    $body.TrimEnd() | Set-Content -LiteralPath "$Reports\拓荒版-演示记录.txt" -Encoding utf8
}
