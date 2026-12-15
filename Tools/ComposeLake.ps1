#requires -Version 7
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$stem="$root\Reports\湖岸版"
$samples=[ordered]@{}
foreach($pair in @('自然','维持','停机')){
    $rows=@(Import-Csv "$stem-地区台账\三线百年.csv"|Where-Object 历史 -eq $pair)
    if($rows.Count -ne 100){throw '年表不全'}
    $samples[$pair]=@($rows|ForEach-Object {,@([int]$_.水量,[int]$_.积温,[int]$_.岸线,[int]$_.原港居民,[int]$_.新港居民,[int]$_.原生环境,[int]$_.植被)})
}
$signature=(Get-FileHash "$root\Builds\白湾寒潮-湖岸版-win64.zip").Hash
if(!(Get-Content "$stem-湖岸巡查\实机记录.txt" -Raw).Contains($signature)){throw '实机证据版本不符'}
$html=Get-Content -LiteralPath "$PSScriptRoot\LakeReport.html" -Raw
$out=$html.Replace('LAKE_DATA',($samples|ConvertTo-Json -Depth 5 -Compress)).Replace('SIGNATURE',$signature.Substring(0,12))
foreach($id in $samples.Keys){if($samples[$id][0].Length -ne 7){throw '地区年表格式不符'}}
$out|Set-Content -LiteralPath "$stem-三线对照.html" -Encoding utf8
