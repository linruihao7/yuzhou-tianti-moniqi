param(
    [string] $KitPath = $(if ($env:COSMOS_KIT) { $env:COSMOS_KIT } else { 'I:\Apps\Godot\CosmosKit' }),
    [switch] $VerifyOnly
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression.FileSystem
$kit = [IO.Path]::GetFullPath($KitPath)
$editor = 'Godot_v4.5.1-stable_mono_win64'
$mono = Join-Path $kit $editor
$templates = Join-Path $mono 'editor_data\export_templates\4.5.1.stable.mono'
$packages = Join-Path $mono 'GodotSharp\Tools\nupkgs'
$release = 'https://github.com/godotengine/godot-builds/releases/download/4.5.1-stable'
$runtime = '8.0.25'

function Confirm-CosmosHash([string] $File, [string] $Algorithm, [string] $Expected) {
    $actual = (Get-FileHash -LiteralPath $File -Algorithm $Algorithm).Hash
    if ($actual -ne $Expected) { throw "$Algorithm mismatch in $File ($actual)" }
}

function Get-CosmosSource([string] $File, [string] $Url, [string] $Algorithm, [string] $Hash) {
    if ([IO.File]::Exists($File)) {
        Confirm-CosmosHash $File $Algorithm $Hash
        return
    }
    if ($VerifyOnly) { throw "Missing file: $File" }
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($File))
    $part = "$File.$([guid]::NewGuid()).part"
    Write-Host "Downloading $Url"
    & curl.exe --fail --location --retry 3 --proto '=https' --proto-redir '=https' --output $part $Url
    if ($LASTEXITCODE -ne 0) { throw "curl failed ($LASTEXITCODE): $Url" }
    Confirm-CosmosHash $part $Algorithm $Hash
    [IO.File]::Move($part, $File)
}

# Reuse exact files and repair missing ones. A conflicting installation must stay untouched.
function Expand-CosmosFiles([string] $Archive, [string] $Destination, [string[]] $Selection) {
    $zip = [IO.Compression.ZipFile]::OpenRead($Archive)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $base = [IO.Path]::GetFullPath($Destination).TrimEnd('\') + '\'
        $count = 0
        foreach ($entry in $zip.Entries) {
            if (!$entry.Name -or ($Selection -and $entry.FullName -notin $Selection)) { continue }
            $relative = if ($Selection) { $entry.Name } else { $entry.FullName }
            $file = [IO.Path]::GetFullPath([IO.Path]::Combine($base, $relative))
            if (!$file.StartsWith($base, [StringComparison]::OrdinalIgnoreCase)) { throw "Invalid entry: $relative" }
            if (![IO.File]::Exists($file)) {
                if ($VerifyOnly) { throw "Missing file: $file" }
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file))
                $part = "$file.$([guid]::NewGuid()).part"
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $part, $false)
                [IO.File]::Move($part, $file)
            } else {
                $source = $entry.Open()
                try { $expected = [Convert]::ToBase64String($sha.ComputeHash($source)) }
                finally { $source.Dispose() }
                $installed = [IO.File]::OpenRead($file)
                try { $actual = [Convert]::ToBase64String($sha.ComputeHash($installed)) }
                finally { $installed.Dispose() }
                if ($expected -ne $actual) { throw "Installed file differs from archive: $file" }
            }
            $count++
        }
        if (!$count -or ($Selection -and $count -ne $Selection.Count)) { throw "Incomplete archive: $Archive" }
        Write-Host "$count files checked in $Destination"
    } finally {
        $sha.Dispose()
        $zip.Dispose()
    }
}

$sdkZip = Join-Path $kit 'dotnet.zip'
$editorZip = Join-Path $kit 'mono.zip'
$templateZip = Join-Path $kit 'templates.tpz'
Get-CosmosSource $sdkZip 'https://dotnetcli.blob.core.windows.net/dotnet/Sdk/8.0.419/dotnet-sdk-8.0.419-win-x64.zip' SHA512 'CB83CCB60CF6A3D9DC3C5F3BF0270114628C5487505CDA21A46FBDB45220FB1A04395C2E041F8025E711A89D6B526CA995E1A3E9A04E31A0A1E2A2A64276B5A8'
Get-CosmosSource $editorZip "$release/$editor.zip" SHA512 '168FB2502FE979F7A2258D036CAE9E5D6A32C96263FE9193A3E34E2BE60D5024732A28F713B1CE3F962A74B731A72B1501DF891E80BC97DDC1638191199B8A13'
Get-CosmosSource $templateZip "$release/Godot_v4.5.1-stable_mono_export_templates.tpz" SHA512 '5F4379634CA1CFC176A30DA1CA5CEE4407CDCE0DA18E1F60DE12A3E7BF497F91B7E525479D90A8C13FEAA4BEE6A592B4EA332C81AC31501BF76F01804AFE76BA'

Expand-CosmosFiles $sdkZip (Join-Path $kit 'sdk')
Expand-CosmosFiles $editorZip $kit
Expand-CosmosFiles $templateZip $templates @(
    'templates/version.txt',
    'templates/windows_debug_x86_64.exe',
    'templates/windows_debug_x86_64_console.exe',
    'templates/windows_release_x86_64.exe',
    'templates/windows_release_x86_64_console.exe'
)
$marker = Join-Path $mono '_sc_'
if (![IO.File]::Exists($marker)) {
    if ($VerifyOnly) { throw "Missing self-contained mode marker: $marker" }
    [IO.File]::Open($marker, [IO.FileMode]::CreateNew).Dispose()
}

$hashes = [ordered]@{
    'microsoft.aspnetcore.app.runtime.win-x64' = '981B33313291ADE7E8717C5662382A55FD123648EDFF678CFF9B3C429EEA617A'
    'microsoft.netcore.app.runtime.win-x64' = '1A4CAA23C1781773C62099105968E1893430FABD766FE43CA3743D88DA66F5F1'
    'microsoft.windowsdesktop.app.runtime.win-x64' = '522C6850231E5E1C67927E8D254BE0C88A4B5701AF9F68BA39484F129F0617B4'
}
foreach ($id in $hashes.Keys) {
    $name = "$id.$runtime.nupkg"
    Get-CosmosSource (Join-Path $packages $name) "https://api.nuget.org/v3-flatcontainer/$id/$runtime/$name" SHA256 $hashes[$id]
}
Write-Host "CosmosKit OK: $kit"
