# The first 288 frames of Main.ChartFilm are shared by both versions.
# The old capture comes from an isolated copy of 9352a11 with only the camera test added.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Env.ps1"
$before = Get-Content "$Local\Star-before.log" -Raw
$after = Get-Content "$Reports\星系版-演示记录.txt" -Raw
if (!$before.Contains('COMPARISON_OK 288') -or !$after.Contains('SYSTEM_FILM_OK  576 frames')) {
    throw 'Need both complete captures.'
}
$probes = [regex]::Matches($before,'SYSTEM_SHOT \d+ clock=\d+ camera=\([^)]*\) body=\d+')
if ($probes.Count -ne 5) { throw 'Incomplete comparison record.' }
foreach ($step in $probes) {
    if (!$after.Contains($step.Value)) { throw "Input sequence differs at $step." }
}
Push-Location -LiteralPath $Root
try {
    $labels = "drawtext=fontfile='Client/NotoSansSC-VF.ttf':fontsize=26:y=24"
    $filter = @(
        "[0:v]scale=928:522:flags=lanczos,setsar=1[l];[1:v]scale=928:522:flags=lanczos,setsar=1[r];"
        "[l]pad=1920:620:24:74:color=0x080f19[base];[base][r]overlay=968:74:shortest=1,"
        "drawbox=x=24:y=22:w=4:h=30:c=0x8193a9:t=fill,drawbox=x=968:y=22:w=4:h=30:c=0x6be3d6:t=fill,"
        "$labels" + ":x=44:text='0.9.1    轨道版':fontcolor=0xb5c4d4,"
        "$labels" + ":x=988:text='0.9.2    星系版':fontcolor=0x84ecdc,"
        "drawtext=fontfile='Client/NotoSansSC-VF.ttf':fontsize=20:x=w-tw-30:y=28:text='相同模拟时间与拖动操作':fontcolor=0x9eafc2"
    ) -join ''
    $movie = "$Reports\星系版-同步对比.mp4"
    & ffmpeg.exe -nostdin -hide_banner -loglevel error -y -filter_complex_threads 2 -framerate 24 -i "$Local\Star-before\chart-%03d.jpg" -framerate 24 -i "$Local\film-system\chart-%03d.jpg" -filter_complex $filter -frames:v 288 -an -c:v libx264 -threads 3 -preset fast -crf 15 -pix_fmt yuv420p -movflags +faststart $movie
    if ($LASTEXITCODE) { throw 'Encoding failed.' }
    $before.TrimEnd() | Set-Content "$Reports\星系版-对比基线.txt" -Encoding utf8
} finally { Pop-Location }
