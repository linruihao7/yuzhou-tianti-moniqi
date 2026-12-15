#requires -Version 7
[CmdletBinding()]
param([ValidateRange(0,17)][int]$Chapter=0,[switch]$Long)
$ErrorActionPreference='Stop'
& "$PSScriptRoot\Resume.ps1" -CheckOnly
. "$PSScriptRoot\Env.ps1"
. "$PSScriptRoot\ChapterEdition.ps1"
$edition=Get-CosmosEdition $Chapter
if($edition.Number -lt 5){throw '本套实测从贸易版开始。'}
$tag=$edition.Name
$zip=Join-Path $Root "Builds\白湾寒潮-$tag-win64.zip"
$hash=(Get-FileHash -LiteralPath $zip).Hash
if(!(Get-Content "$Reports\$tag-SHA256.txt" -Raw).StartsWith($hash)){throw '签名不符'}
$trial=Join-Path $Local ("超高清实测-"+[guid]::NewGuid().ToString("N").Substring(0,12))
$frames=Join-Path $trial 'frames'
$log=Join-Path $trial 'runtime.log'
Expand-Archive -LiteralPath $zip -DestinationPath $trial
if((Get-FileHash -LiteralPath $zip).Hash -ne $hash){throw '解压期间版本发生改变'}
$env:APPDATA=Join-Path $trial 'profile'
$env:LOCALAPPDATA=Join-Path $trial 'local'
New-Item -ItemType Directory -Path $env:APPDATA,$env:LOCALAPPDATA|Out-Null
$env:PATH=$env:PATH.Replace("$env:DOTNET_ROOT;",'')
$env:DOTNET_ROOT=$null
$env:DOTNET_MULTILEVEL_LOOKUP='0'
$program=Join-Path $trial "白湾寒潮-$tag\白湾寒潮.exe"
$opts=@('--audio-driver','Dummy','--resolution','3840x2160','--disable-vsync','--log-file',$log,'--','--frames',$frames,'--vista','--uhd')
# The frame of a resizable Win32 window can clamp the client area on smaller screens.
# Use the game's own borderless window on the private desktop. CheckUhd still
# requires 3840x2160 for the window, the render buffers and every captured frame.
if($edition.Number -ge 11){
    $opts=@('--position','0,0')+$opts
    # Lift the Win32 window tracking limit for this one private client. Release
    # the minimum again before the client tests switching to/from fullscreen.
    $fit=Join-Path $trial 'FitWindow.gd'
    @'
extends Node
func _enter_tree():
    var win = get_window()
    if win.size == Vector2i(3840,2160):
        return
    print("PRIVATE_WINDOW before=", win.size, " screen=", DisplayServer.screen_get_size())
    var minimum = win.min_size
    var maximum = win.max_size
    win.max_size = Vector2i(4096,2304)
    win.min_size = Vector2i(3840,2160)
    win.size = Vector2i(3840,2160)
    win.min_size = minimum
    win.max_size = maximum
    print("PRIVATE_WINDOW after=", win.size)
'@ | Set-Content -LiteralPath $fit -Encoding utf8
    @('[autoload]',('FitWindow="*'+$fit.Replace('\','/')+'"')) -join "`n" |
        Set-Content -LiteralPath (Join-Path (Split-Path $program) 'override.cfg') -Encoding utf8
}
if($Long){$opts+='--uhd-long'}
$timeout=if($Long){850}else{205}
$duration=if($Long){'600s'}else{'30s'}
$report=Join-Path $Reports "$tag-4K高刷-$duration"
Write-Output "PRIVATE UHD  $log"
try{ & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout $timeout }
finally{if(Test-Path $log){Get-Content $log -Tail 12}}
$body=Get-Content $log -Raw
$pass=if($Long){'PACE_OK'}else{'PACE_SMOKE'}
if($body -match 'ERROR:|VERIFY_FAILED|instances leaked|Unhandled exception|PACE_FAIL' -or !$body.Contains('VISTA_FRAMES_OK') -or
    !$body.Contains("COSMOS_READY $($edition.Version)") -or !$body.Contains('UHD_SETTINGS_OK pixels=(3840, 2160) native=(3840, 2160)') -or
    !$body.Contains('cap=240 sync=Disabled') -or !$body.Contains('UHD_ORBIT mode=system') -or !$body.Contains('UHD_ORBIT mode=planet') -or
    !$body.Contains($pass) -or !$body.Contains('replay_equal=True') -or !$body.Contains('UHD_CHECK_OK') -or !$body.Contains('unchanged=True')){
    throw '4K 高刷检查不完整'
}
if($edition.Number -ge 7){
    $trace=[regex]::Matches($body,'(?m)^FLIGHT_CLOCK_OK hz=([.0-9]+) frames=\d+ exact=(\d+ [0-9A-F]{64})')
    if($trace.Count -ne 9 -or @($trace|ForEach-Object {$_.Groups[2].Value}|Sort-Object -Unique).Count -ne 1 -or
        !$body.Contains('UHD_ORBIT mode=docking') -or !$body.Contains('UHD_ORBIT mode=lights') -or
        !$body.Contains('UHD_ORBIT mode=signals')){throw '航次的不同刷新率计时或实机画面记录不全'}
}
$images=Get-ChildItem -LiteralPath $frames -File -Filter '*.png'
if($images.Count -ne 5){throw '4K 取样数量异常'}
$gallery="$Reports\$tag-实地观察\4K画面设置"
New-Item -ItemType Directory -Force -Path $gallery|Out-Null
foreach($item in $images){
    $img=[Drawing.Image]::FromFile($item.FullName)
    try{if($img.Width -ne 3840 -or $img.Height -ne 2160){throw "4K 视口异常 $item"}}
    finally{$img.Dispose()}
    Copy-Item -LiteralPath $item.FullName -Destination $gallery
}
Copy-Item -LiteralPath "$frames\frames.csv" -Destination "$report.csv"
"白湾寒潮 $($edition.Version) · 原生 3840 × 2160 · $duration · SHA256 $hash",
    "私有桌面只测游戏绘制速度和输入事件。240 是帧率上限，显示器实际呈现与可变刷新需在本人设备上确认。",
    $body.TrimEnd()|Set-Content -LiteralPath "$report.txt" -Encoding utf8
Write-Output "REPORT $report.txt"
