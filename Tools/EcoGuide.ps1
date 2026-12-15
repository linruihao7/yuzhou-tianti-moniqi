#requires -Version 7
# Build an offline companion from the actual two timelines and the viewport captures.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$reports = Join-Path (Split-Path $PSScriptRoot) 'Reports'
$folder = Join-Path $reports '资源版-生态观察'
$days = Get-Content -LiteralPath "$reports\资源版-对账\林场逐日对照.csv" | Select-Object -Skip 1
if ($days.Count -ne 2212) { throw '缺少林场对照日期' }
$points = for ($n=0; $n -lt $days.Count; $n++) {
    $row = $days[$n].Split(',')
    if ($row[0] -cne '甲乙'[$n % 2].ToString() -or [int]$row[1] -ne [Math]::Floor($n/2)) { throw "分支日期不匹配 $n" }
    if ([int]$row[9] -ne ([int]$row[10]+[int]$row[11]+[int]$row[12]) -or
        (26+[int]$row[8]) -ne ([int]$row[5]+[int]$row[9])) { throw "林场未对平 $n" }
    '['+($row[2,3,5,6,9,10,11,12,13,14] -join ',')+']'
}
$html = @'
<!doctype html>
<html lang="zh-CN">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>白湾观察手册 · 林场的两种结局</title>
<style>
:root{color-scheme:dark;--bg:#09191f;--panel:#10262d;--rule:#2a454b;--soft:#aac3c5;--a:#81e4cf;--b:#ffcb78}
*{box-sizing:border-box}
body{margin:0;background:var(--bg);color:#f4f4e9;font:16px/1.75 "Microsoft YaHei UI","PingFang SC",sans-serif}
main{width:min(1160px,92%);margin:auto}
a{color:var(--a);text-decoration:none}
a:hover{text-decoration:underline}
nav,footer,.bar,.row,.options{display:flex;align-items:center;flex-wrap:wrap;gap:.6rem 1.25rem}
nav,footer{justify-content:space-between;padding:1.25rem 0;font-size:.9rem}
nav{border-bottom:1px solid var(--rule)}
b,.mint,.label{color:var(--a)}
.label{font-size:.8rem;letter-spacing:.12em;font-weight:700}
h1,h2,h3,p,figure{margin:0}
h1,h2{font-family:"STZhongsong","Songti SC",serif;font-weight:500;line-height:1.35}
h1{font-size:clamp(2.5rem,4vw,3.5rem);margin:.6rem 0 1rem}
h2{font-size:clamp(1.75rem,3vw,2.6rem);margin:.3rem 0 .6rem}
p,figcaption,footer,small{color:var(--soft)}
.hero,.pair{display:grid;gap:2rem;align-items:center;grid-template-columns: .85fr 1.4fr}
section,header{padding:clamp(2rem,5vw,4rem) 0;border-bottom:1px solid var(--rule)}
img{display:block;width:100%;aspect-ratio:16/9;border-radius:8px;background:#12282f}
figure{min-width:0}
figcaption{font-size:.9rem;margin:.6rem 0 0}
.play{display:inline-block;background:var(--b);color:#142229;font-weight:700;padding:.68em 1.2em;border-radius:6px;margin:1.35rem 0}
kbd{display:inline-block;line-height:1.5;background:var(--panel);border:1px solid #446268;border-radius:5px;padding:0 .35em;color:#fff}
button,select{font:inherit;font-size:.94rem;background:var(--panel);color:inherit;border:1px solid var(--rule);cursor:pointer;border-radius:7px;padding:.42em .95em}
button:hover,button[aria-pressed=true],select:hover{color:var(--a);border-color:var(--a)}
button[aria-pressed=true]{background:#1b4145}
:focus-visible{outline:3px solid var(--b);outline-offset:3px}
.options{gap:.5rem;margin:1.2rem 0}
.pair{grid-template-columns:2.3fr 1fr;align-items:start}
#explain{padding-top:1rem}
#explain h3{font-size:1.5rem;margin:.25rem 0 .65rem}
#explain p{min-height:6.2em}
#pages{margin:1.3rem 0}
.bar{justify-content:space-between;margin:1.6rem 0 .6rem}
.gold{color:var(--b)}
.panel{border:1px solid var(--rule);border-radius:12px;padding:clamp(.65rem,2vw,1.6rem);background:var(--panel);margin:1rem 0}
svg{display:block;width:100%;height:240px;cursor:crosshair;touch-action:pan-y}
input{width:100%;margin:.45rem 0;accent-color:var(--a);cursor:pointer}
.row{justify-content:space-between}
output,strong,td{font-variant-numeric:tabular-nums}
output{font-weight:700}
.summary{color:#f3edd6;margin:.7rem 0;font-size:1.04rem}
.table{overflow-x:auto}
table{width:100%;border-collapse:collapse;white-space:nowrap;text-align:right}
td,th{border-top:1px solid var(--rule);padding:.68em .5em}
th{text-align:right;color:var(--soft);font-weight:400}
td:first-child,th:first-child{text-align:left}
.guide{display:grid;grid-template-columns:1fr 1fr 1fr;gap:1.5rem;margin:1.5rem 0}
.guide div{border-top:2px solid var(--rule);padding-top:1rem}
.guide p{margin-top:.4rem}
@media(max-width:820px){.hero,.pair,.guide{grid-template-columns:1fr;gap:1rem}#explain p{min-height:0}svg{height:190px}td,th{font-size:.86rem}.row{gap:.35rem}button{padding:.4em .66em}#explain{padding:0}}
</style>
<main>
<nav><strong>白湾寒潮　/　地表观察手册</strong><span class="row"><a href="#walk">现场</a><a href="#compare">逐日对照</a><a href="#land">百年记录</a></span></nav>
<header class="hero">
<div><div class="label">岬海　·　白湾　/　资源版 0.9.12</div>
<h1>林场的两种结局</h1>
<p>如果林道封了，工人会立刻停下来吗？从第 3 年春天出发，跟一批木材走到城里。再回到同一天，看看仓库装满以后，森林和城镇各自发生了什么。</p>
<a class="play" href="../资源版-林场的两种结局.mp4">▶　看五分钟实机演示</a>
<p>进游戏后点星球降落，按 <kbd>E</kbd>，选「林地」里的「白湾示例 · 第 3 年」。</p>
</div>
<figure><a href="1920x1080/16a-采伐面.png"><img src="1280x720/16a-采伐面.png" alt="白湾林场的工人、树桩和运木车"></a><figcaption>沿着采伐面找树桩。画面中的树木按林地比例绘制，实际余量以右侧记录为准。</figcaption></figure>
</header>
<section id="walk"><div class="label">01　/　跟着一批货走</div><h2>从林缘到码头</h2>
<p>选择地点和时刻，点击画面可查看 1080p 原图。下面的画面来自几段独立观察。</p>
<div class="options" id="places"></div>
<div class="pair"><figure><a id="full" target="_blank" rel="noopener"><img id="picture" alt="现场截图"></a></figure>
<div id="explain"><div class="label" id="chapter"></div><h3 id="title"></h3><p id="caption"></p><div class="options" id="pages"></div>
<small>在实况里按 <kbd>B</kbd> 查看城外设施。用「收藏这里」记一个位置。切换镜头时，原地照常发展。</small></div></div>
</section>
<section id="compare"><div class="label">02　/　同一片林地，两份历史</div><h2>路通了，积压还在吗？</h2>
<p>种子 20261212。A 一直通行，B 只改林道，满仓 90 天后复通。拖动滑块或点图选日期，切换指标查看货物流向。所有数值来自这两份存档的逐日记录。</p>
<div class="bar"><div class="row"><b>━　A 通行</b><strong class="gold">┄　B 封路后复通</strong></div>
<label>观察　<select id="mode"><option value="5">场内存货</option><option value="7">累计进城</option><option value="2">可采林木</option><option value="3">幼林</option><option value="4">累计采伐</option><option value="6">车上货物</option><option value="8">累计满仓天数</option></select></label></div>
<div class="panel">
<div class="row"><output id="date" for="day"></output><span id="shown"></span></div>
<svg id="chart" role="img" aria-label="两条分支逐日数值曲线"></svg>
<input id="day" type="range" min="0" max="1105" value="650" aria-label="起点之后的天数">
<div class="row"><small>第 3 年 · 第 1 天</small><small>第 6 年 · 第 11 天</small></div>
<div class="options" id="milestones"></div>
<p class="summary" id="story"></p>
<div class="table"><table><thead><tr><th>林道</th><th>可采</th><th>幼林</th><th>已采</th><th>场存</th><th>车载</th><th>进城</th><th>满仓天数</th><th>场存峰值</th></tr></thead><tbody id="numbers"></tbody></table></div>
</div>
<p>采伐、进城和满仓时间从分支起点累计。满仓天数在这里保留一位小数，游戏内只显示满整天的部分。初始场存和车载均为零，因此每行的「已采」都等于「场存＋车载＋进城」。曲线重叠时能看见两色相间的线。</p>
<div class="guide">
<div><b>起点后 28 天</b><p>两边都采完了第一份木材。A 已经装车，B 把它留在场内。封路先改变了运输。</p></div>
<div><b>起点后 650 天</b><p>两片林地都还剩 14 份成熟木材。B 堆满 12 份后停工，A 已送到城里 10 份。</p></div>
<div><b>复通满一年</b><p>B 有 5 份木材还在库里，送进城的比 A 少 6 份。它保留了 1 份额外的成熟林木。换个年份，结果会跟着变化。</p></div>
</div>
<p>游戏内点击「播放」，用 <kbd>←</kbd> <kbd>→</kbd> 切换分支，<kbd>空格</kbd> 暂停，<kbd>Esc</kbd> 返回实况。示例不会推进你的世界。「快进到变化」会推进实况。</p>
</section>
<section id="land"><div class="label">03　/　百年记录</div><h2>矿脉耗尽后，再等一场雨</h2>
<p>这是另一组未封路的白湾双城记录。白湾与石脊各有自己的矿脉，共用水源与渔场。</p>
<div class="guide">
<div><b>第 9 年　矿层耗尽</b><p>白湾原来的 88 份矿石全部采完。矿工撤岗，司机还要运完最后一批。新住户迁回来，也不会长出新矿。</p></div>
<div><b>第 10 年　两地分水</b><p>年初还剩 20 份水，雨雪又补入 20 份。白湾分得 21 份，石脊分得 19 份。两地草场覆盖率跌到 65% 和 61%。</p></div>
<div><b>第 11 年　流域回补</b><p>用水后流域还剩 53 份，草场分别恢复到 69% 和 65%。看看此后的年份，森林、矿脉和草场的恢复速度有什么不同。</p></div>
</div>
<div class="row"><a href="../资源版-对账/白湾石脊年账.csv">两地百年收支表 ↗</a><a href="../资源版-对账/林场逐日对照.csv">林场逐日原表 ↗</a><a href="../../Docs/资源版-生态细则.md">资源计算细则 ↗</a></div>
</section>
<footer><span>白湾寒潮　·　E1.0　·　所有数据和画面均可离线查看</span><a href="#">回到页首 ↑</a></footer>
</main>
<script>
'use strict';
const $=id=>document.getElementById(id);
const tours=[
['工人和车辆',['08-伐木工-100','伐木工','点工人能看到班组和工号。林场每完成一批作业，成熟林木才减少，产出的木材先进入场内。'],['09-运木车','装车','货物装车，场存减少。跟着车往城里走，看看还剩多少货在路上。'],['10-卸货','进城','只有卸车时才记录送达。这批货在年末计入文明材料一次。']],
['林地恢复',['16a-采伐面','树桩','看工棚左边的空地。树桩标记近来采过的地方，工人继续沿林缘作业。'],['16b-新林','新苗','对照上一张，在同一片采伐面寻找刚冒出的新苗。'],['17-幼林','幼林','水分和气候合适时，新苗逐渐长大。幼林要等成熟后才有木材可采。'],['18-再生','成林','留意本年长成了多少。气候和水源限制恢复速度。'],['20-深夜','深夜','日夜交替，工棚和道路仍在原来的位置。'],['21-远景','远景','拉开镜头，看工地、道路和城镇之间的距离。']],
['矿场遗址',['12-矿层-100','矿层','坑口和采掘面随矿层变化。比较剩余矿量、场内存矿和在途货物。'],['19-矿脉采尽','采尽','余矿见底，尚未送达的货物仍可继续清运。'],['23-旧矿镇','迁出前','切换到一段迁居记录。记下原来矿镇的坑口位置。'],['24-迁走后','迁出后','住户离开，地块仍记得当初的开采。'],['25-返回后','再迁入','回到同一处坑口。矿量仍为零，矿场没有重新派工。']],
['流域与草场',['13-春水-100','春水','白湾和石脊使用同一份水。比较两区时，流域余量只能算一次。'],['16-渠井','渠井','沿渠井观察灌溉区域。供水不足时，草场和收成会随季节变化。']],
['两港渔船',['22-双港-001','春季第 1 天','两处泊位共用同一片海。看右侧的鱼群、本区捕捞和船载。'],['22-双港-034','春季第 34 天','两船出海，收网时从鱼群扣除渔获。白湾船上已有 2 份鱼，此时还没入粮仓。'],['22-双港-060','春季第 60 天','船回到码头，白湾已卸下 2 份。只有卸货才能计入收成。'],['22-双港-306','冬季','休渔期间，船留在港内，鱼群继续受适温和季节影响。']]]
function buttons(target,labels,fn,choice){
 const holder=$(target);holder.replaceChildren();
 labels.forEach((txt,i)=>{const btn=document.createElement('button');btn.textContent=txt;btn.setAttribute('aria-pressed',i===choice);btn.onclick=()=>fn(i);holder.append(btn)});
}
function selectPage(i,j){
 const [name,...pages]=tours[i], [stem,t,c]=pages[j];
 buttons('places',tours.map(x=>x[0]),k=>selectPage(k,0),i);
 buttons('pages',pages.map(x=>x[1]),k=>selectPage(i,k),j);
 $('chapter').textContent=name+'　/　'+(j+1)+' · '+pages.length;
 $('title').textContent=t;$('caption').textContent=c;
 $('picture').src='1280x720/'+stem+'.png';$('picture').alt=t;$('full').href='1920x1080/'+stem+'.png';
}
const points=[__POINTS__], stops=[0,28,650,740,800,1105], day=$('day'), chart=$('chart');
let idx,top,width,height;
function layout(){
 idx=Number($('mode').value);top=4*Math.max(1,Math.ceil(Math.max(...points.map(row=>row[idx]))/4));
 width=chart.clientWidth;height=chart.clientHeight;
 const X=t=>36+t*(width-45)/1105, Y=v=>height-14-(height-32)*v/top;
 let html='';
 for(let k=0;k<5;k++){
  let y=Y(top*k/4);html+='<path stroke="#385158" stroke-width="1" d="M36 '+y+'H'+(width-9)+'"/>';
  html+='<text fill="#aac3c5" text-anchor="end" font-size="12" x="28" y="'+(y+4)+'">'+top*k/4+'</text>';
 }
 for(const t of [650,740,800])html+='<path stroke="#8a9eab" stroke-dasharray="2 6" d="M'+X(t)+' 10 V'+(height-14)+'"/>';
 for(let b=0;b<2;b++){
  let d='';
  for(let i=0;i<=1105;i++)d+=(i?'H':'M')+X(i).toFixed(2)+(i?'V':' ')+Y(points[2*i+b][idx]).toFixed(2);
  html+='<path d="'+d+'" fill="none" stroke="'+(b?'#ffcb78':'#81e4cf')+'" stroke-width="2.8" stroke-dasharray="'+(b?'6 5':'none')+'"/>';
 }
 chart.innerHTML=html+'<path id="cursor" stroke="white" stroke-width="1.6" d="M0 2V'+height+'"/>';
 paint();
}
function paint(){
 const t=Number(day.value),a=points[t*2],b=points[t*2+1],fmt=(row,k)=>k===8?row[k].toFixed(1):row[k];
 $('cursor').setAttribute('transform','translate('+(36+t*(width-45)/1105)+' 0)');
 $('date').textContent='第 '+a[0]+' 年 · 第 '+a[1]+' 天　/　起点后 '+t+' 天';
 $('shown').textContent='A　'+fmt(a,idx)+'　　B　'+fmt(b,idx)+(idx===8?' 天':' 份');
 $('numbers').innerHTML=[a,b].map((row,n)=>'<tr><td class="'+(n?'gold':'mint')+'">'+(n?t<740?'B 封路':'B 复通':'A 通行')+'</td>'+row.slice(2).map((_,j)=>'<td>'+fmt(row,j+2)+'</td>').join('')+'</tr>').join('');
 $('story').textContent=t<28?'封路已经生效。第一批木材还在加工，两边的货物数量相同。':t<650?'A 可以随车送货。B 继续采木，等待仓库装满。':t<740?'B 的仓库已满。看看路还要封多久，以及此时的林木余量。':t<800?'B 已复通。司机还需要装车、行驶和卸货，城里才能收到木材。':'B 已经重新送货。此刻两座城累计收到的木材相差 '+Math.abs(a[7]-b[7])+' 份。';
 Array.from($('milestones').children).forEach((node,j)=>node.setAttribute('aria-pressed',stops[j]===t));
}
buttons('milestones',['起点','首次货差','满仓','复通','首次送达','一年后'],n=>{day.value=stops[n];paint()},2);
chart.onclick=e=>{day.value=Math.round(1105*(e.clientX-chart.getBoundingClientRect().left-36)/(width-45));paint()};
day.oninput=paint;$('mode').onchange=layout;window.addEventListener('resize',layout);selectPage(0,0);layout();
</script>
</html>
'@
foreach($m in [regex]::Matches($html,"'([0-9]{2}[ab]?-[^']+)'")) {
    foreach($resolution in '1280x720','1920x1080') {
        if (!(Test-Path -LiteralPath "$folder\$resolution\$($m.Groups[1].Value).png")) { throw "缺少截图 $m" }
    }
}
Set-Content -LiteralPath "$folder\白湾观察手册.html" -Value $html.Replace('__POINTS__',($points -join ',')) -Encoding utf8
"GUIDE_OK records=$($points.Count) $folder"
