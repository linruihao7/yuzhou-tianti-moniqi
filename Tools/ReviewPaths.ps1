#requires -Version 7
param([switch]$FromSource)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
. "$PSScriptRoot\ChapterEdition.ps1"
$edition=Get-CosmosEdition
$tag=$edition.Name
$trial=Join-Path $Local ('万象画面-'+[guid]::NewGuid().ToString('N').Substring(0,9))
New-Item -ItemType Directory -Path $trial|Out-Null
$opts=@()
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
}
$env:APPDATA=Join-Path $trial 'profile'
$env:LOCALAPPDATA=Join-Path $trial 'local'
New-Item -ItemType Directory -Path $env:APPDATA,$env:LOCALAPPDATA|Out-Null
$summary=@("$($edition.Version) / $($edition.Rules) $hash")
foreach($mode in '1280x720','1920x1080','3840x2160'){
    $frames=Join-Path $trial $mode
    $log=Join-Path $trial "$mode.log"
    $arguments=$opts+@('--audio-driver','Dummy','--resolution',$mode,'--max-fps','60','--log-file',$log,'--','--frames',$frames,'--vista','--pathscheck')
    Write-Output "PRIVATE $log"
    try{ & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $arguments -Timeout 180 }
    finally{ if(Test-Path $log){Get-Content $log -Tail 12} }
    $body=Get-Content $log -Raw
    if($body -match 'ERROR:|VERIFY_FAILED|instances leaked|Unhandled exception' -or !$body.Contains('VISTA_FRAMES_OK') -or
       !$body.Contains("PATH_VIEW_OK pixels=($($mode.Replace('x',', ')))") -or
       ($mode -eq '1280x720' -and !$body.Contains('ART_CHECK halls=6')) -or
       ($mode -eq '3840x2160' -and !$body.Contains('PATH_PERF cap=240'))){throw "私有桌面验证失败 $mode"}
    $summary+=Get-Content $log|Where-Object {$_ -match 'PATH_VIEW_OK|PATH_PERF|VISTA_FRAMES_OK|STYLE seed|ART_CHECK|FREIGHT kind'}
}
if(!$FromSource){$summary|Set-Content -Encoding utf8 "$Reports\$tag-画面复测.txt"}
