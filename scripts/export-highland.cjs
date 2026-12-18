// Offline game-art export. No game launch or local HTTP server.
const fs=require("node:fs"),path=require("node:path");
const {pathToFileURL}=require("node:url");
const root=path.resolve(__dirname,"../art/source/highland-v01");
const {chromium}=require("playwright");
function write(name,data){
  const file=path.join(root,name);
  fs.mkdirSync(path.dirname(file),{recursive:true});
  fs.writeFileSync(file,data);
}
const png=(name,url)=>write(name+".png",Buffer.from(url.split(",")[1],"base64"));
async function run(){
 const browser=await chromium.launch({channel:"msedge",headless:true,
   args:["--allow-file-access-from-files","--enable-unsafe-swiftshader"]});
 try {
  const page=await browser.newPage();
  page.on("pageerror",e=>{throw e;});
  await page.goto(pathToFileURL(path.join(root,"index.html")).href);
  const stats=await page.evaluate(()=>BuildingBakeV08.open('highland'));
  if(process.argv.includes('--fleet') || process.argv.includes('--yard') || process.argv.includes('--test-fleet')){
    // Import the Shimen crates without replacing the master captured by V09's baker.
    await page.evaluate(()=>window.summitMaster=BuildingMasterV08);
    await page.addScriptTag({path:path.join(root,"../shimen-v01/model.js")});
    await page.evaluate(()=>window.BuildingMasterV08=summitMaster);
    await page.addScriptTag({path:path.join(root,"freight.js")});
  }
  if(process.argv.includes('--fleet') || process.argv.includes('--test-fleet')){
    const preview=process.argv.includes('--test-fleet');
    const audit={};
    for(const kind of [2,3,4,0]){
      const data=await page.evaluate(async ({kind,preview})=>{
        const {canvas,snapshot,tint,read}=HighlandProof;
        const kit=BuildingMasterV08, color=[209,161,51];
        let vehicle,position;
        kit.pose=()=>{};
        kit.build=()=>{
          const k=ArchitectureKit.create('highland',{w:4,d:4});
          FreightWorks.hauler(k);
          position=FreightWorks.rig(k,kind?FreightWorks.store(k,kind):null);
          position(1,kind?0:1);
          return vehicle=HighlandArt.current=k.finish();
        };
        const stats=await BuildingBakeV08.open('highland');
        vehicle.scale.setScalar(1.8);
        async function draw(ctx,index,w,h,ax,ay,yaw,t,side){
          vehicle.rotation.y=Math.PI/4+yaw*Math.PI/16;
          position(side,t);
          const shot=snapshot(0,384), x=(index*w)%ctx.canvas.width,y=Math.floor(index*w/ctx.canvas.width)*h;
          const [l,top,r,b]=shot.audit.bounds;
          const sx=192-ax,sy=264-ay;
          if(l<sx||top<sy||r>=sx+w||b>=sy+h)throw Error('freight crop '+[kind,index,side,l,top,r,b,sx,sy,w,h]);
          const shadow=await read(shot.shadow);
          ctx.drawImage(shadow,sx/1.2,sy/1.2,w/1.2,h/1.2,x,y,w,h);
          ctx.drawImage(await tint(shot,color),sx,sy,w,h,x,y,w,h);
        }
        const road=canvas(8*192,4*176);
        for(let i=0;i<32;i++)await draw(road,i,192,176,96,117,i,kind?0:1,1);
        const sets=[];
        if(kind) for(const side of [-1,1]){
          const apron=canvas(256*(preview?4:10),208*(preview?2:8));
          const n=preview?8:80;
          for(let j=0;j<n;j++)await draw(apron,j,256,208,128-side*44,148,side*2,j/(n-1),side);
          sets.push(apron.canvas.toDataURL());
        }
        return {stats,road:road.canvas.toDataURL(),sets};
      },{kind,preview});
      audit[kind]=[data.stats.meshes,data.stats.triangles];
      const prefix=preview?'../../../.cache/summit-freight/':'packed/';
      png(prefix+'highland-road-'+kind,data.road);
      data.sets.forEach((d,i)=>png(prefix+'highland-lift-'+kind+'-'+i,d));
      if(preview)break;
    }
    return audit;
  }
  if(process.argv.includes('--yard')){
    await page.addScriptTag({path:path.join(root,"yard.js")});
    const sheet=await page.evaluate(async ()=>{
      const {canvas,snapshot,tint,read}=HighlandProof;
      const out=canvas(384*3,384*3),kit=BuildingMasterV08;
      const build=kit.build,pose=kit.pose,spec=kit.specs.highland;
      try{
        kit.pose=()=>{};
        // The lift works outside the pad. Frame its full 12-cell work area,
        // then match the projection density of the regular 4-cell pad.
        kit.specs.highland={...spec,w:12,d:12};
        for(let i=0;i<9;i++){
          kit.build=()=>HighlandArt.current=SummitYard(i);
          await BuildingBakeV08.open("highland");
          HighlandArt.current.scale.setScalar(3);
          const frame=snapshot(0,384);
          const x=i%3*384,y=Math.floor(i/3)*384;
          if(i!==8)out.drawImage(await read(frame.shadow),x,y,384,384);
          out.drawImage(await tint(frame),x,y);
        }
      }finally{kit.build=build;kit.pose=pose;kit.specs.highland=spec;}
      return out.canvas.toDataURL();
    });
    png('packed/highland-yard',sheet);
    return {yard:9};
  }
  if(process.argv.includes('--wreck')){
    // Keep the foundation in place. The ring falls in, the cladding separates
    // and the long silhouette breaks away onto the ground at the last yaw.
    const sheet=await page.evaluate(async ()=>{
      const {canvas,snapshot,tint,read}=HighlandProof;
      const out=canvas(3072,1536);
      const kit=BuildingMasterV08, pose=kit.pose;
      HighlandArt.time=-1;
      try {
        kit.pose=(root)=>{
          pose(root,'collapse',1);
          const crown=root.getObjectByName('Crown');
          for(const side of [-1,1]){
            const panel=root.getObjectByName(side<0?'MantleL':'MantleR');
            panel.position.set(side*.62,.06,side*.34);
            panel.rotation.z=-side*.58;
            panel.rotation.x=side*.18;
          }
          const tail=root.getObjectByName('Slide');
          const broken=tail.parent;
          broken.position.set(.18,.93,.12);
          broken.rotation.set(.16,-.12,.18);
          tail.rotation.set(-.14,.54,.37);
          tail.position.set(-.74,-.53,.06);
          const shell=root.getObjectByName('Upper silhouette');
          shell.position.set(-.25,.73,-.26);
          shell.rotation.z=.22;
          crown.position.y=-.08;
          root.updateMatrixWorld(true);
        };
        for(let i=0;i<32;i++){
          const frame=snapshot(i*11.25,384);
          const x=i%8*384,y=Math.floor(i/8)*384;
          out.drawImage(await read(frame.shadow),x,y,384,384);
          out.drawImage(await tint(frame,[48,69,80]),x,y);
        }
      } finally {kit.pose=pose;}
      return out.canvas.toDataURL();
    });
    png('packed/highland-wreck',sheet);
    return {directions:32,wreck:true};
  }
  if(process.argv.includes('--construction')){
    // Three rigid passes per site: pad, suspended assembly, seated assembly.
    // The runtime interpolates actual lift height every frame with no scaling.
    for(const [slot,angle] of [-112.5,123.75,0].entries()){
      const sheet=await page.evaluate(async angle=>{
        const {canvas,snapshot,tint,read}=HighlandProof;
        const out=canvas(384*3,384);
        const kit=BuildingMasterV08, pose=kit.pose;
        HighlandArt.time=-1;
        try {
          for(let i=0;i<3;i++){
            kit.pose=(model)=>{
              pose(model,'idle',0);
              for(const part of model.children) {
                const upper=part.name==='Crown';
                part.visible=i===2 || (i===1)===upper;
                part.traverse(node=>{if(node.isMesh)node.visible=part.visible;});
              }
              model.updateMatrixWorld(true);
            };
            const frame=snapshot(angle,384);
            if(i!==1)out.drawImage(await read(frame.shadow),i*384,0,384,384);
            out.drawImage(await tint(frame),i*384,0);
          }
        } finally {kit.pose=pose;}
        return out.canvas.toDataURL();
      },angle);
      png('packed/highland-build-'+slot,sheet);
    }
    return {construction:9};
  }
  if(process.argv.includes('--runtime')){
    for(let row=0;row<6;row++){
      const sheet=await page.evaluate(async row=>{
        const {canvas,snapshot,tint,read}=HighlandProof;
        const out=canvas(3072,1536);
        HighlandArt.time=[-1,1.16,.98,.81,.63,.18][row];
        for(let i=0;i<32;i++){
          const frame=snapshot(i*11.25,384);
          const x=i%8*384,y=Math.floor(i/8)*384;
          out.drawImage(await read(frame.shadow),x,y,384,384);
          out.drawImage(await tint(frame),x,y);
        }
        return out.canvas.toDataURL();
      },row);
      png('packed/highland-'+row,sheet);
    }
    const effects=await page.evaluate(()=>{
      HighlandFX.init();
      const c=HighlandProof.canvas(2048,1536);
      for(let i=0;i<48;i++){
        c.save();c.translate(i%8*256,Math.floor(i/8)*256);
        c.beginPath();c.rect(0,0,256,256);c.clip();
        const p={x:128,y:128,origin:{x:128,y:128},tip:{x:128,y:128},dir:{x:1,y:0},seed:231,s:22,t:0};
        if(i<24){p.t=i<7?i/30:.24+(i-7)*.115;HighlandFX.flash(c,p);}
        else {p.t=(i-24)*.085; HighlandFX.dust(c,p,false);HighlandFX.dust(c,p,true);}
        c.restore();
      }
      return c.canvas.toDataURL();
    });
    png('packed/highland-fx',effects);
    return {directions:32,poses:6,fx:48};
  }
  if(process.argv.includes('--motion')||process.argv.includes('--stills')){
    const dest=path.resolve(__dirname,'../.cache/highland-tools/preview');
    fs.mkdirSync(dest,{recursive:true});
    const stage=await page.evaluate(()=>HighlandStage.init());
    const test=process.argv.includes('--stills');
    const indices=test?[0,34,36,38,40,44,51,74,126,145,174,203]:
      Array.from({length:stage.total},(_,i)=>i);
    for(const index of indices){
      const jpg=await page.evaluate(i=>HighlandStage.frame(i),index);
      fs.writeFileSync(path.join(dest,'shot-'+String(index).padStart(3,'0')+'.jpg'),Buffer.from(jpg.split(',')[1],'base64'));
      if(index%15===0)report({frame:index,total:stage.total});
    }
    fs.writeFileSync(path.join(dest,'stage.json'),JSON.stringify(stage));
    if(!test)require('./encode-highland.cjs')();
    return {stage,frames:indices.length};
  }
  const hero=await page.evaluate(()=>HighlandProof.hero(-18));
  png("review/highland",hero.image);
  const back=await page.evaluate(()=>HighlandProof.hero(155));
  png("review/back",back.image);
  if(process.argv.includes('--quick'))return {stats,hero:hero.audit};
  const master=await page.evaluate(()=>HighlandProof.master());
  const glb=Buffer.from(await page.evaluate(options=>HighlandProof.portable(options),{
    three:pathToFileURL(path.join(path.dirname(require.resolve('three')),'three.module.js')).href,
    exporter:pathToFileURL(require.resolve('three/addons/exporters/GLTFExporter.js')).href,
  }),"base64");
  const check=await require("gltf-validator").validateBytes(new Uint8Array(glb),{maxIssues:20});
  if(check.issues.numErrors || check.issues.numWarnings)throw Error(JSON.stringify(check.issues.messages.slice(0,4)));
  const scene=JSON.parse(glb.subarray(20,20+glb.readUInt32LE(12)));
  const clips=scene.animations.map(a=>[a.name,a.channels.length]);
  if(JSON.stringify(clips)!==JSON.stringify([['Fire',4],['TurnAndFire',5]]))throw Error('Lost motion tracks');
  write("models/highland.glb",glb);
  write("models/highland.json",JSON.stringify(master));
  const proof=await page.evaluate(()=>HighlandProof.prepareProof());
  png("review/scale",proof.scene);
  const manifest={...proof.layout,slots:[]};
  for (const {slot,yaw,base,paint,shadow,audit} of proof.slots){
    const path="sprites/highland-"+slot;
    png(path+"-base",base);png(path+"-paint",paint);png(path+"-shadow",shadow);
    manifest.slots.push({slot,yaw,azimuth:(135-yaw+360)%360,paintFraction:audit.paintFraction});
  }
  write("sprites/layout.json",JSON.stringify(manifest,null,2)+"\n");
  return {stats,hero:hero.audit,manifest,clips,validated:[check.issues.numErrors,check.issues.numWarnings]};
 } finally {await browser.close()}
}
function report(r) {
 const message=JSON.stringify(r,null,2);
 if(process.env.HIGHLAND_REPORT)fs.writeFileSync(process.env.HIGHLAND_REPORT,message);
 else console.log(message);
}
run().then(report).catch(error=>{report({error:error.stack});process.exitCode=1});
