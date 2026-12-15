param([switch] $TestOnly, [string] $SourceSnapshot='')
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\Resume.ps1" -CheckOnly
. "$PSScriptRoot\Env.ps1"
. "$PSScriptRoot\ChapterEdition.ps1"
# A release can be rebuilt while current development continues, using an
# isolated source export of Client, Tests, Core and their archived fixtures.
$inputRoot=$Root
if($SourceSnapshot){
    $inputRoot=(Resolve-Path -LiteralPath $SourceSnapshot).Path
    if(!$inputRoot.StartsWith($Local+'\',[StringComparison]::OrdinalIgnoreCase)){throw '源代码快照应放在 .local 下'}
    $Client=Join-Path $inputRoot 'Client'
}
$release = Get-CosmosEdition -SourceRoot $inputRoot
$tag = $release.Name
$Build = Join-Path $Root "Builds\白湾寒潮-$tag"
Push-Location -LiteralPath $Root
try {
    function Confirm-CosmosRun([string] $Name) {
        $log = Get-Content -LiteralPath "$Local\$Name.log" -Encoding utf8 -Raw
        if (!$log.Contains('CHART_OK') -or !$log.Contains('ORBIT_OK') -or !$log.Contains('VISTA_OK') -or !$log.Contains('COSMOS_VERIFY_OK') -or !$log.Contains('PROBE_OK') -or !$log.Contains('M2_WINTER_OK') -or
            !$log.Contains('M3_SLICE_OK') -or !$log.Contains('M3_BOUNDARY_OK')) { throw "Missing checks: $Name" }
        $longRun = [regex]::Match($log,'digest=([A-F0-9]{64})').Groups[1].Value
        $slice = [regex]::Match($log,'M3_SLICE_OK[^\r\n]*replay=([A-F0-9]{64})').Groups[1].Value
        $archive = [regex]::Match($log,'M4_ARCHIVE_OK[^\r\n]*hash=([A-F0-9]{64})').Groups[1].Value
        $handoff = if ($Name -eq 'client-test') { 'M4_HANDOFF_WRITE   B\+C   10y' } else { 'M4_HANDOFF_READ   B=[A-F0-9]{64}   C=[A-F0-9]{64}' }
        if (!$archive -or $log -notmatch $handoff) { throw "Missing branch transfer: $Name" }
        if (!$longRun -or !$slice) { throw "Missing verification digest: $Name" }
        $era = [regex]::Match($log,'M5_ERA_OK[^\r\n]*hash=([A-F0-9]{64})').Groups[1].Value
        $transfer = if ($Name -eq 'client-test') { 'M5_HANDOFF_WRITE   ecology\+industry' } else { "M5_HANDOFF_READ   ecology=[A-F0-9]{64}   industry=$era" }
        if (!$era -or $log -notmatch $transfer) { throw "Missing ecology/industry check: $Name" }
        $station = [regex]::Match($log,'M6_QUALITY_OK[^\r\n]*hash=([A-F0-9]{64})').Groups[1].Value
        $roundTrip = if ($Name -eq 'client-test') { 'M6_HANDOFF_WRITE   construction\+online' } else { "M6_HANDOFF_READ   construction=[A-F0-9]{64}   online=$station" }
        if (!$station -or $log -notmatch $roundTrip) { throw "Missing project replay: $Name" }
        $radio = [regex]::Match($log,'M7_RADIO_OK[^\r\n]*hash=([A-F0-9]{64})').Groups[1].Value
        $transferRadio = if ($Name -eq 'client-test') { 'M7_HANDOFF_WRITE   delivered\+replied' } else { "M7_HANDOFF_READ   delivered=[A-F0-9]{64}   replied=$radio" }
        if (!$radio -or $log -notmatch $transferRadio) { throw "Missing radio handoff: $Name" }
        if (!$log.Contains('M8_ACCESS_OK') -or !$log.Contains('M8_FEEDBACK_OK') -or !$log.Contains('M8_FONT_OK')) { throw "M8 checks missing: $Name" }
        return $longRun + $slice + $archive + $era + $station + $radio
    }

    New-Item -ItemType Directory -Force -Path $Reports | Out-Null
    Invoke-CosmosDotnet build (Join-Path $inputRoot 'Tests/Tests.csproj') -c Release
    Invoke-CosmosDotnet (Join-Path $inputRoot 'Tests/bin/Release/net8.0/Tests.dll') --report "$Reports\$tag-模拟基准.md"
    $tester=Join-Path $Local "$tag-档案核对"
    New-Item -ItemType Directory -Force -Path $tester|Out-Null
    Copy-Item -Path "$inputRoot\Tests\bin\Release\net8.0\*" -Destination $tester -Recurse -Force
    Invoke-CosmosDotnet build (Join-Path $Client 'Cosmos.csproj') -c Debug
    Invoke-CosmosHeadless $Godot @('--path', $Client, '--import') 'import'
    $pairDir = Join-Path $Local ('跨进程互读-' + [guid]::NewGuid().ToString('N').Substring(0,10))
    $checks = @('--quit-after', '360', '--', '--verify', '--probe', $Local)
    Invoke-CosmosHeadless $Godot (@('--path', $Client) + $checks + @('--write-pair',$pairDir)) 'client-test'
    $hash = Confirm-CosmosRun 'client-test'
    if (!$hash) { throw 'Missing history digest.' }
    if ($TestOnly) { return }

    New-Item -ItemType Directory -Force -Path $Build | Out-Null
    $exe = Join-Path $Build '白湾寒潮.exe'
    Invoke-CosmosHeadless $Godot @('--path', $Client, '--export-release', 'Windows', $exe) 'export' 300
    Invoke-CosmosHeadless $exe @('--','--check-close') 'close-check'
    $shutdown = Get-Content -LiteralPath "$Local\close-check.log" -Raw
    if (!$shutdown.Contains('M8_CLOSE_OK') -or $shutdown -match 'instances leaked|ERROR:') { throw 'Shutdown test failed' }
    $data = Join-Path $Build 'data_Cosmos_windows_x86_64'
    foreach ($file in @($exe, "$Build\白湾寒潮.pck", "$data\Cosmos.dll", "$data\Cosmos.Core.dll", "$data\coreclr.dll")) {
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing export file: $file" }
    }
    Invoke-CosmosHeadless $exe ($checks + @('--read-pair',$pairDir)) 'package-test'
    if ((Confirm-CosmosRun 'package-test') -ne $hash) { throw 'Editor and export disagree.' }
    $licenses = Join-Path $Build 'Licenses'
    New-Item -ItemType Directory -Path $licenses -Force | Out-Null
    Copy-Item "$Local\Godot-*.txt","$Local\Godot-*.json" -Destination $licenses
    $net = Join-Path $env:NUGET_PACKAGES 'microsoft.netcore.app.runtime.win-x64\8.0.25'
    Copy-Item -LiteralPath "$net\LICENSE.TXT" -Destination "$licenses\Dotnet-LICENSE.txt"
    Copy-Item -LiteralPath "$net\THIRD-PARTY-NOTICES.TXT" -Destination "$licenses\Dotnet-THIRD-PARTY.txt"
    Copy-Item -LiteralPath "$Root\Docs\NotoSansSC-OFL.txt" -Destination $licenses
    & "$PSScriptRoot\EditionNotes.ps1" -Chapter $release.Number
    foreach ($item in '试玩说明.txt','模拟规则与已知限制.txt','反馈表.html','版本与默认配置.txt') {
        Copy-Item -LiteralPath "$Root\Docs\$tag-$item" -Destination "$Build\$item"
    }
    Copy-Item -LiteralPath "$Root\Docs\拓荒版-拓荒细则.md" -Destination "$Build\拓荒细则.md"
    for ($i=3;$i -le $release.Number;$i++) {
        $source=(Get-CosmosEdition $i).Name
        Copy-Item -LiteralPath "$Root\Docs\$source-玩法.md" -Destination "$Build\$source-玩法.md"
    }
    $samples = Join-Path $Build '白湾分歧样档'
    Get-Content -LiteralPath "$Root\Docs\资源版-生态细则.md" | Where-Object { !($_.StartsWith('核对代码见')) } |
        Set-Content -LiteralPath "$Build\生态细则.md" -Encoding utf8
    New-Item -ItemType Directory -Path $samples -Force | Out-Null
    Copy-Item -Path "$Root\Docs\M8-样档\*.json" -Destination $samples
    # Independent replay against the actual exported runtime before packaging.
    $ledger = Join-Path $Reports "$tag-对账"
    $proofSource=if($SourceSnapshot){Join-Path $inputRoot 'Tools/ChapterProof'}else{''}
    Invoke-CosmosDotnet build Tools/ChapterProof/Proof.csproj -c Release "-p:Edition=$tag" "-p:ProofSource=$proofSource" '-t:Rebuild' --verbosity quiet
    if ((Get-FileHash "$Root\Tools\ChapterProof\bin\Release\net8.0\Cosmos.Core.dll").Hash -ne (Get-FileHash "$data\Cosmos.Core.dll").Hash) { throw '章节核账程序未绑定发行内核' }
    Invoke-CosmosDotnet Tools/ChapterProof/bin/Release/net8.0/Proof.dll $ledger |
        Tee-Object -FilePath "$Reports\$tag-对账.txt" | Write-Host
    $proofText=Get-Content -LiteralPath "$Reports\$tag-对账.txt" -Raw
    if(!$proofText.Contains("CHAPTER_PROOF_OK") -or !$proofText.Contains("edition=$tag version=$($release.Version) rules=$($release.Rules)")){throw '数值发行版本不匹配'}
    $chapters = Join-Path $Build '文明故事样档'
    New-Item -ItemType Directory -Path $chapters -Force | Out-Null
    foreach ($folder in Get-ChildItem -LiteralPath $ledger -Directory -Filter '*样档') {
        $dest=Join-Path $chapters $folder.Name
        New-Item -ItemType Directory -Path $dest -Force | Out-Null
        Copy-Item -Path "$($folder.FullName)\*.json" -Destination $dest
    }
    Copy-Item -Path "$ledger\*.csv" -Destination $chapters
    $book = Join-Path $Reports "$tag-矿镇回归"
    Invoke-CosmosDotnet build Tools/FrontierProof/FrontierProof.csproj -c Release '-p:Shipped=true' "-p:Edition=$tag" '-t:Rebuild' --verbosity quiet
    if ((Get-FileHash "$Root\Tools\FrontierProof\bin\Release\net8.0\Cosmos.Core.dll").Hash -ne (Get-FileHash "$data\Cosmos.Core.dll").Hash) { throw '开拓核账程序未绑定本包内核' }
    Invoke-CosmosDotnet Tools/FrontierProof/bin/Release/net8.0/FrontierProof.dll $book |
        Tee-Object -FilePath "$Reports\$tag-矿镇回归.txt" | Write-Host
    $town = Join-Path $Build '矿镇样档'
    New-Item -ItemType Directory -Path $town -Force | Out-Null
    Copy-Item -Path "$book\矿镇样档\*.json" -Destination $town
    Copy-Item -LiteralPath "$book\矿镇逐年对照.csv","$book\拓荒队收支.csv" -Destination $town
    $eco = Join-Path $Reports "$tag-林场回归"
    Invoke-CosmosDotnet build Tools/EcoProof/EcoProof.csproj -c Release '-p:Shipped=true' "-p:Edition=$tag" '-t:Rebuild' --verbosity quiet
    if ((Get-FileHash "$Root\Tools\EcoProof\bin\Release\net8.0\Cosmos.Core.dll").Hash -ne (Get-FileHash "$data\Cosmos.Core.dll").Hash) { throw '核账程序未绑定本包内核' }
    Invoke-CosmosDotnet Tools/EcoProof/bin/Release/net8.0/EcoProof.dll $eco |
        Tee-Object -FilePath "$Reports\$tag-林场回归.txt" | Write-Host
    $forest = Join-Path $Build '林场样档'
    New-Item -ItemType Directory -Path $forest -Force | Out-Null
    Copy-Item -Path "$eco\林场样档\*.json" -Destination $forest
    Copy-Item -LiteralPath "$eco\林场逐日对照.csv" -Destination $forest
    Invoke-CosmosDotnet build Tools/IndustryAudit/Proof.csproj -c Release "-p:Edition=$tag" '-t:Rebuild' --verbosity quiet
    Invoke-CosmosDotnet Tools/IndustryAudit/bin/Release/net8.0/Proof.dll |
        Tee-Object -FilePath "$Reports\$tag-交叉核账.txt" | Write-Host
    Get-Content -LiteralPath "$Local\client-test.log","$Local\package-test.log" -Encoding utf8 |
        Set-Content -Encoding utf8 -LiteralPath "$Reports\$tag-客户端验证.txt"
    Copy-Item -LiteralPath "$Local\中文路径验证\白湾试验.json" -Destination "$Reports\$tag-白湾试验.json"
    $zip = "$Build-win64.zip"
    Compress-Archive -LiteralPath $Build -DestinationPath $zip -CompressionLevel Optimal -Force
    $sha = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
    "$sha  $(Split-Path $zip -Leaf)" | Set-Content -LiteralPath "$Reports\$tag-SHA256.txt" -Encoding utf8
    Write-Host "$($release.Version) build verified: $zip ($sha)"
} finally {
    Pop-Location
}
