#requires -Version 7
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
$trial=Join-Path $Local ('万象短片-'+[guid]::NewGuid().ToString('N').Substring(0,9))
$frames=Join-Path $trial 'frames'
$log=Join-Path $trial 'game.log'
$env:APPDATA=Join-Path $trial 'profile'
$env:LOCALAPPDATA=Join-Path $trial 'local'
New-Item -ItemType Directory -Path $frames,$env:APPDATA,$env:LOCALAPPDATA |Out-Null
Invoke-CosmosDotnet build Client/Cosmos.csproj -c Debug --verbosity quiet
$arguments=@('--path',$Client,'--audio-driver','Dummy','--resolution','1920x1080','--max-fps','60','--log-file',$log,'--','--frames',$frames,'--vista','--bay-film')
Write-Output "PRIVATE $log"
try{ & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $Godot -Arguments $arguments -Timeout 420 }
finally{if(Test-Path $log){Get-Content $log -Tail 12}}
$body=Get-Content $log -Raw
if($body -match 'ERROR:|VERIFY_FAILED|instances leaked|Unhandled exception' -or !$body.Contains('VISTA_FRAMES_OK') -or
 !$body.Contains('BAY_FILM_OK frames=1680 fps=30 audio=Dummy') -or !$body.Contains('BAY_DELIVERY worker=') -or
 @(Get-ChildItem -LiteralPath $frames -Filter 'bay-*.jpg').Count -ne 1680){throw '短片记录不完整'}
$tape=@(Import-Csv "$frames\frames.csv")
$trip=@($tape|Where-Object driver)
if($tape.Count -ne 1680 -or $trip.Count -lt 100 -or @($trip.driver|Sort-Object -Unique).Count -ne 1 -or
 [int]$trip[-1].delivered -le [int]$trip[0].delivered -or @($trip|Where-Object {[int]$_.load -gt 0}).Count -le 10){throw '未能核对送货过程'}
$file=Join-Path $trial '白湾的六种未来.mp4'
& ffmpeg.exe -nostdin -hide_banner -loglevel error -n -threads 2 -framerate 30 -i "$frames\bay-%04d.jpg" -frames:v 1680 -an -c:v libx264 -threads 3 -preset faster -crf 18 -pix_fmt yuv420p -colorspace bt709 -color_primaries bt709 -color_trc bt709 -vf 'scale=out_color_matrix=bt709:out_range=tv' -metadata 'title=白湾的六种未来 · 万象版地表实机' -movflags +faststart $file
if ($LASTEXITCODE) {throw '编码失败'}
$v=(& ffprobe.exe -v error -show_entries stream=width,height,nb_frames,duration,avg_frame_rate,codec_name -of json $file|ConvertFrom-Json).streams
if($v.Count -ne 1 -or $v.width -ne 1920 -or $v.height -ne 1080 -or $v.nb_frames -ne 1680 -or [double]$v.duration -ne 56){throw '视频格式不符'}
$label='万象版-白湾的六种未来'
Copy-Item -LiteralPath $file -Destination "$Reports\$label.mp4"
Copy-Item -LiteralPath "$frames\frames.csv" -Destination "$Reports\$label.csv"
$proof=Get-Content $log|Where-Object {$_ -match 'COSMOS_READY|^BAY_|VISTA_FRAMES_OK'}
$proof+=($v|ConvertTo-Json -Compress)
$proof+=(Get-FileHash $file).Hash
$proof|Set-Content -Encoding utf8 "$Reports\$label.txt"
Write-Output "BAY_ENCODE_OK $file $(Get-Item $file|Select-Object -ExpandProperty Length)"
