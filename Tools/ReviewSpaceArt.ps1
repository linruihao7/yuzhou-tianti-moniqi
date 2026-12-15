#requires -Version 7
param([string]$Mode,[switch]$FromSource,[string[]]$Scenes)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
. "$PSScriptRoot\ChapterEdition.ps1"
$edition=Get-CosmosEdition
$tag=$edition.Name
$trial=Join-Path $Local ('space-check-'+[guid]::NewGuid().ToString('N').Substring(0,9))
$env:APPDATA="$trial\profile";$env:LOCALAPPDATA="$trial\local"
New-Item -ItemType Directory -Path $trial,$env:APPDATA,$env:LOCALAPPDATA|Out-Null
Write-Host "SPACE_CHECK $trial"
$opts=@()
if($FromSource){
    Invoke-CosmosDotnet build Client/Cosmos.csproj -c Debug --verbosity quiet
    $program=$Godot
    $opts=@('--path',$Client)
    $hash='working'
    $out=$trial
}else{
    $zip=Join-Path $Root "Builds\白湾寒潮-$tag-win64.zip"
    $hash=(Get-FileHash -LiteralPath $zip).Hash
    if(!(Get-Content "$Reports\$tag-SHA256.txt" -Raw).StartsWith($hash)){throw 'ZIP 校验值不符'}
    Expand-Archive -LiteralPath $zip -DestinationPath $trial
    $program=Join-Path $trial "白湾寒潮-$tag\白湾寒潮.exe"
    $env:PATH=$env:PATH.Replace("$env:DOTNET_ROOT;",'')
    $env:DOTNET_ROOT=$null
    $env:DOTNET_MULTILEVEL_LOOKUP='0'
    $out=Join-Path $Reports ("$tag-实机\"+$hash.Substring(0,10))
}
$modeSize=if($Mode -in 'Speed','Uhd'){'3840x2160'}elseif($Mode -eq 'Check'){'1920x1080'}else{'1280x720'}
$speed=$Mode -eq 'Speed'
if(!$Scenes){$Scenes=if($speed){'space','haven','station','forge'}else{'space','haven','station','forge','survey','ice','weather'}}
foreach($scene in $Scenes){
    if($scene -notin 'space','haven','station','forge','survey','ice','weather','chapter'){throw 'unknown scene'}
    $dest="$out\$Mode\$scene"
    if(Test-Path -LiteralPath $dest){$dest="$trial\repeat\$scene"}
    New-Item -ItemType Directory -Path $dest -Force|Out-Null
    $log="$dest\engine.log"
    $arguments=$opts+@('--audio-driver','Dummy','--resolution',$modeSize,'--disable-vsync','--max-fps',$(if($speed){'240'}else{'60'}),'--log-file',$log,'--','--frames',$dest,'--vista')
    if(!$speed -and $scene -in 'space','haven','forge','station','survey','ice'){$arguments+='--finish-pairs'}
    if($scene -eq 'space'){
        $arguments+=@('--space-review','--haven-check')
        if($speed){$arguments+='--speed'}
    }else{
        if($scene -eq 'chapter'){$arguments+='--chaptercheck'}else{$arguments+="--$scene-check"}
        if($speed){$arguments+="--$scene-speed"}
    }
    Write-Host "PRIVATE $log"
    try{ & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $arguments -Timeout 480 }
    finally{if(Test-Path $log){Get-Content -LiteralPath $log -Tail 6}}
    $body=Get-Content -LiteralPath $log -Raw
    $expected=if($scene -eq 'chapter'){'CHAPTER_CHECK_OK '}else{$scene.ToUpperInvariant()+'_OK '}
    if($body -match 'ERROR:|VERIFY_FAILED|instances leaked|Unhandled exception' -or !$body.Contains('VISTA_FRAMES_OK') -or
        !$body.Contains($expected) -or !$body.Contains("COSMOS_READY $($edition.Version)") -or !$body.Contains("($($modeSize.Replace('x',', ')))")){
        throw "后台渲染未通过 $scene $modeSize"
    }
    "SHA256 $hash","Mode $Mode $modeSize","Version $($edition.Version)","Scene $scene",($body -split '\r?\n'|Where-Object {$_ -match '^(OpenGL|RENDER|SPACE_|[A-Z]+_(OK|FPS|PERF|BENCH)|VISTA_FRAMES_OK)'})|Set-Content -LiteralPath "$dest\验证.txt" -Encoding utf8
}
Write-Host "SPACE_REVIEW_PASS $Mode $hash"
