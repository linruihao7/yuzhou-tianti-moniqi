#requires -Version 7
# Build an offline twin-history atlas from the released simulation traces.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$reports = Join-Path (Split-Path $PSScriptRoot) 'Reports'
$source = Join-Path $reports '拓荒版-对账'
function Read-Series([string]$prefix) {
    $history = @(Import-Csv -LiteralPath "$source\$($prefix)百年摘要.csv")
    $towns = @(Import-Csv -LiteralPath "$source\$($prefix)百年聚落图.csv")
    if ($history.Count -ne 100) { throw "缺少百年记录 $prefix" }
    $years = foreach($h in $history) {
        $all = @($towns | Where-Object 年 -eq $h.年)
        $resident = @($all | Where-Object 停止 -eq '0')
        if (($resident | Measure-Object 人数 -Sum).Sum + [int]$h.在途 -ne [int]$h.世界人口 -or
            $resident.Count -ne [int]$h.在住城镇) { throw "地图人口与模拟不符 $prefix $($h.年)" }
        $points = foreach($town in $all) {
            [ordered]@{id=[int]$town.编号;parent=[int]$town.母城;civ=[int]$town.文明;area=[int]$town.地区;
                born=[int]$town.创建;end=[int]$town.停止;people=[int]$town.人数;food=[int]$town.余粮;
                trade=$town.产业;ore=[int]$town.余矿;trees=[int]$town.可采木;why=$town.原因}
        }
        [ordered]@{year=[int]$h.年;pop=[int]$h.世界人口;away=[int]$h.在途;count=$resident.Count;towns=@($points)}
    }
    $years
}
$data = [ordered]@{a=@(Read-Series ''); b=@(Read-Series '封路')}
$json = ConvertTo-Json -InputObject $data -Depth 7 -Compress
$page = @'
<!DOCTYPE html>
<html lang="zh-CN">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>矿镇的第二次选择　·　岬海百年聚落图</title>
<style>
:root{color-scheme:dark;--bg:#081820;--tab:#102931;--bdr:#2a4850;--mint:#82e6cc;--gold:#ffce87;--dim:#b2c9ca;--ink:#f4f3e9}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:16px/1.72 "Microsoft YaHei UI","PingFang SC",sans-serif}
main{width:min(1200px,92%);margin:auto}header,section,footer,nav{border-bottom:1px solid var(--bdr);padding:2.5rem 0}
nav,footer,.row,.pills{display:flex;align-items:center;flex-wrap:wrap;gap:.6rem 1rem;justify-content:space-between}
nav,footer{padding:1.25rem 0;font-size:.92rem}a,em,b{font-style:normal;color:var(--mint)}a{text-decoration:none}a:hover{text-decoration:underline}
p,small,footer,figcaption{color:var(--dim)}small,figcaption{font-size:.89rem}h1,h2{font-family:"STZhongsong","Songti SC",serif;line-height:1.4;font-weight:500}
h1{font-size:clamp(2rem,3.8vw,3rem)}h2{font-size:clamp(1.65rem,2.8vw,2.35rem)}h1,h2,h3,p,figure{margin:0}
h1,h2,h3{margin:.35em 0}.no{font-size:.82rem;letter-spacing:.15em;color:var(--mint)}
header,.maps,.photo{display:grid;gap:1.5rem;align-items:center;grid-template-columns:1fr 1.35fr}
video,img{display:block;width:100%;background:#06151a;border-radius:9px;aspect-ratio:16/9}
.tag{display:inline-block;padding:.7em 1.2em;background:var(--gold);color:#14232b;border-radius:7px;font-weight:700;margin:1.2rem 0}
kbd{background:var(--tab);padding:.05em .5em;border-radius:5px;border:1px solid var(--bdr);font-size:1rem}
button{background:var(--tab);color:inherit;border-radius:6px;cursor:pointer;font:inherit;font-size:.94rem;line-height:1.5;border:1px solid var(--bdr);padding:.43em .8em}
:focus-visible{outline:2px solid var(--gold);outline-offset:3px}
button[aria-pressed=true],button:hover{border-color:var(--gold);color:var(--gold)}
#moment{color:var(--gold);font-size:1.3em}input{accent-color:var(--mint);width:100%;cursor:pointer;margin:.7rem 0}
#when{margin-top:1.5rem}.pills{gap:.5rem;justify-content:start;margin:.6rem 0 1.5rem}
.maps{grid-template-columns:1fr 1fr;align-items:start}
article{background:#0c2029;border:1px solid var(--bdr);border-radius:12px;padding:1rem;--tint:var(--mint)}
#b{--tint:var(--gold)}article h3{color:var(--tint);font-size:1.16rem}article p{font-size:.94rem}
.map{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:6px;margin:.95rem 0 1.2rem}
.tile{height:106px;padding:5px 2px;background:#132932;color:#92acb0;display:flex;flex-direction:column;justify-content:center;align-items:center;gap:3px;position:relative}
.tile.populated{background-color:#194038;color:var(--ink)}#b .populated{background-color:#3c382c}
.tile[aria-pressed=true]{border-color:var(--tint);box-shadow:inset 0 0 0 1px var(--tint)}
.tile span{color:var(--tint);font-size:1.03rem;line-height:1.4;font-weight:600}
.tile small{font-size:.75rem}.tile:empty:after{content:"·"}.tile i{font-style:normal;font-size:.74rem;color:var(--gold)}
.tile svg{height:20px;width:42px;fill:var(--tint)}
.details{border-top:1px solid var(--bdr);padding-top:.8rem;min-height:160px}
.details div+div{border-top:1px solid var(--bdr);padding-top:.65rem;margin-top:.65rem}
.details strong{color:var(--tint)}#note{border-left:2px solid var(--gold);padding:.45rem .9rem;margin-top:1.4rem;color:var(--ink)}
.photo{grid-template-columns:2fr 1fr;margin-top:1.5rem;align-items:start}#shotButtons{margin:1rem 0}
#shotCopy{font-size:1.02rem}.hint{margin-top:.8rem}figcaption{margin-top:.5rem}
@media(max-width:880px){header,.maps,.photo{grid-template-columns:1fr;gap:1.2rem}.details{min-height:0}.tile{height:100px}.tile span{font-size:.9rem}article{padding:.75rem}section,header{padding:1.65rem 0}button{padding:.4em .75em}}
</style>
<main>
<nav><strong>白湾寒潮　/　拓荒版 0.9.13</strong><div class="row"><a href="#map">百年聚落图</a><a href="#album">现场照片</a><a href="拓荒版-对账/矿镇逐年对照.csv">年度账表 ↗</a></div></nav>
<header>
<div><div class="no">岬海　·　白湾　/　种子 20261212</div>
<h1>矿镇的第二次选择</h1>
<p>第 8 年，白湾只剩 18 份矿。128 人带着口粮和工具过桥，去南谷寻找新家。如果矿场道路关闭，他们还会离开吗？</p>
<a class="tag" href="#map">在同一年对照两地 ↓</a>
<p>进游戏后点星球，按 <kbd>T</kbd> 打开「拓荒观察」。从底部示例进入，用方向键切换历史。</p>
</div>
<figure><video controls playsinline preload="metadata" poster="拓荒版-实地观察/1280x720/15-随队-100.png" src="拓荒版-矿镇的第二次选择.mp4"></video>
<figcaption>24 秒地表实机片段　·　变速观察　·　<a href="拓荒版-矿镇的第二次选择.mp4">单独播放</a></figcaption></figure>
</header>
<section id="map"><div class="no">01　/　两段自然演化的历史</div><h2>岬海百年聚落图</h2>
<p>两条历史只有一次干涉之差。B 在第 8 年开始时关闭白湾矿道，此后让世界自行演化。选择年份，再点任一地区，对照两条历史中的人口、余粮与产业。</p>
<div class="row" id="when"><button id="prev">← 上一年</button><output id="moment" for="year"></output><button id="next">下一年 →</button></div>
<input type="range" min="1" max="100" value="9" id="year" aria-label="年末时刻">
<div class="pills" id="years"></div>
<div class="maps"><article id="a"></article><article id="b"></article></div>
<p id="note"></p>
<p class="hint">地图按 12 个地区的邻接关系排布，每行首尾相邻。各格人数合计该地仍在住的聚落，队伍单独列在图顶。空格表示没有在住城镇。选中地区可看两地的城号，城号只在各自的历史内有效。</p>
</section>
<section id="album"><div class="no">02　/　地表现场</div><h2>一支队伍如何长成一座城</h2>
<div class="photo"><figure><a id="original" target="_blank" rel="noopener"><img id="shot" alt="拓荒实机截图"></a><figcaption>点开图片查看 1080p 原图。画面包括不同机位，以及一段单独的弃城与复兴样本。</figcaption></figure>
<div><h3 id="shotTitle"></h3><p id="shotCopy"></p><div class="pills" id="shotButtons"></div>
<p>同样的矿业条件下，若只关闭石脊林道，白湾仍派出 128 人。你也可以在第 9 年初调高光度到 1.25，观察缺粮折返。</p></div></div>
</section>
<footer><span>本地离线查看　·　F1.0</span><span class="row"><a href="拓荒版-对账/拓荒队收支.csv">队伍账本</a><a href="拓荒版-对账/百年聚落图.csv">A 百年记录</a><a href="拓荒版-对账/封路百年聚落图.csv">B 百年记录</a><a href="../Docs/拓荒版-拓荒细则.md">规则</a></span></footer>
</main>
<script>
'use strict';
const historyData=__DATA__;
const get=id=>document.getElementById(id), range=get('year');
const names=['白湾','石脊','雾岬','霜原','南谷','麦野','青川','月沼','松岚','灯屿','白鹭滩','暮林'];
const stages=[[1,'开局',0],[7,'勘察前',0],[8,'出发',0],[9,'建城',4],[11,'港镇与矿镇',4],[13,'示例结局',0],[18,'南谷转业',4],[37,'另一批人抵达',4],[50,'五十年',0],[100,'百年后',0]];
const shapes={'矿镇':'M2 18V9H8V18ZM10 18L19 4H24L31 18H26L21 9L15 18ZM32 18V6H37V18Z','港镇':'M1 13H39L32 19H8ZM18 1V11H6ZM21 2L34 11H21Z','农镇':'M1 11L12 3L23 11V18H15V13H10V18H2ZM25 9L32 2L39 9H38V18H26Z','混合镇':'M2 18V9H12V18ZM14 18V2H24V18ZM26 18V6H36V18Z'};
let focus=4;
function fillButtons(root,list,selected,act){
 const panel=get(root); panel.replaceChildren();
 list.forEach((item,i)=>{const button=document.createElement('button');button.textContent=item[1];button.setAttribute('aria-pressed',String(i===selected));button.onclick=()=>act(i);panel.append(button)});
}
function draw(k,n){
 const world=historyData[k][n-1],area=get(k);
 area.innerHTML='<h3>'+(k==='a'?'A　自然发展':'B　第 8 年起关闭矿道')+'</h3><p>'+world.count+' 座城　·　总人口 '+world.pop.toLocaleString('zh-CN')+'　·　在途或营地 '+world.away+' 人</p>';
 const grid=document.createElement('div');grid.className='map';
 names.forEach((name,j)=>{
  const here=world.towns.filter(p=>p.area===j), towns=here.filter(p=>!p.end), num=towns.reduce((s,t)=>s+t.people,0);
  const b=document.createElement('button');b.className='tile'+(towns.length?' populated':'');b.setAttribute('aria-pressed',String(j===focus));b.onclick=()=>{focus=j;redraw()};
  let text=name;
  if(towns.length)text+='<svg viewBox="0 0 40 20" aria-hidden="true"><path d="'+shapes[towns[0].trade]+'"/></svg><span>'+num+' 人</span><small>'+(towns.length===1?towns[0].trade:towns.length+' 座聚落')+'</small>';
  else if(n===8 && k==='a' && j===4)text+='<i>队伍在路上</i>';
  else if(here.length)text+='<i>旧址</i>';
  b.innerHTML=text;grid.append(b);
 });
 area.append(grid);
 const details=document.createElement('div');details.className='details';
 const here=world.towns.filter(t=>t.area===focus).sort((x,y)=>x.end-y.end);
 details.innerHTML='<strong>'+names[focus]+'　/　第 '+n+' 年末</strong>';
 if(!here.length)details.innerHTML+='<p>'+(n===8&&k==='a'&&focus===4?'白湾的队伍已经出发。南谷还没有常住人口。':'这里还没有登记过聚落。')+'</p>';
 for(const t of here)details.innerHTML+='<div><strong>城号 '+t.id+'　'+(t.end?'旧址':t.trade)+'</strong>　'+(t.civ===0?'白湾人':'石脊人')+(t.parent?' · 母城 '+t.parent:'')+
  '<p>第 '+t.born+' 年登记'+(t.end?'，第 '+t.end+' 年停止居住，末年 '+t.people+' 人':' · '+t.people+' 人 · 存粮 '+t.food+' · 余矿 '+t.ore+' · 可采木 '+t.trees)+'</p><small>'+t.why+'</small></div>';
 area.append(details);
}
function redraw(){
 const n=Number(range.value);get('moment').textContent='第 '+n+' 年末';
 get('prev').disabled=n===1;get('next').disabled=n===100;
 draw('a',n);draw('b',n);
 Array.from(get('years').children).forEach((el,i)=>el.setAttribute('aria-pressed',String(stages[i][0]===n)));
 const reasons={8:'白湾人口从 1,072 增至 1,083。A 留下 955 人，另有 128 人带走 28 份粮和 8 份工具。B 的 1,083 人全部留守。',9:'A 的南谷年末才正式登记。15 份存粮全来自队伍剩余口粮，这一年没有当地收成。',11:'矿层都已耗尽，两条历史的白湾都成了港镇。A 的南谷开始承担采矿工作。',13:'游戏示例在这一年的结算后结束。选中白湾或南谷查看两地的收支，再继续推进到第 18 年。',18:'南谷转为农镇。产业需要持续数年才会改变，短暂的丰歉不会立即改名。',37:'B 在这一年也有人来到南谷。240 人因缺粮迁入，新城没有余粮。A 的南谷已经存在 28 年，此时有 162 人，存粮 2,574 份。',100:'A 有 7 座聚落、3,861 人。B 的城数更多，共 8 座，人口为 3,726。选择石脊，还能看到两个文明在同一地区各自的收支。'};
 get('note').textContent=n<8?'干涉还没有发生。两段历史的年度摘要完全相同。':reasons[n]||'两条历史使用相同的自然变化规则。人口、产出和新城位置随各自的决策继续演化。';
}
const gallery=[
 ['03-勘察-100','勘察','查看附近三地的水源、资源、行程和承载空间。得分高的落点也可能因气候或通路被放弃。'],
 ['15-随队-100','随队','母城的人口已经减少。队伍沿道路和桥梁前进，离城的人不会在任一地上工。'],
 ['16-扎营','扎营','赶路 120 天后，队伍在南谷搭起帐篷。手上还有 26 份口粮。'],
 ['17-建临时仓库','临时仓库','立起仓房后，还剩 23 份口粮与 6 份工具。'],
 ['18-取水','取水','选择取水点。水源见底或携粮不足时，队伍会折返。'],
 ['19-修路','修路','工地连到原有通路。此时余粮 18 份、工具 3 份。'],
 ['20-建住房','住房','首排住房建成后，队伍等待年末登记。'],
 ['21-第一年','新城','新城从母城接过 128 人和 15 份余粮，原营地随街区施工逐步改变。'],
 ['25-矿镇','矿镇','实际矿货送达量支持了矿镇的装卸班组和货场。'],
 ['25-港镇','港镇','卸鱼和沿岸运输成为产业的一部分。留意海边的栈桥。'],
 ['25-农镇','农镇','矿业退下后，长期农业生产支撑了仓储与农田。'],
 ['27-旧址','弃置','另一段远汐历史中，连续断粮使旧城最后的居民消失。地块仍保留采尽后的矿量。'],
 ['28-复兴','重建','同一处地块再次有人定居。核对新城号和旧矿脉余量。'],
 ['29-历次居民','查沿革','在复兴的城镇里回看旧址，查看上一座城的最后一批居民和废弃原因。']];
function shot(i){
 const [file,title,copy]=gallery[i];get('shot').src='拓荒版-实地观察/1280x720/'+file+'.png';get('original').href='拓荒版-实地观察/1920x1080/'+file+'.png';
 get('shot').alt=title;get('shotTitle').textContent=title;get('shotCopy').textContent=copy;
 Array.from(get('shotButtons').children).forEach((b,j)=>b.setAttribute('aria-pressed',String(i===j)));
}
fillButtons('years',stages,-1,i=>{range.value=stages[i][0];focus=stages[i][2];redraw()});
fillButtons('shotButtons',gallery,0,shot);
range.oninput=redraw;get('prev').onclick=()=>{range.stepDown();redraw()};get('next').onclick=()=>{range.stepUp();redraw()};
redraw();shot(0);
</script></html>
'@
foreach ($ref in [regex]::Matches($page,"\['(\d\d-[^']+)'")) {
    foreach ($mode in '1280x720','1920x1080'){
        if (!(Test-Path -LiteralPath "$reports\拓荒版-实地观察\$mode\$($ref.Groups[1].Value).png")) {throw "缺少 $mode 图 $ref"}
    }
}
Set-Content -LiteralPath "$reports\拓荒版-百年聚落图.html" -Value $page.Replace('__DATA__',$json) -Encoding utf8
"ATLAS_OK histories=2 years=100"
