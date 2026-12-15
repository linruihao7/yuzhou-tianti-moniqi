$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Env.ps1"
$dir = Join-Path $Reports '资源版-旧档基准'
$zip = Join-Path $Root 'Builds\白湾寒潮-流畅版-win64.zip'
if ((Get-FileHash -LiteralPath $zip).Hash -ne '941CA3FE7CC7A296EED85BA699DE329B2600D428F1F04C0E1336955083200CB2') { throw 'Unexpected baseline archive' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
try {
    $stream = ($archive.Entries | Where-Object Name -eq 'Cosmos.Core.dll').Open()
    try { $hash = [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($stream)) } finally { $stream.Dispose() }
    if ($hash -ne (Get-FileHash -LiteralPath "$Root\Builds\白湾寒潮-流畅版\data_Cosmos_windows_x86_64\Cosmos.Core.dll").Hash) { throw 'Local 0.9.11 assembly mismatch' }
} finally { $archive.Dispose() }
Invoke-CosmosDotnet build "$PSScriptRoot\Baseline\Baseline.csproj" -c Release --verbosity quiet
Invoke-CosmosDotnet "$PSScriptRoot\Baseline\bin\Release\net8.0\Baseline.dll" $dir
