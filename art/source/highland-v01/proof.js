// Offline proof renderer. All images come from the same V09 camera and lights.
window.HighlandProof=(()=>{
  const bake=BuildingBakeV08, art=HighlandArt;
  const blue=[62,133,190];
  function canvas(w,h) {
    const c=document.createElement('canvas');
    c.width=w;c.height=h;
    const ctx=c.getContext('2d',{willReadFrequently:true});
    ctx.imageSmoothingQuality='high';return ctx;
  }
  function read(src) {
    const i=new Image();i.src=src;return i.decode().then(()=>i);
  }
  async function tint(frame,color=blue) {
    const [base,paint]=await Promise.all([read(frame.base),read(frame.paint)]);
    const {width:w,height:h}=base,c=canvas(w,h);
    c.drawImage(paint,0,0);
    const mask=c.getImageData(0,0,w,h).data;
    c.clearRect(0,0,w,h);c.drawImage(base,0,0);
    const im=c.getImageData(0,0,w,h);
    for(let i=0;i<im.data.length;i+=4){
      if(!im.data[i+3]) continue;
      const a=mask[i+3]/im.data[i+3];
      for(let j=0;j<3;j++)im.data[i+j]-=mask[i+j]*a*(1-color[j]/255);
    }
    c.putImageData(im,0,0);return c.canvas;
  }
  // Expand the capture, retaining the original pixels per tile and world transform.
  const cell=576,ratio=320/cell,anchor=[cell/2,220/ratio];
  const layout={cell,anchor,span:224,layerScale:{base:2,paint:2,shadow:1},foundation:[4,4]};
  function snapshot(yaw,size=cell*2){
    art.turn=yaw;
    const root=art.current,spec=BuildingMasterV08.specs[root.userData.key];
    const pad=root.userData.key==='highland';
    const saved=root.scale.clone();
    try{
      if(pad)root.scale.multiplyScalar(ratio);
      const frame=bake.endpoint(false,size);
      frame.shadow=shimenShadow(root,spec);
      frame.cell=pad?cell:320;
      frame.anchor=pad?anchor:[160,220];
      return frame;
    }finally{
      root.scale.copy(saved);
      root.updateMatrixWorld(true);
    }
  }
  async function hero(yaw) {
    const f=snapshot(yaw,1024);
    const [l,t,r,b]=f.audit.bounds;
    const out=canvas(Math.max(676,r-l+88),Math.max(482,b-t+72));
    const x=Math.round((out.canvas.width-l-r)/2),y=Math.round((out.canvas.height-t-b)/2)-10;
    if(l+x<16||t+y<16||r+x>out.canvas.width-16||b+y>out.canvas.height-16)throw Error('Hero clipped');
    out.fillStyle='#202c32';out.fillRect(0,0,out.canvas.width,out.canvas.height);
    out.drawImage(await read(f.shadow),x,y,1024,1024);
    out.drawImage(await tint(f),x,y);
    return {image:out.canvas.toDataURL(),audit:f.audit};
  }
  // V09 checks opaque mesh bounds. Shadows can be too faint for that threshold.
  function checkShadow(ctx,label){
    const {width:w,height:h}=ctx.canvas;
    const rgba=ctx.getImageData(0,0,w,h).data;
    const opaque=(x,y)=>rgba[4*(y*w+x)+3]>0;
    for(let i=0;i<w;i++){
      if(opaque(i,0)||opaque(i,h-1)||opaque(0,i)||opaque(w-1,i))
        throw Error('Clipped shadow: '+label);
    }
  }
  async function prepareProof(){
    const result={};
    const poses=[['a',-115],['b',125],['c',5]];
    for(const [slot,yaw] of poses){
      const frame=snapshot(yaw),shadow=canvas(cell,cell);
      shadow.drawImage(await read(frame.shadow),0,0,cell,cell);
      checkShadow(shadow,slot);
      frame.shadow=shadow.canvas.toDataURL();
      result[slot]=frame;
    }
    for(const key of ['post','factory']){
      await bake.open(key);result[key]=snapshot(0,640);
    }
    const canvasSize=[1120,750],s=24*.87*1.55;
    const board=canvas(...canvasSize),atlas=await read('../isometric/ground.png');
    function pattern(i){
      const w=atlas.width/2,h=atlas.height/2,c=canvas(w,h);
      c.drawImage(atlas,i%2*w+2,Math.floor(i/2)*h+2,w-4,h-4,0,0,w,h);
      const tile=board.createPattern(c.canvas,'repeat');
      tile.setTransform(new DOMMatrix().scale(.32*1.55,.22*1.55));return tile;
    }
    const yard=pattern(1),road=pattern(3);
    board.fillStyle=pattern(0);board.fillRect(0,0,...canvasSize);
    board.fillStyle='#58633a38';board.fillRect(0,0,...canvasSize);
    function patch(x,y,w,d,fill) {
      board.beginPath();
      for(const [u,v] of [[-w,-d],[w,-d],[w,d],[-w,d]])
        board.lineTo(x+(u-v)*s/2,y+(u+v)*s/4);
      board.closePath();board.fillStyle=fill;board.fill();
      board.fillStyle=fill===road?'#2f383846':'#827c6d2d';board.fill();
    }
    patch(560,510,40,2.3,road);
    board.beginPath();board.moveTo(0,230);board.lineTo(1120,790);
    board.strokeStyle='#c6ab737d';board.lineWidth=2.4;board.setLineDash([25,35]);
    board.stroke();board.setLineDash([]);
    // Preserve the three azimuths. Compress only the distance between
    // samples so that the actual factory, post and all three poses fit.
    const units=poses.map(([slot,yaw])=>{
      const a=(135-yaw)*Math.PI/180;
      return [slot,495+335*Math.cos(a),481+167.5*Math.sin(a),4,4];
    });
    units.push(['post',135,406,1,1],['factory',845,249,3,2]);
    units.sort((a,b)=>a[2]-b[2]);
    for (const [,x,y,w,d] of units)patch(x,y,w+.92,d+.92,yard);
    const bodies=[];
    for (const [key,x,y,w,d] of units){
      const f=result[key],k=(w+d)*s/224;
      const [l,t,r,b]=f.audit.bounds.map(v=>v*.5);
      const [ax,ay]=f.anchor;
      if(x+(l-ax)*k<4 || y+(t-ay)*k<4 || x+(r-ax)*k>board.canvas.width-4 ||
         y+(b-ay)*k>board.canvas.height-4) throw Error('Clipped scale proof: '+key);
      const dst=[x-ax*k,y-ay*k,f.cell*k,f.cell*k];
      board.drawImage(await read(f.shadow),...dst);
      bodies.push([await tint(f),...dst]);
    }
    for (const args of bodies)board.drawImage(...args);
    return {scene:board.canvas.toDataURL(),layout,slots:poses.map(([slot,yaw])=>({slot,yaw,...result[slot]}))};
  }

  // Import the actual animation tracks, then compare playback at 60 Hz with
  // the preview poses. Checking the rear grilles catches an incorrect parent.
  function verifyClips(test,root){
    const names=['Crown','Slide','MantleL','MantleR','GrilleL','GrilleR','FlashOrigin','Cast pad'];
    const nodes=names.map(name=>[root.getObjectByName(name),test.getObjectByName(name)]);
    const mixer=new THREE.AnimationMixer(test);
    const clips=test.animations;
    for(const id of ['Fire','TurnAndFire']){
      const clip=THREE.AnimationClip.findByName(clips,id);
      if(!clip)throw Error('Missing animation '+id);
      const start=id==='Fire'?0:HighlandMotion.lead;
      const action=mixer.clipAction(clip);
      action.reset().setLoop(THREE.LoopOnce,1).play();
      action.clampWhenFinished=true;
      for(let i=0;i<=Math.round(clip.duration*60);i++){
        const t=i/60;
        mixer.setTime(t);
        test.updateMatrixWorld(true);
        HighlandMotion.pose(root,t-start,start>0,0);
        root.updateMatrixWorld(true);
        for(const [src,dst] of nodes){
          const a=src.matrixWorld.elements,b=dst.matrixWorld.elements;
          if(a.some((v,j)=>Math.abs(v-b[j])>.00002))throw Error(id+' at '+i+' differs on '+src.name);
        }
      }
      action.stop();
    }
    BuildingMasterV08.pose(root,'idle',0);
  }
  async function master(){
    art.turn=0;
    const data=bake.model(),root=art.current;
    const geos=new Set();
    root.traverse(node=>{if(node.geometry)geos.add(node.geometry)});
    data.geometries=Array.from(geos,g=>{
      const copy=new THREE.BufferGeometry().copy(g);copy.uuid=g.uuid;
      const output=copy.toJSON();copy.dispose();return output;
    });
    delete data.shapes;
    const textures=new Map(data.textures.map(t=>[t.uuid,t.image]));
    const images=new Map();
    for(const mat of data.materials)if(mat.map){
      const name=['wall','concrete'].includes(mat.name)?'cast-concrete':'coated-armor';
      images.set(textures.get(mat.map),'../../buildings-v09/materials/'+name+'.png');
    }
    for(const img of data.images){
      if(!images.has(img.uuid))throw Error('Missing material');
      img.url=images.get(img.uuid);
    }
    const loader=new THREE.ObjectLoader().setResourcePath(new URL('../highland-v01/models/',document.baseURI).href);
    const test=await loader.parseAsync(data);
    const before=new THREE.Box3().setFromObject(root),after=new THREE.Box3().setFromObject(test);
    if(!test.getObjectByName('Crown')||before.min.distanceTo(after.min)>.0001||before.max.distanceTo(after.max)>.0001)
      throw Error('Reimported master changed shape');
    verifyClips(test,root);
    return data;
  }

  async function portable({three,exporter}){
    const map=document.createElement('script');map.type='importmap';
    map.textContent=JSON.stringify({imports:{three}});document.head.append(map);
    const {GLTFExporter}=await import(exporter);
    const clone=art.current.clone(true);
    const materials=new Map(),lines=[];
    clone.traverse(node=>{
      if(node.isLineSegments){lines.push(node);return}
      if(!node.isMesh)return;
      const src=node.material;
      if(!materials.has(src.name)){
        const m=src.clone();m.name=src.name;
        if(m.userData.factionPaint)m.color.setHex(0x3e85be);
        m.userData={factionPaint:!!src.userData.factionPaint};
        m.bumpMap=null;materials.set(src.name,m);
      }
      node.material=materials.get(src.name);
    });
    for(const line of lines)line.removeFromParent();
    const bytes=await new GLTFExporter().parseAsync(clone,{binary:true,trs:true,maxTextureSize:1024,animations:clone.animations});
    return await new Promise((ok,fail)=>{
      const r=new FileReader();r.onload=()=>ok(r.result.split(',')[1]);r.onerror=fail;
      r.readAsDataURL(new Blob([bytes]));
    });
  }
  return {hero,prepareProof,master,portable,snapshot,tint,read,canvas};
})();
