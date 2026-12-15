#requires -Version 7.0
# 先用 Tests --qa04 生成受损白湾档，再传入同次 M8 构建产生的 --write-pair 目录。
# -CheckOnly 不运行客户端，不写验收报告。正式检查只调用抽取后的 M7 无画面程序。
param(
    [Parameter(Mandatory)][string] $BrokenDir,
    [Parameter(Mandatory)][string] $PairDir,
    [switch] $CheckOnly
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$broken = (Get-Item -LiteralPath $BrokenDir).FullName
$handoff = (Get-Item -LiteralPath $PairDir).FullName
$stableZip = Join-Path $project 'Builds\白湾寒潮-M7-win64.zip'
$stableHash = '49F5C1EBE382C0A96F38B4F49ABCFC068D5FDAB6A97D809D72959A5A3AA40594'
$manifest = (Get-Content -LiteralPath "$project\Reports\M7-SHA256.txt" -Raw -Encoding utf8).Trim()
if ($manifest -cne "$stableHash  白湾寒潮-M7-win64.zip" -or
    (Get-FileHash -LiteralPath $stableZip -Algorithm SHA256).Hash -cne $stableHash) {
    throw 'M7 压缩包或校验记录与稳定版本不一致，停止回滚检查。'
}
$sessionName = '回滚演练-M8-' + [guid]::NewGuid().ToString('N').Substring(0,10)
$session = Join-Path $project ".local\$sessionName"
$prior = Join-Path $session '白湾寒潮-M7'
$testWinter = Join-Path $session '白湾恢复副本'
$testPair = Join-Path $session '跨版本读档副本'
$report = [System.Collections.Generic.List[string]]::new()
$inputs = [System.Collections.Generic.List[object]]::new()
$report.Add('M8 → M7　白湾恢复与八份跨版本存档验证')
$report.Add("M7 0.7.0 规则 M7.1 格式 4　SHA-256 $stableHash")
$report.Add("输入目录名  $(Split-Path $broken -Leaf)  $(Split-Path $handoff -Leaf)")
$report.Add("工作副本  .local\$sessionName")

function Copy-CosmosRollbackFile([string] $Source, [string] $Destination, [string] $Label) {
    $item = Get-Item -LiteralPath $Source
    if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "仅接收常规测试档案 $Source"
    }
    $fingerprint = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash
    [IO.Directory]::CreateDirectory($Destination) | Out-Null
    $copy = Join-Path $Destination $item.Name
    [IO.File]::Copy($item.FullName, $copy, $false)
    $inputs.Add([pscustomobject]@{ Path = $item.FullName; Copy = $copy; Hash = $fingerprint })
    $report.Add("$Label  $($item.Name)  $fingerprint")
}

function Confirm-CosmosRollbackFiles {
    foreach ($file in $inputs) {
        if ((Get-FileHash -LiteralPath $file.Path).Hash -cne $file.Hash -or
            (Get-FileHash -LiteralPath $file.Copy).Hash -cne $file.Hash) {
            throw "回滚检查发现档案变化 $($file.Path)"
        }
    }
}

function Test-CosmosRollbackWinter {
    # 不引用工程内的 Debug/Release 产物。独立程序集上下文只从已核对的 M7 包加载游戏代码。
    $data = Join-Path $prior 'data_Cosmos_windows_x86_64'
    $context = [System.Runtime.Loader.AssemblyLoadContext]::new($sessionName, $true)
    try {
        $core = $context.LoadFromAssemblyPath((Join-Path $data 'Cosmos.Core.dll'))
        $null = $context.LoadFromAssemblyPath((Join-Path $data 'GodotSharp.dll'))
        $client = $context.LoadFromAssemblyPath((Join-Path $data 'Cosmos.dll'))
        foreach ($assembly in $core, $client) {
            $report.Add("M7  $(Split-Path $assembly.Location -Leaf)  $((Get-FileHash -LiteralPath $assembly.Location).Hash)")
        }
        $store = [Activator]::CreateInstance($core.GetType('Cosmos.Core.SaveStore', $true), @([string]$testWinter))
        $slots = $store.List()
        $invalid = $slots | Where-Object { !$_.IsBackup }
        $valid = $slots | Where-Object IsBackup
        if ($slots.Count -ne 2 -or $invalid.Valid -or !$invalid.Error.Contains('备份') -or !$valid.Valid -or
            $valid.Id -ne $invalid.Id -or $valid.Name -cne '白湾·分歧前' -or $valid.Seconds -ne 0 -or
            $valid.OpeningRadius -ne 1.08) {
            throw 'M7 未识别截断的白湾主档及对应备份。请使用 Tests --qa04 创建的样本。'
        }
        $world = $store.Load($valid)
        $year = $world.FinishYear()
        $bay = $year.Rows | Where-Object { $_.CivId -eq 0 -and $_.RegionId -eq 0 }
        $book = [Activator]::CreateInstance($client.GetType('Chronicle', $true), @($world))
        $digest = $world.Digest()
        if ($year.Year -ne 1 -or $bay.Harvest -ne 42 -or $bay.Shortage -ne 34 -or $bay.Outgoing -ne 240 -or
            $digest -cne '177A5A90EBC855241BF23AC05DF55DC3FBB77DA7CCF8BD7C8D06A24FF8E6DE24') {
            throw 'M7 备份续跑一年与白湾 B 基线不一致。'
        }
        $keys = 'E11','E06','E05','E04','E03','W02'
        $kinds = 'Arrive','Migrate','Shortage','Harvest','Cold','Orbit'
        for ($i = 0; $i -lt $keys.Count; $i++) {
            $entry = $book.Keys[$keys[$i]]
            if ($entry.Kind -cne $kinds[$i] -or
                ($i + 1 -lt $keys.Count -and $entry.Before.Target.Key -cnotcontains $keys[$i+1])) {
                throw "M7 编年史因果链断开 $($keys[$i])"
            }
        }
        if ($book.Keys['E06'].Area -ne 0 -or $book.Keys['E11'].Area -ne 4) { throw '白湾到南谷的定位不符。' }
        $report.Add("M7 主档提示  $($invalid.Error)")
        $report.Add("M7 编年史  E11 南谷接纳 ← E06 白湾迁出 ← E05 缺口 ← E04 收成 ← E03 寒潮 ← W02 调轨")
        $report.Add("M8_ROLLBACK_WINTER_OK  year=1  harvest=42  shortage=34  migrated=240  entries=$($book.Entries.Count)  digest=$digest")
    } finally {
        $context.Unload()
    }
}

[IO.Directory]::CreateDirectory($session) | Out-Null
[IO.Compression.ZipFile]::ExtractToDirectory($stableZip, $session)
$backups = @(Get-ChildItem -LiteralPath $broken -File | Where-Object Name -CMatch '^[0-9a-f]{32}\.json\.bak$')
if ($backups.Count -ne 1) { throw '白湾损坏档测试目录应只有一份匹配备份。' }
Copy-CosmosRollbackFile $backups[0].FullName $testWinter '白湾备份'
Copy-CosmosRollbackFile ($backups[0].FullName.Substring(0, $backups[0].FullName.Length - 4)) $testWinter '白湾主档'
foreach ($group in '', '原初星海', '双城合作', '远汐来信') {
    $from = Join-Path $handoff $group
    $to = Join-Path $testPair $group
    $pair = @(Get-ChildItem -LiteralPath $from -File | Where-Object Name -CMatch '^[0-9a-f]{32}\.json$' | Sort-Object Name)
    if ($pair.Count -ne 2) { throw "跨进程样档数量有误 $from" }
    foreach ($item in $pair) {
        $label = if ($group) { $group } else { '白湾对照' }
        Copy-CosmosRollbackFile $item.FullName $to $label
    }
}

Confirm-CosmosRollbackFiles
Test-CosmosRollbackWinter
Confirm-CosmosRollbackFiles
if ($CheckOnly) {
    $report
    Write-Output '仅读取稳定包内核与编年史。未启动客户端，未写正式报告。'
    return
}

# 隔离本次进程环境、日志及存档。即使上层已经加载 Env.ps1 也不会使用其测试目录。
$previous = @{}
foreach ($name in 'COSMOS_NUPKGS','DOTNET_ROOT','PATH','DOTNET_CLI_HOME','NUGET_PACKAGES','APPDATA','LOCALAPPDATA',
    'NUGET_HTTP_CACHE_PATH','DOTNET_NOLOGO','DOTNET_CLI_TELEMETRY_OPTOUT','DOTNET_SKIP_FIRST_TIME_EXPERIENCE',
    'DOTNET_GENERATE_ASPNET_CERTIFICATE','DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE','DOTNET_PROCESSOR_COUNT','UseSharedCompilation') {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name)
}
try {
    . "$PSScriptRoot\Env.ps1"
    $Local = $session
    $env:APPDATA = Join-Path $session 'Roaming'
    $env:LOCALAPPDATA = Join-Path $session 'Local'
    [IO.Directory]::CreateDirectory($env:APPDATA) | Out-Null
    [IO.Directory]::CreateDirectory($env:LOCALAPPDATA) | Out-Null
    Invoke-CosmosHeadless (Join-Path $prior '白湾寒潮.exe') @(
        '--quit-after','360','--','--verify','--probe',$session,'--read-pair',$testPair
    ) 'm7-rollback'
} finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name]) }
    Confirm-CosmosRollbackFiles
}
$log = Get-Content -LiteralPath "$session\m7-rollback.log" -Encoding utf8
$baseline = Get-Content -LiteralPath "$project\Reports\M7-客户端验证.txt" -Encoding utf8
foreach ($tag in 'COSMOS_READY','PROBE_OK','M3_SLICE_OK','M4_HANDOFF_READ','M4_ARCHIVE_OK','M5_HANDOFF_READ',
    'M6_HANDOFF_READ','M7_HANDOFF_READ','M7_RADIO_OK','COSMOS_VERIFY_OK') {
    $expected = @($baseline | Where-Object { $_.StartsWith("$tag ") } | Select-Object -Unique)
    $actual = @($log | Where-Object { $_.StartsWith("$tag ") })
    if ($expected.Count -ne 1 -or $actual.Count -ne 1 -or $actual[0] -cne $expected[0]) {
        throw "M7 客户端复测与已归档的回放或跨进程结果不一致 $tag"
    }
    $report.Add($actual[0])
}
$report.Add('M8_ROLLBACK_OK  m7=0.7.0  handoff=8  sources_unchanged=10  copies_unchanged=10  audio=Dummy  display=headless')
$report | Set-Content -Encoding utf8 -LiteralPath "$project\Reports\M8-回滚.txt"
Write-Output $report[-1]
