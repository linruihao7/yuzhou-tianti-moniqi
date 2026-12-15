#requires -Version 7
# Encode the twice-rendered viewport sequence. Both panels use the same centre crop.
param([Parameter(Mandatory)][string]$Trial)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$trialRoot=(Resolve-Path -LiteralPath $Trial).Path
if(!(Get-Content -LiteralPath "$trialRoot/game.log" -Raw).Contains('ARC_FILM_OK frames=384 pairs=384')){throw '未录完'}
$dest=Join-Path $trialRoot '旋转城-双屏实机.mp4'
$graph=Join-Path $trialRoot 'compare.ffgraph'
$chain=@"
[0:v]crop=1600:1080:160:0[left];
[1:v]crop=1600:1080:160:0[right];
[left][right]hstack=inputs=2,pad=3200:1192:0:112:color=0x081420,
drawbox=x=1599:y=0:w=2:h=1192:color=0xa7c1c6@0.5:t=fill,
drawtext=fontfile='C\:/Windows/Fonts/msyhbd.ttc':text='A     原版     /     程序化网格':fontsize=38:x=52:y=35:fontcolor=0xc5d2dc,
drawtext=fontfile='C\:/Windows/Fonts/msyhbd.ttc':text='B     Blender     /     混合建模':fontsize=38:x=1652:y=35:fontcolor=0x9ce7d1,
"@
$cuts='01    六级旋转城','02    生态花园','03    双头转运港','04    三环联动'
for($i=0;$i -lt 4;$i++){
    $chain+="drawtext=fontfile='C\:/Windows/Fonts/msyh.ttc':text='$($cuts[$i])':fontsize=33:x=w-tw-50:y=38:fontcolor=0xffce8e:enable='between(n,$($i*96),$($i*96+95))',"
}
($chain+'scale=out_color_matrix=bt709,format=yuv420p[out]')|Set-Content -LiteralPath $graph -Encoding utf8
& ffmpeg.exe -nostdin -hide_banner -loglevel error -y -threads 2 -framerate 24 -i "$trialRoot/frames/A%03d.jpg" -threads 2 -framerate 24 -i "$trialRoot/frames/B%03d.jpg" -filter_complex_threads 2 -/filter_complex "$graph" -map '[out]' -an -frames:v 384 -c:v libx264 -threads 4 -preset fast -crf 18 -maxrate 42M -bufsize 21M -pix_fmt yuv420p -colorspace bt709 -color_primaries bt709 -color_trc bt709 -movflags +faststart "$dest"
if($LASTEXITCODE){throw '编码失败'}
& ffprobe.exe -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,duration,nb_frames -of json "$dest"
