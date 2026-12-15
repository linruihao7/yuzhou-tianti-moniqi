#requires -Version 7.0
# Local comparison of the two release traces and the full QA05 run.
param([switch]$Ecology,[switch]$Frontier)
$ErrorActionPreference = 'Stop'
$reports = Join-Path (Split-Path $PSScriptRoot) 'Reports'
function Get-RunTimes([string]$name) {
    $rows = Import-Csv -LiteralPath (Join-Path $reports "$name-帧间隔.csv")
    if ($rows.Count -ne 1619) { throw "Incomplete trace for $name" }
    for ($i=0; $i -lt $rows.Count; $i++) {
        if ([int]$rows[$i].frame -ne $i+1) { throw "Missing frame in $name" }
        [Math]::Round(1000*[double]$rows[$i].ms)
    }
}
$before = if ($Frontier) { '资源版' } elseif ($Ecology) { '流畅版' } else { '街巷版' }
$after = if ($Frontier) { '拓荒版' } elseif ($Ecology) { '资源版' } else { '流畅版' }
$old = Get-RunTimes $before
$new = Get-RunTimes $after
$run = Import-Csv -LiteralPath (Join-Path $reports "$after-远汐双文明-600s.csv")
$summary = Get-Content -LiteralPath (Join-Path $reports "$after-远汐双文明-600s.txt") -Raw
if ($Ecology -or $Frontier) {
    $sha = ((Get-Content -LiteralPath "$reports\$after-SHA256.txt" -Raw) -split '\s+')[0]
    if (!$summary.Contains("SHA256 $sha")) { throw 'QA05 与当前构建不一致' }
}
if ([double]$run[-1].elapsed_ms -lt 600000 -or !$summary.Contains('PACE_OK ') -or
    !$summary.Contains("frames=$($run.Count) ")) { throw 'QA05 not complete' }
# Each row is one ten-second interval, grouped by the beginning of the frame.
$blocks = for ($n=0;$n -lt 60;$n++) { ,([Collections.Generic.List[double]]::new()) }
$last = 0.0
foreach ($row in $run) {
    $k = [Math]::Min(59,[Math]::Floor($last/10000))
    $blocks[$k].Add([double]$row.frame_ms)
    $last = [double]$row.elapsed_ms
}
$stats = for ($n=0;$n -lt 60;$n++) {
    $sample = $blocks[$n]
    if ($sample.Count -eq 0) { throw "Empty time slot $n" }
    $sample.Sort()
    $mean = ($sample | Measure-Object -Average).Average
    ,@([Math]::Round($mean,3),$sample[[Math]::Ceiling(.95*$sample.Count)-1],$sample[-1],$sample.Count)
}
if ($summary -notmatch 'PACE_OK .*?p95_ms=([\d.]+) worst_pause_ms=([\d.]+) .*?years=(\d+) replay_equal=True') { throw 'Missing summary' }
$values = @{ before=$old; after=$new; blocks=$stats; p95=[double]$Matches[1]; pause=[double]$Matches[2]; years=[int]$Matches[3]; frames=$run.Count } | ConvertTo-Json -Depth 4 -Compress
$html = @'
<!doctype html>
<html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>白湾寒潮 · 地表加速实测</title>
<style>
*{box-sizing:border-box}body{margin:auto;background:#0e1720;color:#f0f6f9;font:16px/1.65 system-ui,"Microsoft YaHei",sans-serif;max-width:1130px;padding:5vh 4vw 72px;font-variant-numeric:tabular-nums}
header{border-bottom:1px solid #344856;padding-bottom:18px}h1{font-size:clamp(28px,4vw,44px);line-height:1.22;margin:14px 0}h2{margin:32px 0 10px;font-size:22px}p{color:#b4c8d4;margin:6px 0 18px}
small,footer{color:#a4b9c7;font-size:14px}small{letter-spacing:1px}.mint,a{color:#74e0c8}.amber{color:#efb37b}
nav{display:flex;flex-wrap:wrap;gap:8px;margin:12px 0 20px}button{background:#192a38;color:#e4edf2;border:1px solid #426176;border-radius:7px;padding:8px 15px;cursor:pointer;font:inherit}
button[aria-pressed=true]{background:#74e0c8;color:#0a2222;border-color:transparent;font-weight:bold}
.grid{display:grid;grid-template-columns:repeat(3,1fr);gap:10px;margin:18px 0}article{border:1px solid #304553;border-radius:9px;background:#142431;padding:12px 18px;color:#c2d4e0}
b{display:block;font-size:clamp(17px,2.25vw,26px);line-height:1.5;color:white}figure{margin:0;background:#111f2a;border:1px solid #314452;border-radius:10px;padding:8px}
svg{display:block;width:100%;touch-action:pan-y;cursor:crosshair}svg text{font:14px system-ui;fill:#a4bbcc}figcaption{color:#c3d7e2;font-size:14px;padding:0 10px 7px;min-height:28px}
footer{margin-top:24px;border-top:1px solid #344856;padding-top:16px}a{margin-right:18px}strong{color:#edf4f8}
@media(max-width:640px){body{padding:20px 12px}.grid{grid-template-columns:1fr;gap:5px}article{display:flex;align-items:center;justify-content:space-between;padding:8px}svg text{font-size:20px}button{padding:6px;font-size:14px}}
</style>
<header><small>白湾寒潮　/　0.9.11 流畅版　/　2026-12-13</small>
<h1>地表加速实测</h1>
<p>1920 × 1080　·　帧率上限 60　·　RTX 5070 Ti　·　私有桌面静音运行</p>
<strong>读图时，曲线越低越流畅。</strong> 虚线是 33 毫秒目标，P95 表示 95% 的帧耗时不超过这个值。</header>
<h2>相同操作下的前后对照</h2>
<p><span class="amber">━　0.9.10 街巷版</span>　　 <span class="mint">━　0.9.11 流畅版</span>　　 每个点是一帧，包含首次落地和跨年时的停顿。</p>
<nav aria-label="选择区间"><button data-from="851" data-to="1143">地表 4 倍速</button><button data-from="693" data-to="850">跟随与回到全景</button><button data-from="571" data-to="689">首次落地</button><button data-from="1" data-to="1619">完整短测</button></nav>
<div id="compare" class="grid"></div>
<figure><svg id="first" viewBox="0 0 960 290" role="img" aria-label="每帧耗时对照，毫秒"></svg><figcaption id="read"></figcaption></figure>
<p>横轴按帧号对齐。两版在相同帧号执行操作，推进的游戏时间随实机帧耗时变化。可移动指针或轻触查看数据。</p>
<h2>连续 10 分钟 · 远汐双文明</h2>
<p>进入地表后，每 10 秒换一次速度，依次循环 1 倍、4 倍和 12 倍。每秒缩放 4 次，每 10 秒暂停并恢复一次。</p>
<div id="qa" class="grid"></div>
<figure><svg id="second" viewBox="0 0 960 290" role="img" aria-label="每十秒的帧耗时分布，毫秒"></svg><figcaption id="ten"></figcaption></figure>
<p><span class="mint">━　每段 P95</span>　　 <span class="amber">━　每段最长帧</span>　　 每段 10 秒。上方全程 P95 由全部帧直接计算。</p>
<p id="replay"></p>
<footer><a href="街巷版-帧间隔.csv">旧版逐帧数据</a><a href="流畅版-帧间隔.csv">新版逐帧数据</a><a href="流畅版-远汐双文明-600s.csv">长测逐帧数据</a><a href="流畅版-远汐双文明-600s.txt">长测日志</a></footer>
<script>
const D=__DATA__, by=id=>document.getElementById(id), fmt=x=>(Math.round(x*100+1e-8)/100).toFixed(2)
function cards(id,rows){by(id).innerHTML=rows.map(([label,value])=>'<article>'+label+'<b>'+value+'</b></article>').join('')}
function chart(id,read,old,now,xTick,details){
 const svg=by(id), n=old.length, hi=Math.max(40,Math.ceil(Math.max(...old,...now)*1.08/10)*10)
 const X=i=>55+881*i/(n-1), Y=v=>247-217*v/hi
 let nodes=''
 for(let j=0;j<=4;j++){
  const y=Y(hi*j/4),i=Math.round((n-1)*j/4)
  nodes+='<path stroke="#2b414f" d="M55 '+y+' H936"/><text text-anchor="end" x="45" y="'+(y+5)+'">'+(hi*j/4)+'</text>'
  nodes+='<text x="'+X(i)+'" y="273" text-anchor="middle">'+xTick(i)+'</text>'
 }
 nodes+='<text x="6" y="17">毫秒</text><path stroke="#b9cad1" stroke-dasharray="5 6" d="M55 '+Y(33)+' H936"/>'
 const line=(data,color)=>'<polyline fill="none" stroke="'+color+'" stroke-width="1.65" stroke-linejoin="round" points="'+data.map((v,i)=>X(i).toFixed(2)+','+Y(v).toFixed(2)).join(' ')+'"/>'
 svg.innerHTML=nodes+line(old,'#efb37b')+line(now,'#74e0c8')+'<path stroke="#d1e2ee" opacity=".65"/><circle r="4" fill="#efb37b"/><circle r="4" fill="#74e0c8"/>'
 const [p,c]=svg.querySelectorAll('circle'), guide=p.previousElementSibling
 function show(i){
  guide.setAttribute('d','M'+X(i)+' 27 V247')
  for(const [dot,v] of [[p,old[i]],[c,now[i]]]){dot.setAttribute('cx',X(i));dot.setAttribute('cy',Y(v))}
  by(read).textContent=details(i)
 }
 svg.onpointermove=svg.onpointerdown=e=>{
  const pt=new DOMPoint(e.clientX,e.clientY).matrixTransform(svg.getScreenCTM().inverse())
  show(Math.max(0,Math.min(n-1,Math.round((pt.x-55)*(n-1)/881))))
 }
 show(now.indexOf(Math.max(...now)))
}
const buttons=document.querySelectorAll('nav button')
for(const button of buttons)button.onclick=()=>{
 for(const b of buttons)b.setAttribute('aria-pressed',String(b===button))
 const from=+button.dataset.from,to=+button.dataset.to,x=[D.before,D.after].map(v=>v.slice(from-1,to).map(a=>a/1000))
 const both=f=>x.map(f).join(' → ')
 cards('compare',[['P95 · 毫秒',both(a=>fmt([...a].sort((p,q)=>p-q)[Math.ceil(a.length*.95)-1]))],['超过 33 毫秒 · 帧',both(a=>a.filter(v=>v>33).length)],['最长帧 · 毫秒',both(a=>fmt(Math.max(...a)))]])
 chart('first','read',x[0],x[1],i=>from+i,i=>'第 '+(from+i)+' 帧　街巷版 '+fmt(x[0][i])+' 毫秒　流畅版 '+fmt(x[1][i])+' 毫秒')
}
buttons[0].click()
cards('qa',[['全程 P95',fmt(D.p95)+' 毫秒'],['最慢暂停反馈',fmt(D.pause)+' 毫秒'],['采集帧数',D.frames.toLocaleString('zh-CN')]])
chart('second','ten',D.blocks.map(r=>r[2]),D.blocks.map(r=>r[1]),i=>(i+1)*10+' 秒',i=>(i*10)+'–'+(i+1)*10+' 秒　'+[1,4,12][i%3]+' 倍速　'+D.blocks[i][3]+' 帧　P95 '+fmt(D.blocks[i][1])+' 毫秒　最长 '+fmt(D.blocks[i][2])+' 毫秒')
by('replay').textContent='测试期间完成 '+D.years+' 次年度结算。用相同种子在无画面模式下独立推进到同一模拟秒，逐年摘要和最终摘要全部一致。'
</script></html>
'@
if ($Frontier) {
    $html = $html.Replace('0.9.11','0.9.13').Replace('0.9.10','0.9.12').Replace('流畅版',$after).Replace('街巷版',$before)
    $html = $html.Replace('横轴按帧号对齐。','左侧为资源版 E1.0，右侧为拓荒版 F1.0，两次世界人口和聚落变化会有差异。横轴按帧号对齐。')
} elseif ($Ecology) {
    $html = $html.Replace('0.9.11','0.9.12').Replace('0.9.10','0.9.11').Replace('流畅版',$after).Replace('街巷版',$before)
    $html = $html.Replace('横轴按帧号对齐。','流畅版使用 M7.2，资源版使用 E1.0，前后两次运行的生态和城市状态会有差异。横轴按帧号对齐。')
}
[IO.File]::WriteAllText((Join-Path $reports "$after-帧耗时对照.html"), $html.Replace('__DATA__',$values))
