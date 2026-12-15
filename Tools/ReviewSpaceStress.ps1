#requires -Version 7
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
$trial=Join-Path $Local ('array-lab-'+[guid]::NewGuid().ToString('N').Substring(0,9))
$env:APPDATA="$trial\profile";$env:LOCALAPPDATA="$trial\local"
. "$PSScriptRoot\ChapterEdition.ps1"
$tag=(Get-CosmosEdition).Name
$zip=Join-Path $Root "Builds\白湾寒潮-$tag-win64.zip"
$hash=(Get-FileHash $zip).Hash
$dest=Join-Path $Reports ("$tag-实机\"+$hash.Substring(0,10)+"\Stress")
if(Test-Path $dest){$dest="$trial\repeat"}
New-Item -ItemType Directory -Path "$trial\Client","$trial\Core",$env:APPDATA,$env:LOCALAPPDATA,$dest|Out-Null
foreach($d in 'Client','Core'){
    Get-ChildItem -LiteralPath "$Root\$d" -File | Copy-Item -Destination "$trial\$d"
}
Copy-Item -LiteralPath "$PSScriptRoot\SpaceProof\ArrayStress.cs" -Destination "$trial\Client"
$f="$trial\Client\Main.VistaChecks.cs"
$src=Get-Content -LiteralPath $f -Raw
$source=$src.Replace('await SpaceReview(folder,args.Contains("--speed"))','await SpaceArrayBench(folder)')
if($src -eq $source){throw 'Private entry changed'}
Set-Content -LiteralPath $f -Value $source -Encoding utf8
Write-Host "ARRAY_LAB $trial"
Invoke-CosmosDotnet build "$trial\Client\Cosmos.csproj" -c Debug --verbosity quiet
Invoke-CosmosHeadless $Godot @('--path',"$trial\Client",'--import') ('array-import-'+(Split-Path $trial -Leaf))
$log="$dest\engine.log"
$opts=@('--path',"$trial\Client",'--audio-driver','Dummy','--resolution','3840x2160','--disable-vsync','--max-fps','240','--log-file',$log,'--','--frames',$dest,'--vista','--space-review','--haven-check')
try{ & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $Godot -Arguments $opts -Timeout 300 }
finally{if(Test-Path $log){Get-Content $log -Tail 8}}
$text=Get-Content $log -Raw
if($text -match 'ERROR:|VERIFY_FAILED|instances leaked|Unhandled exception' -or !$text.Contains('VISTA_FRAMES_OK') -or !$text.Contains("ARRAY_STRESS_OK")){throw '后台阵列压力检查失败'}
"Source snapshot only, Debug, reference release $hash",($text -split '\r?\n'|Where-Object {$_ -match '^ARRAY_|^RENDER|^OpenGL|^VISTA_FRAMES_OK'})|Set-Content "$dest\验证.txt" -Encoding utf8
