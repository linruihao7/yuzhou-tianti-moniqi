# Run the actual exported game on a private desktop. Each run has its own
# unpacked copy, log and frame trace. Do not launch on the interactive desktop.
[CmdletBinding()]
param([switch] $Bay, [switch] $Short, [ValidateRange(0,17)] [int] $Chapter=0, [switch] $Frontier,[switch] $Expanded)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\Resume.ps1" -CheckOnly
. "$PSScriptRoot\Env.ps1"

. "$PSScriptRoot\ChapterEdition.ps1"
$edition = if($Frontier){[pscustomobject]@{Name='拓荒版';Version='0.9.13'}}else{Get-CosmosEdition $Chapter}
if($Expanded -and ($Bay -or $Frontier -or $edition.Number -notin 7,15,16,17)){throw '三颗恒星独立预设适用于远航、旋城、湖岸及重光版'}
$tag=$edition.Name
$zip = Join-Path $Root "Builds\白湾寒潮-$tag-win64.zip"
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
if (!(Get-Content "$Reports\$tag-SHA256.txt" -Raw).StartsWith($hash)) { throw 'Archive checksum mismatch' }
$run = Join-Path $Local ("地表实测-" + [guid]::NewGuid().ToString('N').Substring(0,10))
$folder = Join-Path $run 'frames'
$log = Join-Path $run 'runtime.log'
Expand-Archive -LiteralPath $zip -DestinationPath $run
if((Get-FileHash -LiteralPath $zip).Hash -ne $hash){throw '解压时发行包发生改变'}
$env:APPDATA=Join-Path $run 'profile'
$env:LOCALAPPDATA=Join-Path $run 'local'
New-Item -ItemType Directory -Path $env:APPDATA,$env:LOCALAPPDATA|Out-Null
$program = Join-Path $run "白湾寒潮-$tag\白湾寒潮.exe"
$env:PATH = $env:PATH.Replace("$env:DOTNET_ROOT;", '')
$env:DOTNET_ROOT = $null
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$opts = @('--audio-driver','Dummy','--resolution','1920x1080','--max-fps','60','--log-file',$log,'--','--frames',$folder,'--vista')
$opts += if ($Short) { '--pace-short' } else { '--pace' }
if ($Bay) { $opts += '--pace-bay' }
if ($Expanded) { $opts += '--pace-expanded' }
$timeout = if ($Short) { 110 } else { 780 }
$scenario = if ($Expanded) { '三星六文明' } elseif ($Bay) { '白湾双城' } else { '远汐双文明' }
$duration = if ($Short) { '30s' } else { '600s' }
$out = Join-Path $Reports "$tag-$scenario-$duration"
Write-Host "LOG $log"
try {
    & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $program -Arguments $opts -Timeout $timeout
} finally {
    if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 6 }
}
$body = Get-Content -LiteralPath $log -Raw -Encoding utf8
$marker = if ($Short) { 'PACE_SMOKE' } else { 'PACE_OK' }
if (!$body.Contains($marker) -or !$body.Contains('replay_equal=True') -or
    !$body.Contains('VISTA_FRAMES_OK') -or $body -match 'ERROR:|VERIFY_FAILED|instances leaked|PACE_FAIL') {
    throw "Surface test failed. See $log"
}
if($Expanded -and (!$body.Contains('PACE_EXPANDED stars=3 districts=108') -or
    [regex]::Matches($body,'(?m)^PACE_SECTOR .*replay=True').Count -ne 3)){throw '三颗恒星在相同时间重演失败'}
Copy-Item -LiteralPath "$folder\frames.csv" -Destination "$out.csv"
"白湾寒潮 $($edition.Version)  $scenario  $duration  SHA256 $hash",$body.TrimEnd() | Set-Content -LiteralPath "$out.txt" -Encoding utf8
Write-Host "REPORT $out.txt"
