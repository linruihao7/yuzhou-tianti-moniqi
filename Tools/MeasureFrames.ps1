#requires -Version 7
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
$zip = "$Build-win64.zip"
$hash = (Get-FileHash -LiteralPath $zip).Hash
if (!(Get-Content "$Reports\M8-SHA256.txt" -Raw).StartsWith($hash)) {throw '校验失败'}
$trial = Join-Path $Local ("M8-QA05-" + [guid]::NewGuid().ToString('N').Substring(0,10))
Expand-Archive -LiteralPath $zip -DestinationPath $trial
$log = Join-Path $trial 'frames.log'
$exe = Join-Path $trial '白湾寒潮-M8\白湾寒潮.exe'
$env:APPDATA = Join-Path $trial 'profile'
New-Item -ItemType Directory -Path $env:APPDATA | Out-Null
$env:PATH = $env:PATH.Replace("$env:DOTNET_ROOT;", '')
$env:DOTNET_ROOT = $null
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$args5 = @('--audio-driver','Dummy','--resolution','1920x1080','--max-fps','48','--log-file',$log,'--','--verify','--qa05',$trial)
Write-Output "隐桌面 QA05  $trial"
& "$PSScriptRoot\RenderOffscreen.ps1" -Exe $exe -Arguments $args5 -Timeout 720
$body = Get-Content $log -Raw
if ($body -notmatch '(?m)^QA05_OK ' -or $body -match 'ERROR:|VERIFY_FAILED|instances leaked') {throw "QA05 帧测试未达标 $log"}
$rows = Import-Csv -LiteralPath "$trial\frames.csv"
$times = [double[]]$rows.frame_ms
[Array]::Sort($times)
$p95 = $times[[int][Math]::Ceiling(.95 * $times.Count) - 1]
$pauses = @($rows | Where-Object { [double]$_.pause_ms -gt 0 })
$peak = ($pauses | Measure-Object -Property pause_ms -Maximum).Maximum
if ([double]$rows[-1].elapsed_ms -lt 600000 -or $times.Count -ne [int]$rows[-1].frame -or
    $p95 -gt 33 -or $peak -ge 200 -or $pauses.Count -lt 60 -or [int]$rows[-1].zoom_steps -lt 2399) {throw 'QA05 原始数据复核失败'}
if ($hash -ne (Get-FileHash -LiteralPath $zip).Hash) {throw '测试期间包已更改'}
Copy-Item -LiteralPath "$trial\frames.csv" -Destination "$Reports\M8-QA05-逐帧.csv"
@("M8 0.8.0  SHA256 $hash","远汐来信 20261212，48 FPS 上限，1920×1080，私有桌面。按每秒四次缩放，每十秒切换暂停。","帧间隔取单调时钟，相邻逻辑帧之差。暂停耗时从按键到绘制完成。",$body.Trim(),"复算  frames=$($times.Count)  p95_ms=$p95  pauses=$($pauses.Count)  worst_pause_ms=$peak") |
    Tee-Object -FilePath "$Reports\M8-QA05.txt"
