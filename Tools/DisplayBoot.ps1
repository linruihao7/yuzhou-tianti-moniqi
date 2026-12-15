#requires -Version 7
# Launch through the real settings reader on a private desktop, with an
# isolated application profile for every start. Never set Windows display modes.
[CmdletBinding()]
param([switch]$Source, [switch]$Quick, [int]$Chapter=7)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot\Env.ps1"
. "$PSScriptRoot\ChapterEdition.ps1"
$edition=Get-CosmosEdition $Chapter
$tag=$edition.Name
$trial=Join-Path $Local ('重启画面-'+[guid]::NewGuid().ToString('N').Substring(0,10))
New-Item -ItemType Directory -Path $trial|Out-Null
Write-Output "PRIVATE BOOT $trial"
if($Source){
    $hash='预检'
    $program=$Godot
    $prefix=@('--path',$Client)
}else{
    $archive=Join-Path $Root "Builds\白湾寒潮-$tag-win64.zip"
    $hash=(Get-FileHash -LiteralPath $archive).Hash
    if(!(Get-Content "$Reports\$tag-SHA256.txt" -Raw).StartsWith($hash)){throw '压缩包校验失败'}
    Expand-Archive -LiteralPath $archive -DestinationPath $trial
    if((Get-FileHash -LiteralPath $archive).Hash -cne $hash){throw '解压期间包发生变化'}
    $env:PATH=$env:PATH.Replace("$env:DOTNET_ROOT;",'')
    $env:DOTNET_ROOT=$null
    $env:DOTNET_MULTILEVEL_LOOKUP='0'
    $program=Join-Path $trial "白湾寒潮-$tag\白湾寒潮.exe"
    $prefix=@()
}
$evidence=@("$tag $($edition.Version)  SHA256 $hash",
    '每次独立进程通过正常设置入口启动。私有桌面，静音，未指定命令行分辨率、限帧或垂直同步。以暂停的岬海开场测量四秒绘制间隔。',
    '再用游戏自己的视口点「走进白湾」，记录下降镜头与落地后一秒。flight_ms 包含 1.14 秒下降动画，touch_frame_ms 为首次地表帧。',
    '渲染频率不代表显示面板实际呈现。脚本未改动 Windows 设置、系统声音和真实玩家存档。')
$cases=@('default','old','screen','auto','60','90','120','144','160','165','180','240','360')
if($Quick){$cases=@('default','screen','auto','160','240')}
foreach($job in $cases){
    $run=Join-Path $trial $job
    $env:APPDATA=Join-Path $run 'profile'
    $env:LOCALAPPDATA=Join-Path $run 'local'
    $homeDir=Join-Path $env:APPDATA 'Godot\app_userdata\白湾寒潮'
    New-Item -ItemType Directory -Path $homeDir,$env:LOCALAPPDATA|Out-Null
    $config=Join-Path $homeDir 'access.json'
    $large=$job -in 'old','160','240'
    $full=$job -notin 'default','old'
    $sync=$job -in 'default','old','screen'
    $cap=if($job -match '^\d+$'){[int]$job}else{0}
    $prior=$null
    if($job -ne 'default'){
        $values=[ordered]@{LargeType=$large;Ambience=0;Alerts=0;Effects=0;AutoCamera=$true;ReduceFlash=$false}
        if($job -ne 'old'){
            $values['FullWindow']=$full
            $values['FrameLimit']=$cap
            $values['VSync']=$sync
        }
        [IO.File]::WriteAllText($config,($values|ConvertTo-Json -Compress))
        $prior=(Get-FileHash -LiteralPath $config).Hash
    }
    $log=Join-Path $run 'boot.log'
    $opts=$prefix+@('--audio-driver','Dummy','--log-file',$log,'--','--audit-display')
    try{
        & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout 70
    }finally{
        if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Tail 2}
    }
    $text=Get-Content -LiteralPath $log -Raw
    if($text -match 'ERROR:|instances leaked|DISPLAY_START_FAIL|Unhandled exception|VERIFY_FAILED' -or
        !$text.Contains("COSMOS_READY $($edition.Version)") -or !$text.Contains('display=Windows')){
        throw "启动异常 $job"
    }
    $sample=[regex]::Match($text,'(?m)^DISPLAY_START_OK pixels=(\d+x\d+) full=(True|False) large=(True|False) hz=([.\d-]+) preference=(\d+) cap=(\d+) sync=(Enabled|Disabled) frames=(\d+) fps=([\d.]+) p95_ms=([\d.]+) unchanged=True')
    if(!$sample.Success -or $sample.Groups[2].Value -ne $full.ToString() -or $sample.Groups[3].Value -ne $large.ToString() -or
        [int]$sample.Groups[5].Value -ne $cap -or ($sample.Groups[7].Value -eq 'Enabled') -ne $sync -or
        [int]$sample.Groups[8].Value -lt 2 -or [double]$sample.Groups[9].Value -le 0 -or [double]$sample.Groups[10].Value -le 0){
        throw "读取设置或正常启动绘制异常 $job"
    }
    $screen=[double]$sample.Groups[4].Value
    $bound=[int]$sample.Groups[6].Value
    if($cap -gt 0 -and $cap -ne $bound){throw "手动帧率没有保留 $job"}
    if($job -eq 'auto' -and $screen -ge 24 -and [Math]::Abs($screen-$bound) -gt .51){throw '跟随屏幕时钟异常'}
    if(!$full -and $sample.Groups[1].Value -notin '1280x720','1920x1080','2560x1440'){throw '窗口开局异常'}
    if(!$prior -and (Test-Path -LiteralPath $config)){throw '默认启动时意外写入配置'}
    if($prior -and (Get-FileHash -LiteralPath $config).Hash -cne $prior){throw '读取改变了已存设置'}
    $landing=[regex]::Match($text,'(?m)^DISPLAY_LAND_OK flight_ms=([.\d]+) touch_frame_ms=([.\d]+) frames=(\d+) p95_ms=([.\d]+) max_ms=([.\d]+) playing=True')
    if(!$landing.Success -or [double]$landing.Groups[1].Value -le 0 -or [double]$landing.Groups[2].Value -le 0 -or
        [int]$landing.Groups[3].Value -lt 2 -or [double]$landing.Groups[4].Value -le 0 -or
        [double]$landing.Groups[5].Value -lt [double]$landing.Groups[2].Value){throw "未能从开场进入地表 $job"}
    $evidence+="profile=$job "+$sample.Value
    $evidence+="profile=$job "+$landing.Value
}
$evidence+="DISPLAY_BOOT_OK cases=$($cases.Count) preserved=True"
$evidence|Set-Content -LiteralPath "$trial\display-results.txt" -Encoding utf8
if(!$Source -and !$Quick){
    if((Get-FileHash -LiteralPath $archive).Hash -cne $hash){throw '测试期间版本变动'}
    Copy-Item -LiteralPath "$trial\display-results.txt" -Destination "$Reports\$tag-重启画面.txt"
}
$evidence[-1]
