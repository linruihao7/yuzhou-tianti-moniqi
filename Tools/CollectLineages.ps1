#requires -Version 7
param([Parameter(Mandatory)][string] $Trial)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
if ($Trial -notmatch '^万象画面-[0-9a-f]{9}$') {throw '请指定 Review.ps1 -PathsOnly 的万象画面目录名'}
$source=Join-Path $Local $Trial
$dest=Join-Path $Reports '万象版-画面'
$hash=(Get-FileHash "$Root\Builds\白湾寒潮-万象版-win64.zip").Hash
if(!(Get-Content "$Reports\万象版-画面复测.txt" -Raw).Contains($hash)){throw '画面记录与当前包的哈希不符'}
$logs=@()
foreach($mode in '1280x720','1920x1080','3840x2160'){
    $log=Get-Content -LiteralPath "$source\$mode.log" -Raw
    if(!$log.Contains('VISTA_FRAMES_OK') -or !$log.Contains('audio=Dummy')){throw "未完成 $mode"}
    $logs+=($log -split '\r?\n')|Where-Object {$_ -match 'PATH_VIEW_OK|ART_CHECK|PATH_PERF|STYLE seed|FREIGHT kind'}
}
$expected=Get-Content "$Reports\万象版-画面复测.txt"|Where-Object {$_ -match 'PATH_VIEW_OK|ART_CHECK|PATH_PERF|STYLE seed|FREIGHT kind'}
if(Compare-Object $expected $logs -SyncWindow 0){throw '不是最近一次完整发行包复测'}
if(@($logs|Where-Object {$_ -match 'FREIGHT kind=.+cargo=[1-9]\d* moving=True pin=\d+'}).Count -ne 6){throw '六路出车未齐'}
New-Item -ItemType Directory -Path $dest -Force|Out-Null
function Copy-CosmosFrame([string]$Mode,[string]$Name,[string]$Prefix=''){
    $path=Join-Path "$source\$Mode" ($Name+'.png')
    [byte[]]$b=[IO.File]::ReadAllBytes($path)
    $width=([int]$b[18]*256)+$b[19]
    $height=([int]$b[22]*256)+$b[23]
    if($b[0] -ne 137 -or "${width}x${height}" -ne $Mode){throw "帧尺寸不符 $path"}
    Copy-Item -LiteralPath $path -Destination "$dest\$Prefix$Name.png"
}
foreach($kind in '灵能','机械','基因','数字','生态','常规'){
    $year=if($kind -eq '基因'){'401'}else{'446'}
    foreach($suffix in '110','365',$year,'街道','工场','货运','班组'){Copy-CosmosFrame '1280x720' "$kind-$suffix"}
}
foreach($suffix in '夜色','重读'){Copy-CosmosFrame '1280x720' "灵能-$suffix"}
Copy-CosmosFrame '1920x1080' '10-大字' '1080p-'
Copy-CosmosFrame '3840x2160' '4K-飞升实景'
Copy-CosmosFrame '3840x2160' '10-大字' '4K-'
"FRAME_SET_OK $hash $Trial"
