#requires -Version 7
# Each test has a private profile and foreground rendering is prohibited.
[CmdletBinding()]
param([ValidateSet('Haven','Load','Forge','Ice','Station','Migration','Archive','Boot','Survey','Weather','Surface','Expanded','UHD')]
    [string[]]$Checks=@('Haven','Load','Forge','Ice','Station','Migration','Archive','Boot','Survey','Weather','Surface','Expanded','UHD'))
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$dir=Join-Path $root ('.local\旋城验收-'+[guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $dir|Out-Null
$tag='旋城版'
$zip="$root\Builds\白湾寒潮-$tag-win64.zip"
$sha=(Get-FileHash $zip).Hash
if(!(Get-Content "$root\Reports\$tag-SHA256.txt" -Raw).StartsWith($sha)){throw '版本不符'}
$log=Join-Path $dir '步骤.txt'
function Write-HavenCheckpoint([string]$Info){
    $line=(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')+' '+$Info
    $line|Add-Content -LiteralPath $log -Encoding utf8
    Write-Host $line
}
Write-HavenCheckpoint "ZIP $sha"
Write-Host $dir
$errors=@()
foreach($item in $Checks){
    if((Get-FileHash $zip).Hash -ne $sha){throw '验收期间构建被更换'}
    Write-HavenCheckpoint "START $item"
    $path=Join-Path $dir "$item.log"
    # The .NET SDK and packaged games each set their own environment.
    $snapshot=@{}
    foreach($entry in Get-ChildItem Env:){$snapshot[$entry.Name]=$entry.Value}
    try {
        switch($item){
            'Haven' { & "$PSScriptRoot\Review.ps1" -Haven *> $path }
            'Forge' { & "$PSScriptRoot\Review.ps1" -Forge -SkipFilm *> $path }
            'Expanded' { & "$PSScriptRoot\Review.ps1" -Chapter 15 -SurveyTest 'Expanded' *> $path }
            'Ice' { & "$PSScriptRoot\Review.ps1" -Ice -SkipFilm *> $path }
            'Station' { & "$PSScriptRoot\Review.ps1" -Station -SkipFilm *> $path }
            'Survey' { & "$PSScriptRoot\Review.ps1" -Survey -SkipFilm *> $path }
            'Migration' { & "$PSScriptRoot\CheckRevision.ps1" *> $path }
            'Weather' { & "$PSScriptRoot\Review.ps1" -Weather -SkipFilm *> $path }
            'Load' { & "$PSScriptRoot\Review.ps1" -HavenSpeed *> $path }
            default { & "$PSScriptRoot\Review.ps1" -Chapter 15 -SurveyTest $item *> $path }
        }
        Write-HavenCheckpoint "OK $item"
    }catch{
        $errors+=$item
        Write-HavenCheckpoint "FAILED $item $($_.Exception.Message)"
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
if($errors.Count){throw "未通过 $errors"}
Write-HavenCheckpoint 'HAVEN_SUITE_OK'
