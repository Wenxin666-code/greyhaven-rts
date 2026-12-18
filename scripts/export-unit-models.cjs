// Uses the approved tank's offline renderer; never overwrites archived artwork.
const fs=require('fs'),path=require('path'),http=require('http');
const {chromium}=require(process.env.PLAYWRIGHT_MODULE||'playwright');
const args=process.argv.slice(2),revision=(args.find(a=>a.startsWith('--revision='))||'--revision=04').split('=')[1];
const freight=args.includes('--freight');
if(!['03','04'].includes(revision))throw Error('Supported revisions: 03, 04');
const root=path.resolve(__dirname,'..'),source=freight?'freight-v02':`units-v${revision}`,out=path.join(root,'art/source',source);
const packed=freight?path.join(root,'game/assets/freight-model'):path.join(out,'packed');
const server=http.createServer((req,res)=>{const p=path.resolve(root,'.'+decodeURIComponent(new URL(req.url,'http://localhost').pathname));if(!p.startsWith(root+path.sep)){res.writeHead(403);return res.end();}res.setHeader('Content-Type',p.endsWith('.js')?'text/javascript':p.endsWith('.png')?'image/png':'text/html');fs.createReadStream(p).on('error',()=>{res.writeHead(404);res.end();}).pipe(res);});
let browser;
(async()=>{
 await new Promise(r=>server.listen(0,'127.0.0.1',r));browser=await chromium.launch({channel:'msedge',headless:true});const page=await browser.newPage();
 page.on('pageerror',e=>{throw e;});await page.goto(`http://127.0.0.1:${server.address().port}/art/source/${source}/index.html`);
 fs.mkdirSync(packed,{recursive:true});
 if(!freight)fs.mkdirSync(path.join(out,'models'),{recursive:true});
 const specs=await page.evaluate(()=>UnitMaster.specs),filter=args.filter(a=>a!=='--freight'&&!a.startsWith('--revision='));const audit={},footprints={};
 for(const key of filter)if(!specs[key])throw Error('Unknown unit: '+key);
 for(const key of Object.keys(specs).filter(k=>k!=='heavy-round'&&(!filter.length||filter.includes(k)))){
  if(key==='heavy-launcher'){
   audit[key]={};
   for(const [action,motion] of [['drive',null],['deploy',{count:32,angle:Math.PI/4,empty:false}],['empty',{count:32,angle:Math.PI/4,empty:true}]]){
    for(const layer of ['base','paint']){
     const result=await page.evaluate(([k,l,m])=>TankBake.bake(l,k,m),[key,layer,motion]);
     const name=`${key}-${action}-${layer}`;
     fs.writeFileSync(path.join(packed,name+'.png'),Buffer.from(result.png.split(',')[1],'base64'));
     audit[key][name]=result.margins;
     if(action==='deploy'&&result.sockets.length)
      fs.writeFileSync(path.join(packed,key+'-muzzle.csv'),'frame,noseX,noseY,tailX,tailY\n'+result.sockets.map((p,i)=>[i,...p].join(',')).join('\n')+'\n');
     console.log(`${name}: ${result.margins.length} views passed bounds`);
    }
   }
   const flight=await page.evaluate(()=>TankBake.bake('base','heavy-round',{count:16,angle:Math.PI/2}));
   fs.writeFileSync(path.join(packed,'heavy-launcher-projectile-base.png'),Buffer.from(flight.png.split(',')[1],'base64'));
   fs.writeFileSync(path.join(packed,'heavy-launcher-projectile.csv'),'frame,noseX,noseY,tailX,tailY\n'+
    flight.sockets.map((p,i)=>[i,...p].join(',')).join('\n')+'\n');
   audit[key]['heavy-launcher-projectile-base']=flight.margins;
   console.log(`heavy-launcher-projectile-base: ${flight.margins.length} views passed bounds`);
   continue;
  }
  const modes=freight?(key==='engine'?['base','paint']:['base']):specs[key].foot?['base','paint']:['base','paint','wreck'];
  audit[key]={};for(const mode of modes){
   const r=await page.evaluate(([m,k])=>TankBake.bake(m,k),[mode,key]);fs.writeFileSync(path.join(packed,`${key}-${mode}.png`),Buffer.from(r.png.split(',')[1],'base64'));audit[key][mode]=r.margins;
   if(r.sockets.length)fs.writeFileSync(path.join(packed,key+'-muzzle.csv'),'frame,x,y\n'+r.sockets.map((p,i)=>[i,...p].join(',')).join('\n')+'\n');
   if(r.footprint)footprints[key]=r.footprint;
   console.log(`${key}/${mode}: ${r.margins.length} views passed bounds`);
  }
  if(!freight)fs.writeFileSync(path.join(out,'models',key+'.json'),JSON.stringify(await page.evaluate(k=>TankBake.model(k),key)));
 }
 const auditFile=path.join(out,'audit.json'),previous=fs.existsSync(auditFile)?JSON.parse(fs.readFileSync(auditFile,'utf8')):{};
 fs.writeFileSync(auditFile,JSON.stringify({...previous,...audit},null,2));
 if(Object.keys(footprints).length){
  const file=path.join(out,'ground-footprints.json'),previous=fs.existsSync(file)?JSON.parse(fs.readFileSync(file,'utf8')):{};
  fs.writeFileSync(file,JSON.stringify({...previous,...footprints},null,2)+'\n');
  console.log(JSON.stringify(footprints));
 }
})().catch(e=>{console.error(e);process.exitCode=1;}).finally(async()=>{if(browser)await browser.close();server.close();});
