// Test the actual offline export without opening a browser, downloading a file or writing a player report.
const {readFileSync} = require("node:fs");
const vm = require("node:vm");
const assert = require("node:assert/strict");
const html = readFileSync(require("node:path").join(__dirname, "..", "Docs", "M8-反馈表.html"), "utf8");
assert.match(html, /connect-src 'none'/);
assert.doesNotMatch(html, /https?:|localStorage|XMLHttpRequest|fetch\(|WebSocket/);
const fields = [...html.matchAll(/<(?:select|input|textarea) name="([^"]+)"/g)].map(m=>m[1]);
assert.deepEqual(fields,["开局","影响","环境","操作","结果","补充"]);
let sent, clicked, file, freed, handler, saved;
const output = {};
const form = {
    addEventListener(name, fn){assert.equal(name,"submit"); handler=fn;},
    querySelector(name){assert.equal(name,"output"); return output;}
};
const document = {querySelector(q){assert.equal(q,"form");return form;},
    createElement(tag){assert.equal(tag,"a");return {click(){clicked=true;file=this.download;}};}};
const FormData = function(node){assert.equal(node,form);return fields.map(k=>[k,k==="补充"?"":k+" <校验> 🪐"]);};
const URL = {createObjectURL(data){saved=data;return "blob:memory";},
    revokeObjectURL(url){assert.equal(url,"blob:memory");freed=true;}};
vm.runInNewContext(html.match(/<script>([\s\S]*?)<\/script>/)[1],
    {Blob,URL,FormData,document,setTimeout:fn=>fn()},{timeout:1000});
handler({preventDefault(){sent=false;}});
(async()=>{
    assert.ok(clicked && freed && !sent);
    assert.match(file,/^白湾寒潮-反馈-\d+\.txt$/);
    assert.match(output.textContent,/下载目录/);
    const content = await saved.text();
    for (const key of fields.slice(0,5)) assert.ok(content.includes(key+" <校验> 🪐"));
    assert.ok(content.endsWith("补充\r\n未填"));
    console.log("M8_FORM_OK  inputs=6  utf8=yes  export=txt  network=none  saved_files=0");
})().catch(error=>{console.error(error);process.exitCode=1;});
