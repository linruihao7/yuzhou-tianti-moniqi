param([switch] $TestOnly, [switch] $Screenshots)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Env.ps1"

function Invoke-SandboxHeadless {
    param([string] $Exe, [string[]] $Parameters, [string] $Name, [int] $Timeout = 120)
    $log = Join-Path $Local "$Name.log"
    $out = Join-Path $Local "$Name.stdout"
    $err = Join-Path $Local "$Name.stderr"
    $argv = @('--headless', '--audio-driver', 'Dummy', '--single-threaded-scene', '--max-fps', '60', '--log-file', $log) + $Parameters
    $a = ($argv | ForEach-Object { '"' + $_ + '"' }) -join ' '
    $p = Start-Process -FilePath $Exe -ArgumentList $a -WorkingDirectory (Split-Path $Exe) -RedirectStandardOutput $out -RedirectStandardError $err -PassThru -WindowStyle Hidden
    $null = $p.Handle # Required in Windows PowerShell 5.1 so ExitCode populates cleanly
    if (-not $p.WaitForExit($Timeout * 1000)) { $p.Kill(); throw "Timeout: $Name" }
    $p.WaitForExit()
    $body = (Get-Content -LiteralPath $out,$err -Encoding utf8 -ErrorAction SilentlyContinue) -join [Environment]::NewLine
    Write-Host $body
    if ($p.ExitCode -ne 0 -or $body -match '(?im)^\s*(?:SCRIPT )?ERROR:|Unhandled exception|^\s*Exception:') { throw "$Name failed ($($p.ExitCode))" }
}

$OutBuild = Join-Path $Root 'Builds\宇宙沙盒-美术重制版'
$Exe = Join-Path $OutBuild '宇宙沙盒.exe'
$ShotOut = Join-Path $Local 'sandbox-final-shots'

Push-Location -LiteralPath $Root
try {
    Write-Host '=== 1. Build Core (Release) ==='
    Invoke-CosmosDotnet build (Join-Path $Root 'Core\Cosmos.Core.csproj') -c Release

    Write-Host '=== 2. Build & Run SandboxTests + Legacy Tests Build ==='
    Invoke-CosmosDotnet build (Join-Path $Root 'Tests\SandboxTests\SandboxTests.csproj') -c Release
    Invoke-CosmosDotnet (Join-Path $Root 'Tests\SandboxTests\bin\Release\net8.0\SandboxTests.dll')
    Invoke-CosmosDotnet build (Join-Path $Root 'Tests\Tests.csproj') -c Release

    Write-Host '=== 3. Build Client C# & Godot Headless Verify ==='
    Invoke-CosmosDotnet build (Join-Path $Client 'Cosmos.csproj') -c Debug
    Invoke-SandboxHeadless $Godot @('--path', $Client, '--import') 'sandbox-import'
    Invoke-SandboxHeadless $Godot @('--path', $Client, '--', '--sandbox-verify') 'sandbox-client-verify' 90
    $verifyLog = Get-Content -LiteralPath (Join-Path $Local 'sandbox-client-verify.stdout') -Encoding utf8 -Raw
    if (!$verifyLog.Contains('SANDBOX_CLIENT_OK')) { throw 'Client headless verification did not print SANDBOX_CLIENT_OK' }

    if ($TestOnly) {
        Write-Host 'SANDBOX_TESTONLY_OK'
        return
    }

    Write-Host '=== 4. Export Windows Playable Package ==='
    New-Item -ItemType Directory -Path $OutBuild -Force | Out-Null
    Invoke-SandboxHeadless $Godot @('--path', $Client, '--export-release', 'Windows', $Exe) 'sandbox-export' 300
    if (!(Test-Path -LiteralPath $Exe -PathType Leaf)) { throw "Export exe missing: $Exe" }

    Write-Host '=== 5. Verify Exported Executable (Headless) ==='
    Invoke-SandboxHeadless $Exe @('--', '--sandbox-verify') 'sandbox-exe-verify' 90

    if ($Screenshots) {
        Write-Host '=== 6. Capture Offscreen 1080p Real GPU Screenshots ==='
        New-Item -ItemType Directory -Path $ShotOut -Force | Out-Null
        & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $Exe -Arguments @('--resolution', '1920x1080', '--audio-driver', 'Dummy', '--', '--sandbox-shots', $ShotOut) -Timeout 90
        Get-ChildItem -LiteralPath $ShotOut -Filter '*.png' | Select-Object FullName, Length
    }

    Write-Host "SANDBOX_BUILD_OK -> $Exe"
}
finally {
    Pop-Location
}
