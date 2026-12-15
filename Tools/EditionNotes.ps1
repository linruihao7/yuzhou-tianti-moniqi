param([Parameter(Mandatory)][int]$Chapter)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ChapterEdition.ps1"
$release=Get-CosmosEdition $Chapter
$tag=$release.Name
$version=$release.Version
$rule=$release.Rules
$format=$Chapter+4
$saveDir=if($Chapter -ge 9){$release.Directory}else{@('saves-council','saves-kin','saves-trade','saves-hazards','saves-passage','saves-paths')[$Chapter-3]}
$docs=Join-Path $PSScriptRoot '..\Docs'
$story=Get-Content "$docs\$tag-玩法.md" -Raw
$scenario=($story -split '\r?\n')[0].TrimStart('#',' ')
$display=if($Chapter -ge 5){"F11 切换窗口和无边框全屏。F1 选「画面与帧率」，默认跟随当前屏幕，支持原生 4K 和高刷新率。"}else{""}
$stability=if($Chapter -ge 7){'自动测试和本人试玩分开记录。本次按要求取消 24 小时稳定性测试，未作长期稳定性判定。'}else{'自动测试和本人试玩分开记录，完整长跑状态以对应压缩包的校验值及实测日志为准。'}
$intro=if($Chapter -ge 8){'打开「白湾寒潮.exe」，点岬海或「从部落开始」。按 K 查看科技与飞升，点「改变这里」试用局地干涉。快速体验和文明故事保留原来的起点。'}else{"打开「白湾寒潮.exe」。想静静观察，直接点岬海降落。想马上看到本期玩法，点星球左侧「文明故事」，选「$scenario」。"}
if($tag -in '星工版','烘光版'){$intro='打开「白湾寒潮.exe」，点「戴森球 · 模型展厅」或按 F6 查看巨构，Esc 返回。选「出生在旋转城的孩子」看客船和旋转城，「少到的一节舱段」看空间站，「一块矿石的去向」看造船厂。'}
if($Chapter -eq 16){$intro='打开「白湾寒潮.exe」，点「冰原上出现的第一片湖」或按 F7。按 J 看下一件事，F 跟随，Tab 切换轨道、飞临和湖岸。点「到 10 年」再切换右上方的三条历史。停机一线满十年断电，继续观察才能看到退湖。'}
if($Chapter -eq 17){$intro='打开「白湾寒潮.exe」，点「熄灭后又亮起的码头」或按 F8。先按 J 看议会表决，F 跟随在途船只，Tab 切换视角。从「旧港」可以追查建造家庭，等方舟后代调查后，再决定旧港的去向。'}
$guide=@"
白湾寒潮　$tag　$version

从「$scenario」开始

$intro
地表按 N 打开「文明观察」，空格暂停，数字 1、2、3 分别选 1、4、12 倍速。拖动看四周，滚轮拉近，点居民、工人或车辆跟随。Esc 退出当前面板。按 B 看设施，E 看资源，T 看拓荒。
进入故事后，左上 A、B 可切到另一条同时间的历史。按钮上的年份是观察节点，点击会推进时间并暂停。两边都能自己继续玩。要留住这段历史，请在切换故事、回原世界或退出游戏前用上方「存档」另存。
点「回到原世界」返回。故事中的操作不会推进原来的世界。存档保存当前这一条历史，读回后可继续生活。要再比较两个原始开局，重新从文明故事进入。
$(if($Chapter -eq 8){"百川版 0.9.19 存档可直接读取，建议另存到空槽并保留旧历史。"} )如需接续更早的档案，请先在旧版于年初暂停并命名保存，在本版按 F2 打开完整界面，从存档页选择「接续旧版」。会新建分支，保留旧文件。不同故事沿用各自首发规则。以本版全部机制自由发展请直接点星球。
$display
更多说明见随包的玩法文件。反馈表保存在本机，按自己的节奏试玩即可。

$(if($Chapter -ge 14){'工业故事与普通世界分别计时。预设「繁忙港」单列测试。星系全景压缩航程距离，基座与同步站只在适建天体启用，停电时保留在途货物。'})
$($story.Replace('#','').Trim())
"@
if($Chapter -ge 9){
    $guide=$guide.Replace('不同故事沿用各自首发规则。','旧故事存档可在年中接续，沿用存档原规则。新开的三个航程故事采用修订规则。')
}
if($Chapter -ge 10){
    $guide=$guide.Replace('打开「白湾寒潮.exe」，点岬海或「从部落开始」。','开场点右下角「白湾的第一颗气象卫星」，或按 O 跟随普通世界中的气象星。点岬海可从部落开始。').Replace('请先在旧版于年初暂停并命名保存','请先在旧版命名保存').Replace('旧故事存档可在年中接续，沿用存档原规则。','普通档仅在安全年初升级。年中、飞行中、远汐与旧故事档沿用原规则。')
}
if($Chapter -ge 11){
    $guide="开场右下点「三颗卫星与探路船」，按 J 看关键事件。按 I 可在普通世界跟随在轨目标。已有气象任务或留轨旧星的初轨档沿用原规则。`r`n"+$guide
}
if($Chapter -ge 12){
    $guide="点开场右下「少到的一节舱段」，观察同一笔订单的三条历史。按 J 推进，U 进出空间站，点空接口查看工厂、补发船和安装状态。`r`n"+$guide
}
if($Chapter -ge 13){
    $guide="点开场右下「远汐的两处冰原」，按 J 推进，F 跟随母船和巡视车，Tab 比较选址。按 P 回到探冰任务。普通世界满足条件时自主出发。`r`n"+$guide
}
if($Chapter -ge 14){
    $guide="点开场右下「一块矿石的去向」，按 J 推进，F 跟随货批，Tab 反查来源，L 返回工业现场。普通世界由文明决定是否开采，按 L 观察。`r`n"+$guide
}
if($Chapter -ge 15){
    $guide="开场选「出生在旋转城的孩子」。按 J 看下一件事，F 跟随，Tab 打开家谱。点击船票可查登船和到港，切到断供一线对照同一家庭。普通世界按 M 查看旋转城。`r`n"+$guide
}
if($Chapter -ge 16){$guide="白湾寒潮　$tag　$version`r`n`r`n$intro`r`n`r`n"+$story.Replace('#','').Replace('**','').Trim()+"`r`n`r`n$stability"}
$guide | Set-Content -Encoding utf8 "$docs\$tag-试玩说明.txt"
$base=Get-Content "$docs\拓荒版-版本与默认配置.txt" | Select-Object -First 13
$line=($base -join [Environment]::NewLine).Replace('拓荒版',$tag).Replace('0.9.13',$version).Replace('F1.0',$rule).Replace('格式 6',"格式 $format")
if($Chapter -ge 5){$line=$line.Replace("帧率上限 60","帧率跟随屏幕   垂直同步开启")}
if($Chapter -ge 7){
    $line=$line.Replace('默认窗口 1280 × 720','窗口依可用工作区选择 1280 × 720、1920 × 1080 或 2560 × 1440')
}
$play="地表按 N 看文明。在太空开局点「文明故事」进入本期场景「$scenario」。历史场景以首发规则重演。"
if($Chapter -ge 8){
    $line=$line.Replace('默认双城合作','默认从部落开始').Replace('点星球仍然进入双城合作。','点岬海也可从部落开始。双城合作请点「快速体验」。')
    $play='地表按 K 看科技与飞升，按 N 看文明观察。星球旁「文明故事」保留旧场景，按首发规则重演。'
}
if($Chapter -ge 9){$play=$play.Replace('按首发规则重演','旧档按原规则重演，新航程采用修订规则')}
if($Chapter -ge 10){$play='初轨版专属入口在岬海右下方，点「白湾的第一颗气象卫星」。'+$play}
if($Chapter -ge 11){$play='选「三颗卫星与探路船」看巡天计划。普通世界按 I 打开在轨追踪。'+$play.Replace('初轨版专属入口','气象卫星入口')}
if($Chapter -ge 12){$play='选「少到的一节舱段」跟随建设，普通世界按 U 看空间站。'+$play}
if($Chapter -ge 14){$play='点击「一块矿石的去向」或在工业发展后按 L 观察采矿与造船。'+$play}
if($Chapter -ge 13){$play='选「远汐的两处冰原」跟随考察。普通世界按 P 看行星际探索。'+$play}
if($Chapter -ge 15){$play='选「出生在旋转城的孩子」跟随一家三代。普通世界按 M 观察旋转城。'+$play}
if($Chapter -eq 16){$play='F7 进入远汐行星工程。F6 打开模型展厅。'+$play}
if($Chapter -eq 17){$play='F8 进入恒星工程与远航，F7 进入远汐行星工程。F6 打开独立模型展厅。'+$play}
$compat=if($Chapter -eq 8){'与百川版共用存档，0.9.18 及更早的档案目录独立。'}else{'旧版目录互相独立。'}
if($tag -eq '星工版'){$compat='与旋城版 0.14.0 共用 S5.0 存档目录。'}
if($tag -eq '烘光版'){$compat='与旋城版 0.14.0、星工版 0.14.1 共用 S5.0 存档目录。'}
@($line,$display,"本版存档位于 %APPDATA%\Godot\app_userdata\白湾寒潮\$saveDir。$compat",
    $play) |
    Set-Content -Encoding utf8 "$docs\$tag-版本与默认配置.txt"
(Get-Content "$docs\拓荒版-反馈表.html" -Raw).Replace('0.9.13',$version).Replace('拓荒版',$tag).Replace('F1.0',$rule).Replace('格式 6',"格式 $format").TrimEnd() |
    Set-Content -Encoding utf8 "$docs\$tag-反馈表.html"
@"
白湾寒潮　$tag　$version　规则 $rule　存档格式 $format

星球气候与聚落按整数模拟秒推进，资源按季变化，人口和主要收支在年结核对。地表地图会按缩放和遮挡合并远景细节。居民、班组、运载任务分别查实，画面中一个居民形象不保证一比一显示全城人数。
文明故事可自由操作。A、B 分支在切换时推进到同一时刻，第一次追赶长历史可能需要等待。条件变化后实际发展可能偏离原来的观察节点。不同场景的放大规模单列测试，不改普通开局。样档仅供核对，游戏内可直接进入故事，无需复制文件。
旧档必须先经原规则重演，年初新分支才启用新规则。$(if($Chapter -ge 10){'排除自动快照。损坏主档可从有效备份另建旧规则分支。'}else{'备份和自动快照不会批量接续。'})$stability

$($story.Replace('#','').Trim())
"@ | Set-Content -Encoding utf8 "$docs\$tag-模拟规则与已知限制.txt"
