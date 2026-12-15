# 由 Build.ps1 和 Review.ps1 在加载 Env.ps1 后引用。独立试玩包不附答案、观察员表格或样档。
function Get-BlindTrialTask {
    $task = Join-Path $Root 'Docs\M7-独立试玩任务.txt'
    $lines = @(Get-Content -LiteralPath $task -Encoding utf8)
    $prompt = '进入「远汐来信」，找出信号从哪里发来，判断对方有没有回应，再找回一段较早的历史。'
    if ($lines.Count -ne 3 -or $lines[0] -cne '请先完整解压压缩包，打开「远汐来信」文件夹，双击「白湾寒潮.exe」。' -or
        $lines[1] -cne '' -or $lines[2] -cne $prompt) { throw '独立试玩任务须只含启动说明和原题。' }
    return $task
}

function Get-BlindTrialFiles {
    foreach ($file in Get-ChildItem -LiteralPath $Build -File -Recurse -Force) {
        $relative = [IO.Path]::GetRelativePath($Build, $file.FullName).Replace('\', '/')
        if ($relative -ceq '试玩说明.txt') { continue }
        if ($relative -cnotmatch '^(白湾寒潮\.(exe|pck)$|data_Cosmos_windows_x86_64/|Licenses/)') {
            throw "运行目录中有待核对的额外文件，未打入试玩包。$relative"
        }
        $relative
    }
}

function New-BlindTrial {
    $task = Get-BlindTrialTask
    $files = @(Get-BlindTrialFiles)
    $zip = Join-Path $Root 'Builds\远汐来信-T56-win64.zip'
    # 从正式包逐项读取，避免在正式目录中临时替换说明，也不混入上一次的解压文件。
    $stream = [IO.File]::Open($zip, [IO.FileMode]::Create, [IO.FileAccess]::Write)
    try {
        $archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create, $true, [Text.Encoding]::UTF8)
        try {
            foreach ($relative in $files) {
                $path = Join-Path $Build $relative
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $path, "远汐来信/$relative")
            }
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $task, '远汐来信/试玩任务.txt')
        } finally { $archive.Dispose() }
    } finally { $stream.Dispose() }
    $sha = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
    "$sha  远汐来信-T56-win64.zip" | Set-Content -LiteralPath "$Reports\M7-T56-SHA256.txt" -Encoding utf8
    Write-Host "T56 独立试玩包已生成  $zip  $sha"
}

function Test-BlindTrial {
    param([Parameter(Mandatory)][string] $PairDir, [Parameter(Mandatory)][string] $Expected)
    $zip = Join-Path $Root 'Builds\远汐来信-T56-win64.zip'
    $sha = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
    $manifest = Get-Content -LiteralPath "$Reports\M7-T56-SHA256.txt" -Encoding utf8 -Raw
    if ($manifest.Trim() -cne "$sha  远汐来信-T56-win64.zip") { throw '独立试玩包 SHA-256 不符。' }

    $task = Get-BlindTrialTask
    $files = @(Get-BlindTrialFiles)
    $name = 'T56-' + [guid]::NewGuid().ToString('N').Substring(0,10)
    $unpacked = Join-Path $Local $name
    Expand-Archive -LiteralPath $zip -DestinationPath $unpacked
    $folder = Join-Path $unpacked '远汐来信'
    $extracted = @(Get-ChildItem -LiteralPath $unpacked -File -Force -Recurse)
    if ($extracted.Count -ne ($files.Count + 1)) { throw '独立试玩包文件数量不符。' }
    foreach ($relative in $files) {
        $original = (Get-FileHash -LiteralPath (Join-Path $Build $relative) -Algorithm SHA256).Hash
        $actual = (Get-FileHash -LiteralPath (Join-Path $folder $relative) -Algorithm SHA256).Hash
        if ($original -cne $actual) { throw "独立试玩运行文件不一致  $relative" }
    }
    $instructions = Join-Path $folder '试玩任务.txt'
    if ((Get-FileHash -LiteralPath $task).Hash -cne (Get-FileHash -LiteralPath $instructions).Hash) {
        throw '独立试玩包内的题目不符。'
    }

    $program = Join-Path $folder '白湾寒潮.exe'
    Invoke-CosmosHeadless $program @('--quit-after','360','--','--verify','--probe',$unpacked,'--read-pair',$PairDir) $name
    $body = Get-Content -LiteralPath "$Local\$name.log" -Encoding utf8 -Raw
    Confirm-Slice $body
    if (!$body.Contains($Expected) -or !$body.Contains('COSMOS_VERIFY_OK') -or !$body.Contains('PROBE_OK') -or
        !$body.Contains('M7_RADIO_OK') -or !$body.Contains('M7_HANDOFF_READ') -or $body.Contains('ERROR:')) {
        throw '独立试玩包的历史摘要或跨进程存档验证失败。'
    }
    $line = "T56_PACKAGE_OK  runtime=$($files.Count)  task=1  sha256=$sha"
    @($line, '仅核对程序与题目，未计入真人试玩。', $body.TrimEnd()) |
        Set-Content -LiteralPath "$Reports\M7-T56-运行记录.txt" -Encoding utf8
    Write-Host $line
}
