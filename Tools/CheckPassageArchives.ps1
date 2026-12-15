#requires -Version 7
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot\Env.ps1"
. "$PSScriptRoot\ChapterEdition.ps1"
$edition=Get-CosmosEdition 7
$tag=$edition.Name
$archive=Join-Path $Root "Builds\白湾寒潮-$tag-win64.zip"
$hash=(Get-FileHash -LiteralPath $archive).Hash
if(!(Get-Content "$Reports\$tag-SHA256.txt" -Raw).StartsWith($hash)){throw '版本摘要不一致'}
$trial=Join-Path $Local ('档案接续-'+[guid]::NewGuid().ToString('N').Substring(0,10))
$program=Join-Path $PSScriptRoot 'ShelfProof\ShelfProof.csproj'
$bin=Join-Path $PSScriptRoot 'ShelfProof\bin\Release\net8.0'
$release=Join-Path $Root "Builds\白湾寒潮-$tag\data_Cosmos_windows_x86_64\Cosmos.Core.dll"
$assembly=(Get-FileHash -LiteralPath $release).Hash
$zip=[IO.Compression.ZipFile]::OpenRead($archive)
try{
    $stream=$zip.GetEntry("白湾寒潮-$tag/data_Cosmos_windows_x86_64/Cosmos.Core.dll").Open()
    try{
        if([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) -cne $assembly){
            throw '运行目录和压缩包内核不同'
        }
    }finally{$stream.Dispose()}
}finally{$zip.Dispose()}
Invoke-CosmosDotnet build $program -c Release '-t:Rebuild' "-p:Edition=$tag" --verbosity quiet
if((Get-FileHash "$bin\Cosmos.Core.dll").Hash -cne $assembly){throw '接续核对程序没有引用压缩包里的内核'}
$lines=@(Invoke-CosmosDotnet "$bin\ShelfProof.dll" $Root $trial)
$lines
if($lines[-1] -notmatch 'COMPATIBILITY_OK checked=251 imported=\d+ original_rules=\d+ replay=251 years=502 preserved=True' -or
    $lines[0] -cne "SHELF edition=$tag version=$($edition.Version) chapter=7 rules=$($edition.Rules)" -or
    $hash -cne (Get-FileHash $archive).Hash){throw '接续样本覆盖不足或版本变动'}
$rows=@(Import-Csv -LiteralPath "$trial\存档兼容.csv")
if($rows.Count -ne 251 -or @($rows|Where-Object { $_.原件未改 -ne 'True' -or $_.重演一致 -ne 'True' }).Count -gt 0){
    throw '原件发生变化或独立重演不符'
}
Copy-Item -LiteralPath "$trial\存档兼容.csv" -Destination "$Reports\$tag-存档兼容.csv"
@("$tag $($edition.Version)  SHA256 $hash","Core SHA256 $assembly",
    '格式 4 保留原规则，格式 5 至 10 的年初聚落档另建分支，年中保留原规则。格式 11 直接读取。',
    '只在项目隔离目录接续。新开分支核对旧年摘要、城镇与待处理命令。每个样档两次读回各推进两年，复核源文件和读取副本。',
    $lines) | ForEach-Object {$_} | Set-Content -Encoding utf8 -LiteralPath "$Reports\$tag-存档兼容.txt"
