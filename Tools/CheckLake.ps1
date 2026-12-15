#requires -Version 7
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
$tag='湖岸版'
$sha=(Get-FileHash -LiteralPath "$Root\Builds\白湾寒潮-$tag-win64.zip").Hash
if(!(Get-Content -LiteralPath "$Reports\$tag-SHA256.txt" -Raw).StartsWith($sha)){throw '发行版指纹有误'}
$work=Join-Path $Local ('lake-ledger-'+[guid]::NewGuid().ToString('N'))
$dir=Join-Path $Reports "$tag-发行核账"
if(Test-Path $dir){$dir=Join-Path $work '重复核账'}
New-Item -ItemType Directory -Path $work,$dir|Out-Null
$test="$Local\$tag-档案核对"
$engine="$Root\Builds\白湾寒潮-$tag\data_Cosmos_windows_x86_64\Cosmos.Core.dll"
foreach($file in 'Tests.dll','Tests.deps.json','Tests.runtimeconfig.json'){
    Copy-Item -LiteralPath "$test\$file" -Destination $work
}
Copy-Item -LiteralPath $engine -Destination $work
$core=(Get-FileHash "$work\Cosmos.Core.dll").Hash
if($core -ne (Get-FileHash $engine).Hash){throw '发行内核装载不一致'}
$log="$dir\报告.txt"
"ZIP $sha","CORE $core","TEST $((Get-FileHash "$work\Tests.dll").Hash)"|Set-Content -Encoding utf8 $log
Invoke-CosmosDotnet "$work\Tests.dll" --lake-logic "$dir\地区台账"|Tee-Object -FilePath $log -Append
Invoke-CosmosDotnet "$work\Tests.dll" --lake-archive "$dir\历史复核"|Tee-Object -FilePath $log -Append
if(!(Get-Content -Raw $log).Contains('LAKE_ARCHIVE_OK')){throw '湖岸档案检查未结束'}
foreach($file in Get-ChildItem "$dir\地区台账" -Filter *.csv){
    if((Get-FileHash $file.FullName).Hash -ne (Get-FileHash "$Reports\$tag-地区台账\$($file.Name)").Hash){throw $file.Name}
}
foreach($file in '三线终点.csv','逐年重演.csv','自然开局.csv'){
    if((Get-FileHash "$dir\历史复核\$file").Hash -ne (Get-FileHash "$Reports\$tag-历史复核\$file").Hash){throw $file}
}
"LAKE_CROSSCHECK_OK core=$core tables=16"|Tee-Object -FilePath $log -Append
