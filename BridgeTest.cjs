// Exercise the extension protocol using synthetic VS Code documents only.
const fs=require("fs"),path=require("path"),vm=require("vm"),assert=require("assert");
const root=fs.mkdtempSync(path.join(process.cwd(),"test-bridge-")),dir=path.join(root,"PowerPilot","Bridge");
let poll,sub,dirty=true;
const mod={exports:{},process:{pid:101,env:{LOCALAPPDATA:root}},console,setTimeout:()=>{},setInterval:f=>poll=f,clearInterval:()=>{},require:x=>x==="vscode"?{workspace:{isTrusted:true,textDocuments:[
 {isDirty:true,isUntitled:true,getText:()=>"हिन्दी text"},
 {get isDirty(){return dirty},fileName:"temp.txt",uri:{scheme:"file"},save:async()=>{dirty=false;return true}},
 {isDirty:true,uri:{scheme:"untested-remote"}}
]}}:require(x)};
vm.runInNewContext(fs.readFileSync(path.join(__dirname,"bridge.js"),"utf8"),mod);
mod.exports.activate({subscriptions:{push:x=>sub=x}});
(async()=>{
 const id="ab".repeat(16);
 fs.writeFileSync(path.join(dir,"101.ready.request"),id);
 await poll();
 const rows=JSON.parse(fs.readFileSync(path.join(dir,id+".json"),"utf8"));
 assert(rows.length===3&&rows[0].text==="हिन्दी text"&&!rows[0].ok&&rows[1].ok&&!rows[2].ok);
 sub.dispose();
 console.log("PASS   VS Code bridge mock: text recovery, trusted file save and unsupported URI");
})().catch(e=>{console.error(e);process.exitCode=1});
