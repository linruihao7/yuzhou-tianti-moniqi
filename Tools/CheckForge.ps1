#requires -Version 7
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
. "$PSScriptRoot\ChapterEdition.ps1"
$tag='锻星版'
$zip=Join-Path $Root "Builds\白湾寒潮-$tag-win64.zip"
$sha=(Get-FileHash $zip).Hash
if(!(Get-Content "$Reports\$tag-SHA256.txt" -Raw).StartsWith($sha)){throw '发行包与校验单不一致'}
$dir=Join-Path $Reports "$tag-工业核账"
if(Test-Path $dir){$dir=Join-Path $Local ('工业核账-'+[guid]::NewGuid().ToString('N'))}
Push-Location -LiteralPath $Root
try{
    Invoke-CosmosDotnet build Tools/ForgeProof/ForgeProof.csproj -c Release "-p:Edition=$tag" '-t:Rebuild' -v q
    $files='Tools\ForgeProof\bin\Release\net8.0'
    if((Get-FileHash "$files\Cosmos.Core.dll").Hash -ne (Get-FileHash "Builds\白湾寒潮-$tag\data_Cosmos_windows_x86_64\Cosmos.Core.dll").Hash){throw '程序集不一致'}
    New-Item -ItemType Directory -Path $dir |Out-Null
    "ZIP $sha"|Set-Content "$dir\报告.txt"
    Invoke-CosmosDotnet "$files\ForgeProof.dll" $dir |Tee-Object -FilePath "$dir\报告.txt" -Append
    if(!(Get-Content "$dir\报告.txt" -Raw).Contains('FORGE_PROOF_OK')){throw '核账未完成'}
    Write-Host "证据 $dir"
}finally{Pop-Location}
