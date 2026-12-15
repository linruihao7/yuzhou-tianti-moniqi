#requires -Version 7
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
$tag='重光版'
$sha=(Get-FileHash -LiteralPath "$Root\Builds\白湾寒潮-$tag-win64.zip").Hash
if(!(Get-Content -LiteralPath "$Reports\$tag-SHA256.txt" -Raw).StartsWith($sha)){throw '发行版指纹有误'}
$work=Join-Path $Local ('ember-ledger-'+[guid]::NewGuid().ToString('N'))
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
# Run the release test executable twice. Use the independently built core and then
# the exact exported DLL. Compare the deterministic tables, never elapsed timings.
$tables=0
foreach($key in 'logic','archive'){
    $type=if($key -eq 'logic'){'恒星台账'}else{'历史复核'}
    $expected="EMBER_$($key.ToUpperInvariant())_OK"
    $baseline="$dir\源码复算\$type"
    Invoke-CosmosDotnet "$test\Tests.dll" "--ember-$key" $baseline|Tee-Object -FilePath $log -Append
    Invoke-CosmosDotnet "$work\Tests.dll" "--ember-$key" "$dir\$type"|Tee-Object -FilePath $log -Append
    if(([regex]::Matches((Get-Content -LiteralPath $log -Raw),$expected)).Count -ne 2){throw "$type 不完整"}
    $names=if($key -eq 'logic'){
        Get-ChildItem -LiteralPath "$dir\$type" -Filter *.csv | Select-Object -ExpandProperty Name
    }else{'三线终点.csv','逐年重演.csv','自然开局.csv','千年边界.csv','千年纪事.csv'}
    foreach($name in $names){
        if((Get-FileHash "$dir\$type\$name").Hash -ne (Get-FileHash "$baseline\$name").Hash){throw "两次 $name 不一致"}
        $tables++
    }
}
"EMBER_CROSSCHECK_OK core=$core tables=$tables"|Tee-Object -FilePath $log -Append
