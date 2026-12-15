#requires -Version 7
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$stem="$root\Reports\重光版"
$sha=(Get-FileHash -LiteralPath "$root\Builds\白湾寒潮-重光版-win64.zip").Hash
foreach($file in '重光巡查\实机记录.txt','发行核账\报告.txt','复测步骤.txt'){
    if(!(Get-Content -Raw "$stem-$file").Contains($sha)){throw "证据与 ZIP 不匹配 $file"}
}
$book="$stem-发行核账"
$rows=Import-Csv -LiteralPath "$book\历史复核\逐年重演.csv"
$samples=[ordered]@{}
foreach($route in '采光','远航','重光'){
    $data=@($rows|Where-Object 路线 -eq $route)
    if($data.Count -ne 100){throw '缺少年界'}
    $samples[$route]=@($data|ForEach-Object {
        if($_.逐日 -cne $_.落盘续跑 -or $_.逐日 -cne $_.快进){throw '年界不一致'}
        ,@([int]$_.采集器,[int]$_.并网,[int]$_.在途,[int]$_.殖地,[int]$_.出生,[int]$_.死亡)
    })
}
$roster=Import-Csv "$book\恒星台账\世代名册.csv"|Where-Object 分支 -eq '合流'
$result=Import-Csv "$book\恒星台账\事件.csv"|Where-Object {$_.分支 -eq '合流' -and $_.类别 -eq 'Relit'} |Select-Object -First 1
$members=@{}
foreach($member in $roster){$members[$member.成员]=$member}
function Find-Family([string]$memberId,[int]$depth){
    if($depth -gt 8 -or !$members.ContainsKey($memberId)){return}
    $member=$members[$memberId]
    if($memberId -eq '137'){return $member}
    foreach($parent in $member.父,$member.母){
        $path=@(Find-Family $parent ($depth+1))
        if($path.Count){return $path+@($member)}
    }
}
$family=@(Find-Family $result.成员 0)
if($family.Count -ne 4 -or $family[-1].位置 -ne 'Home'){throw '返乡谱系不一致'}
$labels=@{'Home'='出生于故乡';'Ark'='出生在飞向远星的方舟上';'Dock'='出生在轨道港';'Colony'='出生于远方殖地'}
$ark=Import-Csv "$book\恒星台账\航次.csv"|Where-Object {$_.分支 -eq '合流' -and $_.类别 -eq 'Ark'}
$ledger=Import-Csv "$book\恒星台账\遗迹继承.csv"|Where-Object 分支 -eq '合流'|Select-Object -Last 1
if([int]$ark.移交人口 -ne [int]$ark.登船+[int]$ark.出生-[int]$ark.死亡 -or [long]$ledger.复明 -le 0){throw '交接信息异常'}
$html=Get-Content "$PSScriptRoot\EmberReport.html" -Raw
$out=$html.Replace('EMBER_DATA',($samples|ConvertTo-Json -Depth 6 -Compress)).Replace('EMBER_ID',$sha.Substring(0,12))
$views=[ordered]@{
    '04-Assemble'='施工船正把构件送到集光板的连接处。'
    '14-单板'='近看支架和背面，面板可追查建造者、批次和所属轨道族。'
    '15-镜间'='从环带内侧看相邻板之间的空隙。'
    '19-方舟'='方舟在航行中维持一个跨代家庭。'
    '24-远方城市'='失联后的聚落仍消耗本地物资。'
    '34-矿山'='从旧港沿建造记录追溯到矿料产地。'
}
$images=foreach($item in $views.GetEnumerator()){
    $name=$item.Name
    '<figure><a href="重光版-重光巡查/3840x2160/'+$name+'.png"><img loading="lazy" alt="'+$item.Value+'" src="重光版-重光巡查/1280x720/'+$name+'.png"></a><figcaption>'+$item.Value+'</figcaption></figure>'
}
$out=$out.Replace('EMBER_PICTURES',($images -join [Environment]::NewLine))
for($i=1;$i -le $family.Count;$i++){
    $p=$family[$i-1]
    $out=$out.Replace("PERSON_$i",$p.姓名).Replace("IDENT_$i",$p.成员).Replace("ORIGIN_$i",$labels[$p.出生地])
}
foreach($key in '登船','出生','死亡','移交人口'){$out=$out.Replace("ARK_$key",$ark.$key)}
$out=$out.Replace('DOCK_ID',$ledger.码头)
foreach($item in [regex]::Matches($out,'(?:src|href)="([^"#]+)"')){
    $path=$item.Groups[1].Value
    if(!(Test-Path -LiteralPath (Join-Path "$root\Reports" $path))){throw "报告引用不存在 $path"}
}
$out|Set-Content "$stem-百年对照.html" -Encoding utf8
"EMBER_REPORT_OK sha=$sha family=$($family.Count) years=$($rows.Count)"
