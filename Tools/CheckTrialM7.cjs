const fs=require('node:fs'), vm=require('node:vm'), assert=require('node:assert/strict');
const path=require("node:path");
const html=fs.readFileSync(path.join(__dirname,"../Docs/M7-试玩观察表.html"),"utf8");
// 只运行离线表单脚本。假记录、模拟的下载文件均只存在于本进程内存中。
assert.match(html,/connect-src 'none'/);
assert.doesNotMatch(html,/<script\s+src=/i);
const js=html.match(/<script>([\s\S]*?)<\/script>/)[1];
const context=vm.createContext({console,assert});
vm.runInContext(js.split("// 页面操作")[0],context);
vm.runInContext(String.raw`
const ts=Array.from({length:5},blank);
const baseline=summarize(ts);
assert.equal(baseline.done,0);
assert.match(baseline.verdict,/待收齐/);
for(let n=0;n<5;n++){
  Object.assign(ts[n],{code:"test-"+n,status:"complete",origin:"solo",result:n>=4?"help":"solo",
    history:n<2?"solo":"no",compare:n<3?"solo":"help",quote:"模拟原话",path:"模拟路径"});
  if(n<4) assert.match(summarize(ts).verdict,/待收齐/);
}
assert.equal(summarize(ts).verdict,"达到试玩标准");
assert.equal(summarize(ts).history,2);
assert.equal(summarize(ts).compare,3);
ts[3].origin="no";
assert.equal(summarize(ts).pass,3);
assert.equal(summarize(ts).verdict,"未达到试玩标准");
ts[3].origin="solo";
ts[4].status="partial";
assert.match(summarize(ts).verdict,/待收齐/);
ts[4].status="complete";
ts[4].code="tEst-2";
assert.equal(summarize(ts).done,3);
ts[4].code="test-4";
ts[0].issues.push(problem());
assert.equal(summarize(ts).done,4);
Object.assign(ts[0].issues[0],{severity:"blocker",steps:"模拟复现",impact:"流程卡住",owner:"体验组"});
assert.equal(summarize(ts).outstanding,1);
assert.equal(summarize(ts).done,5);
ts[0].issues[0].progress="passed";
assert.equal(summarize(ts).done,4);
ts[0].issues[0].fix="模拟复测";
assert.equal(summarize(ts).outstanding,0);
ts[0].quote="<script>bad()<"+"/script>\n# 伪造标题";
const encoded=JSON.stringify({schema,rows:ts});
assert.deepEqual(decode(encoded),ts);
assert.ok(markdown(ts,"模拟口述").includes('    # 伪造标题'));
assert.ok(markdown(ts,"模拟口述").includes('模拟复测'));
for(const tamper of [d=>d.schema="M3",d=>d.rows.pop(),d=>d.rows[0].quote=9,
   d=>d.rows[0].origin="toString",d=>d.pass=5,d=>d.rows[0].issues[0].severity="__proto__",
   d=>d.rows[0].path="X".repeat(2001), d=>d.rows[1].note="\u0001"]){
   const d=JSON.parse(encoded);tamper(d);assert.throws(()=>decode(JSON.stringify(d)));
}
console.log('T56_FORM_OK  start=0/5  independent=4/5  threshold=4  incomplete=pending  duplicate=excluded  json=roundtrip  invalid=8  issue=retest');
`,context);
// 最小 DOM 代替浏览器，核查页面按钮与导入、导出路径，不操作真实窗口。
class El{
 constructor(tag=""){this.tag=tag;this.kids=[];this.files=[]}
 append(...els){this.kids.push(...els)} add(o){this.append(o)}
 setAttribute(k,v){this[k]=v} querySelector(t){return this.kids.find(e=>e.tag===t)}
 replaceChildren(){this.kids=[]} click(){if(this.onclick)this.onclick()} remove(){}
}
const elements=Object.fromEntries([...html.matchAll(/\bid="([^"]+)"/g)].map(x=>[x[1],new El()]));
const nav=new El(),blobs=[];
const dom=vm.createContext({document:{getElementById:id=>elements[id],querySelector:()=>nav,createElement:t=>new El(t),body:new El()},
window:{addEventListener(){}},Option:El,URL:{createObjectURL(b){blobs.push(b);return "blob:memory"},revokeObjectURL(){}},
Blob,confirm:()=>true,setTimeout(){}});
vm.runInContext(js,dom);
(async()=>{
 assert.equal(elements.done.textContent,"0/5");assert.equal(nav.kids.length,5);
 elements.code.value="P1";elements.code.oninput();elements.add.click();assert.equal(elements.issues.kids.length,1);
 elements.issues.kids[0].kids[1].click();assert.equal(elements.issues.kids.length,0);
 nav.kids[1].click();assert.equal(elements.code.value,"");
 elements.save.click();assert.equal(blobs.length,1);const json=await blobs[0].text();assert.equal(JSON.parse(json).rows[0].code,"P1");
 elements.upload.files=[new Blob(["{}"])];await elements.upload.onchange();assert.match(elements.message.textContent,/原记录已保留/);
 nav.kids[0].click();assert.equal(elements.code.value,"P1");
 elements.code.value="P3";elements.code.oninput();
 elements.upload.files=[blobs[0]];await elements.upload.onchange();assert.equal(elements.code.value,"P1");
 elements.report.click();assert.equal(blobs.length,2);assert.match(await blobs[1].text(),/问题与复测清单/);
 console.log('T56_DOM_OK  tabs=5  issues=editable  invalidImport=preserved  exports=JSON+Markdown  network=none  written=0');
})().catch(e=>{console.error(e);process.exitCode=1});
