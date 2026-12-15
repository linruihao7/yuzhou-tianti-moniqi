$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Env.ps1"

$OutDir = Join-Path $Root 'Builds\演示视频'
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null

Write-Host '=== 1. Build Client (Debug) ==='
Invoke-CosmosDotnet build (Join-Path $Client 'Cosmos.csproj') -c Debug

$clips = @(
    @{ Id = 1; Raw = 'demo1.avi'; Final = '01-创世造陆与火山陨石灾变.mp4' },
    @{ Id = 2; Raw = 'demo2.avi'; Final = '02-多国建城与六大科幻飞升.mp4' },
    @{ Id = 3; Raw = 'demo3.avi'; Final = '03-海陆大战_叛乱分裂与狂暴混战.mp4' },
    @{ Id = 4; Raw = 'demo4.avi'; Final = '04-3D星系创世与地表太空无缝联动.mp4' }
)

foreach ($c in $clips) {
    $rawPath = Join-Path $Local $c.Raw
    $tmpMp4 = Join-Path $Local ("clip" + $c.Id + ".mp4")
    $finalPath = Join-Path $OutDir $c.Final
    Remove-Item -LiteralPath $rawPath, $tmpMp4, $finalPath -Force -ErrorAction SilentlyContinue

    Write-Host "=== Recording Clip $($c.Id): $($c.Final) ==="
    & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $Godot -Arguments @(
        '--path', $Client,
        '--resolution', '1600x900',
        '--fixed-fps', '30',
        '--write-movie', $rawPath,
        '--',
        '--sandbox-demo', "$($c.Id)"
    ) -Timeout 180

    if (!(Test-Path -LiteralPath $rawPath -PathType Leaf)) {
        throw "Movie file not produced: $rawPath"
    }

    Write-Host "=== Transcoding Clip $($c.Id) to H.264/AAC MP4 ==="
    & ffmpeg -y -hide_banner -loglevel error -i $rawPath `
        -c:v libx264 -preset medium -crf 19 -pix_fmt yuv420p `
        -c:a aac -b:a 128k -movflags +faststart $tmpMp4
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed for clip $($c.Id)" }

    Move-Item -LiteralPath $tmpMp4 -Destination $finalPath -Force
    Remove-Item -LiteralPath $rawPath -Force -ErrorAction SilentlyContinue

    $fi = Get-Item -LiteralPath $finalPath
    $dur = & ffprobe -v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 $finalPath
    $streams = & ffprobe -v error -show_entries stream=codec_type,codec_name,width,height -of compact=p=0:nk=1 $finalPath
    Write-Host ("OK: {0} ({1:N2} MB, {2:N1}s) [{3}]" -f $fi.Name, ($fi.Length / 1MB), [double]$dur, ($streams -join ' ; '))
}

Write-Host "DEMO_VIDEOS_OK -> $OutDir"
