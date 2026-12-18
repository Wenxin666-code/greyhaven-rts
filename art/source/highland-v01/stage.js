// Standalone art reel, in game grid coordinates. No gameplay camera, units or HUD.
window.HighlandStage=(()=>{
  const {snapshot,read,canvas,tint}=HighlandProof,fx=HighlandFX,art=HighlandArt;
  const W=1440,H=900,FPS=30,cut=126,total=288;
  const close=[{x:967,y:620,s:87,yaw:-18,at:36,seed:231,turn:true}];
  const wide=[-115,125,5].map((yaw,i)=>{
    const az=(135-yaw)*Math.PI/180;
    return {x:694+304*Math.cos(az),y:545+152*Math.sin(az),yaw,s:24*.87*1.55,
      at:cut+[46,76,16][i],seed:933+i*235,turn:false};
  });
  function terrain(atlas,units){
    const c=canvas(W+64,H+64);
    const s=units[0].s,zoom=s/(24*.87);
    c.translate(32,32);
    function pattern(i){
      const w=atlas.width/2,h=atlas.height/2,d=canvas(w,h);
      d.drawImage(atlas,i%2*w+2,Math.floor(i/2)*h+2,w-4,h-4,0,0,w,h);
      const p=c.createPattern(d.canvas,'repeat');
      p.setTransform(new DOMMatrix().scale(.32*zoom,.22*zoom));
      return p;
    }
    const grass=pattern(0),slab=pattern(1),road=pattern(3);
    c.fillStyle=grass;c.fillRect(-32,-32,W+64,H+64);
    c.fillStyle='#3e4b3b46';c.fillRect(-32,-32,W+64,H+64);
    function pave(x,y,w,h,color){
      c.beginPath();for(const [u,v] of [[-w,-h],[w,-h],[w,h],[-w,h]])
        c.lineTo(x+(u-v)*s/2,y+(u+v)*s/4);
      c.closePath();c.fillStyle=color;c.fill();
    }
    const intercept=units===wide?255:612;
    pave(720,intercept+360,76,2.28,road);
    c.beginPath();c.moveTo(-40,intercept-20);c.lineTo(W+40,intercept+(W+40)*.5);
    c.strokeStyle='#d7c48f6d';c.lineWidth=s*.072;c.setLineDash([s*.73,s*.91]);c.stroke();c.setLineDash([]);
    for(const {x,y} of units){
      pave(x,y+2,5,5,'#22271978');pave(x,y,4.94,4.94,slab);
      pave(x,y,4.94,4.94,'#837e7024');
      c.strokeStyle='#312f2962';c.lineWidth=s*.02;
      for(let j=-1;j<=1;j++)for(const sign of [-1,1]){
        c.beginPath();
        for(const end of [-1,1])c.lineTo(x+(j*1.23+sign*end*2.465)*s,y+(j*1.23-sign*end*2.465)*s*.5);
        c.stroke();
      }
    }
    const shade=c.createRadialGradient(W*.5,H*.46,W*.185,W*.5,H*.46,W*.661);
    shade.addColorStop(0,'#0e171900');shade.addColorStop(1,'#09131565');
    c.fillStyle=shade;c.fillRect(-32,-32,W+64,H+64);
    return c.canvas;
  }

  const out=canvas(W,H),idle=new Map();
  let lamp;
  const stages=new Map();
  function point(o){
    const p=o.getWorldPosition(new THREE.Vector3());
    return {x:p.x-p.z,y:(p.x+p.z)*.5-Math.sqrt(1.5)*p.y};
  }
  function localPoint(u,p){return {x:u.x+u.s*p.x,y:u.y+u.s*p.y};}
  function set(u,t){
    art.turn=u.yaw;art.time=t;art.traverse=u.turn;
    BuildingMasterV08.pose(art.current,'idle',0);
  }
  async function init(){
    fx.init();
    const atlas=await read('../isometric/ground.png');
    lamp=new THREE.PointLight(0xffba72,0,6,1.55);
    art.current.parent.add(lamp);
    for(const units of [close,wide]){
      stages.set(units,terrain(atlas,units));
      for(const u of units){
        set(u,0);
        const tip=art.current.getObjectByName('FlashOrigin');
        u.origin=localPoint(u,point(tip));
        const delta=new THREE.Vector3(0,0,1).transformDirection(tip.matrixWorld);
        u.dir={x:delta.x-delta.z,y:(delta.x+delta.z)*.5-Math.sqrt(1.5)*delta.y};
      }
    }
    return {W,H,FPS,cut,total,cues:[...close,...wide].map(u=>u.at)};
  }
  async function model(u,t){
    // The starting pose of the turn and the final resting pose face different ways.
    const still=(!u.turn||t>=-.06)&&(t<0||t>=1.64);
    if(still&&idle.has(u))return idle.get(u);
    set(u,t);
    const tip=localPoint(u,point(art.current.getObjectByName('FlashOrigin')));
    const light=t<0?0:Math.pow(Math.max(0,1-t/.25),2);
    lamp.intensity=light*25;
    if(light){
      const v=art.current.getObjectByName('FlashOrigin').getWorldPosition(new THREE.Vector3());
      lamp.position.copy(v).multiplyScalar(320/576);lamp.position.y+=.54;
    }
    const frame=snapshot(u.yaw,u.turn?1024:672);
    const body=await tint(frame),shadow=await read(frame.shadow);
    const k=u.s*8/224;
    const rect=[u.x-frame.anchor[0]*k,u.y-frame.anchor[1]*k,frame.cell*k,frame.cell*k];
    const data={body,shadow,tip,rect};
    if(still)idle.set(u,data);
    return data;
  }
  async function frame(index){
    const units=index<cut?close:wide,shots=[];
    let dx=0,dy=0;
    for(const u of units){
      const t=(index-u.at)/FPS;
      const pic=await model(u,t);
      shots.push({...u,...pic,t});
      if(t>=0&&t<.5){
        const j=u.s*.125*Math.exp(-t*9);
        dx-=j*u.dir.x*Math.cos(t*63);
        dy+=j*(.74*Math.sin(t*75+.64)-u.dir.y*.37*Math.cos(t*63));
      }
    }
    out.save();out.translate(Math.round(dx),Math.round(dy));
    out.drawImage(stages.get(units),-32,-32);
    for(const p of shots)out.drawImage(p.shadow,...p.rect);
    for(const p of shots){
      if(p.t>=0&&p.t<.36){
        const a=(1-p.t/.36)**2;
        fx.glow(out,p.origin.x,p.origin.y+2.8*p.s,4.3*p.s,2.61*p.s,.75*a);
      }
      fx.dust(out,p,false);
    }
    for(const p of shots)out.drawImage(p.body,...p.rect);
    for(const p of shots)fx.dust(out,p,true);
    for(const p of shots)fx.flash(out,p);
    out.restore();
    return out.canvas.toDataURL('image/jpeg',.963);
  }
  return {init,frame};
})();
