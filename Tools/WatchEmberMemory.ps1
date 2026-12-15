#requires -Version 7
# Samples only packaged games launched by this particular private S084 suite.
param([Parameter(Mandatory)][ValidatePattern('^重光验收-[0-9a-f]{8}$')][string]$Session)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$folder = Join-Path "$project\.local" $Session
$steps = Join-Path $folder '步骤.txt'
$zip = (Get-FileHash -LiteralPath "$project\Builds\白湾寒潮-重光版-win64.zip").Hash
if(!(Get-Content -LiteralPath $steps -First 1).EndsWith("ZIP $zip")){throw '运行记录与发行指纹不符'}
$file = Join-Path $folder '内存.csv'
if(Test-Path -LiteralPath $file){throw '已存在采样记录'}
$limit = (Get-Date).AddMinutes(105)
do {
    $step = Get-Content -LiteralPath $steps -Tail 1
    if($step -match 'EMBER_SUITE_OK|(OK|FAILED) UHD'){break}
    if($step -match 'START (Surface|Expanded|UHD)'){
        $scene = $Matches[1]
        $log = Join-Path $folder "$scene.log"
        if(Test-Path -LiteralPath $log){
            $line = Get-Content -LiteralPath $log -Tail 2 | Where-Object {$_ -match '^(LOG|PRIVATE UHD)\s+'}
            if($line){
                $run = Split-Path ($line -replace '^(LOG|PRIVATE UHD)\s+','')
                if((Split-Path $run) -ne "$project\.local" -or (Split-Path $run -Leaf) -notmatch '^(地表实测|超高清实测)-[0-9a-f]+$'){throw '实测路径不符'}
                $exe = Join-Path $run '白湾寒潮-重光版\白湾寒潮.exe'
                foreach($game in Get-Process -Name '白湾寒潮' -ErrorAction SilentlyContinue){
                    if($game.Path -ne $exe -or $game.HasExited){continue}
                    $sample=[pscustomobject]@{
                        场景=$scene;进程号=$game.Id;记录时刻=(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')
                        启动后秒=[int]((Get-Date)-$game.StartTime).TotalSeconds
                        工作集字节=$game.WorkingSet64;专用字节=$game.PrivateMemorySize64
                        自启动工作集峰值字节=$game.PeakWorkingSet64;自启动分页峰值字节=$game.PeakPagedMemorySize64;发行指纹=$zip
                    }
                    $sample | Export-Csv -LiteralPath $file -NoTypeInformation -Encoding utf8BOM -Append
                }
            }
        }
    }
    Start-Sleep -Seconds 5
} while((Get-Date) -lt $limit)
if(!(Test-Path -LiteralPath $file)){throw '未采集到内存记录'}
Import-Csv -LiteralPath $file | Group-Object 场景 | ForEach-Object {$_.Group[-1]}
