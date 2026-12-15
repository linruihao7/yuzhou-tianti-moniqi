#requires -Version 7
[CmdletBinding()]
param([int]$Chapter=0)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
. "$PSScriptRoot\ChapterEdition.ps1"
$release=Get-CosmosEdition $Chapter
$tag=$release.Name
$zip = "$Root\Builds\白湾寒潮-$tag-win64.zip"
$hash = (Get-FileHash -LiteralPath $zip).Hash
if (!(Get-Content "$Reports\$tag-SHA256.txt" -Raw).StartsWith($hash)) {throw '压缩包不匹配'}
$trial = Join-Path $Local ("$tag-存档压力-" + [guid]::NewGuid().ToString('N').Substring(0,10))
Expand-Archive -LiteralPath $zip -DestinationPath $trial
$log = Join-Path $trial 'archive.log'
$exe = Join-Path $trial "白湾寒潮-$tag\白湾寒潮.exe"
$inputLog = Join-Path $trial 'samples.log'
$tests = "$Local\$tag-档案核对\Tests.dll"
if(!(Test-Path -LiteralPath $tests)){$tests = "$Root\Tests\bin\Release\net8.0\Tests.dll"}
$broken = Join-Path $trial '坏档副本'
$large = Join-Path $trial '十万历史'
$frames = Join-Path $trial '帧'
Write-Output "隔离档案 $trial"
$env:APPDATA = Join-Path $trial 'profile'
New-Item -ItemType Directory -Path $env:APPDATA | Out-Null
Invoke-CosmosDotnet $tests --qa04 $broken | Set-Content $inputLog -Encoding utf8
$env:COSMOS_CHAPTER_ARCHIVE = $release.Number.ToString()
Invoke-CosmosDotnet $tests --qa06 $large | Add-Content $inputLog -Encoding utf8
$env:PATH = $env:PATH.Replace("$env:DOTNET_ROOT;", '')
$env:DOTNET_ROOT = $null
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$opts = @('--audio-driver','Dummy','--resolution','1920x1080','--max-fps','30','--log-file',$log,'--',
    '--frames',$frames,'--qa04',$broken,'--qa06',$large)
try {
    & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $exe -Arguments $opts -Timeout 150
} finally {
    if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 9 }
}
$body = Get-Content $log -Raw
if ($body -match 'ERROR:|VERIFY_FAILED|instances leaked') {throw '读档测试失败'}
$source = Get-Content $inputLog -Raw
$winter = [regex]::Match($source,'outgoing=240 digest=([A-F0-9]{64})').Groups[1].Value
$pair = [regex]::Match($source,'left_digest=([A-F0-9]{64})').Groups[1].Value
if (!$winter -or !$pair -or $body -notmatch "QA04_OK .* digest=$winter" -or
    $body -notmatch "QA06_OK .* digest=$pair" -or !$source.Contains('within_budget=True')) { throw '数据与客户端结果不符' }
$evidence = Join-Path $Reports "$tag-档案压力"
New-Item -ItemType Directory -Force -Path $evidence | Out-Null
foreach ($name in '坏档保护','恢复编年史','十万条历史') {
    Copy-Item -LiteralPath "$frames\$name.png" -Destination "$evidence\$name.png"
}
@("$tag $($release.Version)  SHA256 $hash","真实独立存档。客户端从确认按钮到下一次完成绘制计时。目录首次扫描单列。", $source.Trim(),$body.Trim()) |
    Set-Content "$Reports\$tag-QA04-QA06.txt" -Encoding utf8
