#requires -Version 7
# Each test has a private profile and foreground rendering is prohibited.
[CmdletBinding()]
param([ValidateSet('Ember','Load','Stress','Lake','Mirror','Haven','Forge','Ice','Station','Speed','Migration','Archive','Boot','Survey','Weather','OrbitLong','Surface','Expanded','UHD')]
    [string[]]$Checks=@('Ember','Load','Stress','Lake','Mirror','Haven','Forge','Ice','Station','Speed','Migration','Archive','Boot','Survey','Weather','OrbitLong','Surface','Expanded','UHD'))
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$dir=Join-Path $root ('.local\重光验收-'+[guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $dir|Out-Null
$tag='重光版'
$zip="$root\Builds\白湾寒潮-$tag-win64.zip"
$sha=(Get-FileHash $zip).Hash
if(!(Get-Content "$root\Reports\$tag-SHA256.txt" -Raw).StartsWith($sha)){throw '版本不符'}
$log=Join-Path $dir '步骤.txt'
function Write-EmberCheckpoint([string]$Info){
    $line=(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')+' '+$Info
    $line|Add-Content -LiteralPath $log -Encoding utf8
    Write-Host $line
}
Write-EmberCheckpoint "ZIP $sha"
Write-Host $dir
$errors=@()
$watch=$null
if('Surface' -in $Checks -and 'Expanded' -in $Checks -and 'UHD' -in $Checks){
    $watch=Start-ThreadJob -ScriptBlock {param($scriptFile,$id) & $scriptFile -Session $id} -ArgumentList @("$PSScriptRoot\WatchEmberMemory.ps1",(Split-Path $dir -Leaf))
}
foreach($item in $Checks){
    if((Get-FileHash $zip).Hash -ne $sha){throw '验收期间构建被更换'}
    Write-EmberCheckpoint "START $item"
    $path=Join-Path $dir "$item.log"
    # The .NET SDK and packaged games each set their own environment.
    $snapshot=@{}
    foreach($entry in Get-ChildItem Env:){$snapshot[$entry.Name]=$entry.Value}
    try {
        switch($item){
            'Speed' { & "$PSScriptRoot\Review.ps1" -SpaceArt Speed -Scenes space,station,forge,haven *> $path }
            'Lake' { & "$PSScriptRoot\Review.ps1" -Lake -SkipFilm *> $path }
            'Mirror' { & "$PSScriptRoot\Review.ps1" -LakeSpeed *> $path }
            'Stress' { & "$PSScriptRoot\Review.ps1" -EmberStress *> $path }
            'OrbitLong' { & "$PSScriptRoot\Review.ps1" -EmberLong *> $path }
            'Ember' { & "$PSScriptRoot\Review.ps1" -Ember *> $path }
            'Haven' { & "$PSScriptRoot\Review.ps1" -Haven -SkipFilm *> $path }
            'Forge' { & "$PSScriptRoot\Review.ps1" -Forge -SkipFilm *> $path }
            'Expanded' { & "$PSScriptRoot\Review.ps1" -Chapter 17 -SurveyTest 'Expanded' *> $path }
            'Ice' { & "$PSScriptRoot\Review.ps1" -Ice -SkipFilm *> $path }
            'Station' { & "$PSScriptRoot\Review.ps1" -Station -SkipFilm *> $path }
            'Survey' { & "$PSScriptRoot\Review.ps1" -Survey -SkipFilm *> $path }
            'Migration' { & "$PSScriptRoot\CheckRevision.ps1" *> $path }
            'Weather' { & "$PSScriptRoot\Review.ps1" -Weather -SkipFilm *> $path }
            'Load' { & "$PSScriptRoot\Review.ps1" -EmberSpeed *> $path }
            default { & "$PSScriptRoot\Review.ps1" -Chapter 17 -SurveyTest $item *> $path }
        }
        Write-EmberCheckpoint "OK $item"
    }catch{
        $errors+=$item
        Write-EmberCheckpoint "FAILED $item $($_.Exception.Message)"
        $_ | Out-String | Add-Content -LiteralPath $path -Encoding utf8
    }finally{
        foreach($envEntry in Get-ChildItem Env:){
            if(!$snapshot.ContainsKey($envEntry.Name)){[Environment]::SetEnvironmentVariable($envEntry.Name,$null,'Process')}
        }
        foreach($name in $snapshot.Keys){
            if([Environment]::GetEnvironmentVariable($name) -cne $snapshot[$name]){
                [Environment]::SetEnvironmentVariable($name,$snapshot[$name],'Process')
            }
        }
    }
}
if($null -ne $watch){
    if(!(Wait-Job -Job $watch -Timeout 16)){Stop-Job -Job $watch;throw '内存采样超时'}
    Receive-Job -Job $watch -ErrorAction Stop
    Copy-Item -LiteralPath "$dir\内存.csv" -Destination "$root\Reports\$tag-进程内存.csv"
}
if($errors.Count){throw "未通过 $errors"}
Write-EmberCheckpoint 'EMBER_SUITE_OK'
Copy-Item -LiteralPath $log -Destination "$root\Reports\$tag-复测步骤.txt"
