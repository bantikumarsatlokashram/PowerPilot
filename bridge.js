const fs = require('fs'), path = require('path'), v = require('vscode');
exports.activate = function(ctx) {
 const dir=path.join(process.env.LOCALAPPDATA,'PowerPilot','Bridge');
 fs.mkdirSync(dir,{recursive:true});
 const flag=path.join(dir,process.pid+'.ready'), req=flag+'.request';
 let busy=false;
 async function poll(){
  if(busy) return;
  busy=true;
  try {
   fs.writeFileSync(flag,'');
   if(!fs.existsSync(req)||Date.now()-fs.statSync(req).mtimeMs>10000)return;
   const id=fs.readFileSync(req,'utf8');
   if(!/^[a-f0-9]{32}$/.test(id))return;
   fs.unlinkSync(req);
   const rows=[];
   for(const d of v.workspace.textDocuments.filter(d=>d.isDirty)){
    try{
     if(d.isUntitled) rows.push({text:d.getText(),ok:false,detail:'Untitled text copied for recovery. Original remains open.'});
     else if(d.uri.scheme==='file'&&v.workspace.isTrusted){
       const ok=await d.save()&&!d.isDirty;
       rows.push({ok,detail:(ok?'Saved • ':'Check • ')+d.fileName});
     }else rows.push({ok:false,detail:'Check remote or untrusted document'});
    } catch(e){rows.push({ok:false,detail:String(e)})}
   }
   const dest=path.join(dir,id+'.json');
   fs.writeFileSync(dest+'.tmp',JSON.stringify(rows),{flag:'wx'});
   fs.renameSync(dest+'.tmp',dest);
   setTimeout(()=>{try{fs.unlinkSync(dest)}catch{}},30000);
  }catch(e){console.warn('PowerPilot',e.message)}
  finally{busy=false}
 }
 poll(); const t=setInterval(poll,1500);
 ctx.subscriptions.push({dispose(){clearInterval(t);try{fs.unlinkSync(flag)}catch{}}});
};
