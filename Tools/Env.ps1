$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot
$Kit = if ($env:COSMOS_KIT) { $env:COSMOS_KIT } else { 'I:\Apps\Godot\CosmosKit' }
$Mono = Join-Path $Kit 'Godot_v4.5.1-stable_mono_win64'
$Godot = Join-Path $Mono 'Godot_v4.5.1-stable_mono_win64.exe'
$env:COSMOS_NUPKGS = Join-Path $Mono 'GodotSharp\Tools\nupkgs'
$env:DOTNET_ROOT = Join-Path $Kit 'sdk'
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
$env:DOTNET_CLI_HOME = Join-Path $Root '.local\dotnet'
$env:NUGET_PACKAGES = Join-Path $Root '.local\packages'
$env:APPDATA = Join-Path $Root '.local\Roaming'
$env:LOCALAPPDATA = Join-Path $Root '.local\Local'
$env:NUGET_HTTP_CACHE_PATH = Join-Path $Root '.local\nuget-cache'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
$env:DOTNET_PROCESSOR_COUNT = '4'
$env:UseSharedCompilation = 'false'
$Dotnet = Join-Path $env:DOTNET_ROOT 'dotnet.exe'
$Client = Join-Path $Root 'Client'
$Build = Join-Path $Root 'Builds\白湾寒潮-M8'
$Reports = Join-Path $Root 'Reports'
$Local = Join-Path $Root '.local'
New-Item -ItemType Directory -Path $Local,$env:APPDATA,$env:LOCALAPPDATA -Force | Out-Null
function Invoke-CosmosDotnet {
    & $Dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE)" }
}
function Invoke-CosmosHeadless {
    param([string] $Exe, [string[]] $Parameters, [string] $Name, [int] $Timeout = 120)
    $log = Join-Path $Local "$Name.log"
    $out = Join-Path $Local "$Name.stdout"
    $err = Join-Path $Local "$Name.stderr"
    $argv = @('--headless', '--audio-driver', 'Dummy', '--single-threaded-scene', '--max-fps', '60', '--log-file', $log) + $Parameters
    $a = ($argv | ForEach-Object { '"' + $_ + '"' }) -join ' '
    $p = Start-Process -FilePath $Exe -ArgumentList $a -WorkingDirectory (Split-Path $Exe) -RedirectStandardOutput $out -RedirectStandardError $err -PassThru -WindowStyle Hidden
    if (-not $p.WaitForExit($Timeout * 1000)) { $p.Kill(); throw "Timeout: $Name" }
    $body = (Get-Content -LiteralPath $out,$err -Encoding utf8 -ErrorAction SilentlyContinue) -join [Environment]::NewLine
    Write-Host $body
    if ($p.ExitCode -ne 0 -or $body -match '(?im)^\s*(?:SCRIPT )?ERROR:|Unhandled exception|^\s*Exception:') { throw "$Name failed ($($p.ExitCode))" }
}
