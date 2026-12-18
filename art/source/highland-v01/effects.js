// Procedural animated particles for the V09 isometric art preview.
// All times are sampled explicitly so that an isolated frame matches the movie.
window.HighlandFX=(()=>{
  const tau=Math.PI*2,clamp=x=>Math.max(0,Math.min(1,x)),lerp=(a,b,t)=>a+(b-a)*t;
  function smooth(x){x=clamp(x);return x*x*(3-2*x);}
  function random(seed){
    return ()=>{seed=(Math.imul(1664525,seed)+1013904223)>>>0;return seed/4294967296;};
  }
  const rng=random(607),grid=Float32Array.from({length:65536},()=>rng()-.5);
  function noise(x,y){
    const u=Math.floor(x),v=Math.floor(y),tx=smooth(x-u),ty=smooth(y-v);
    const i=(u+(v<<8))&65535;
    return lerp(lerp(grid[i],grid[(i+1)&65535],tx),lerp(grid[(i+256)&65535],grid[(i+257)&65535],tx),ty);
  }
  const clouds={mist:[],dust:[],ember:[]};
  function init(){
    if(clouds.mist.length)return;
    const n=160;
    for(let j=0;j<9;j++){
      const density=new Float32Array(n*n);
      for(let y=0;y<n;y++)for(let x=0;x<n;x++){
        const dx=x*2/n-1,dy=y*2/n-1;
        let f=0,u=4*dx+j*31,v=4*dy+j*41;
        for(let i=0,a=.62;i<6;i++,a*=.55){
          f+=a*noise(u,v);
          [u,v]=[1.67*u-1.22*v,1.22*u+1.67*v];
        }
        const r=Math.sqrt(dx*dx+dy*dy);
        density[x+y*n]=clamp(1.04-1.36*r+f)*(1-smooth((r-.72)/.28));
      }
      for(const kind of Object.keys(clouds)){
        const c=HighlandProof.canvas(n,n),im=c.createImageData(n,n);
        for(let i=0;i<n*n;i++){
          const d=density[i];
          if(d===0)continue;
          const ridge=(density[i+2]-density[i-2]+density[i+2*n]-density[i-2*n])*.85;
          const light=clamp(.63-i/(n*n)*.59+d*.42+ridge+.19*noise(i%160*.333,i/n*47));
          const rgb=kind==='ember' ? [253,74+d*170,8+d*d*179] :
            kind==='dust' ? [103+117*light,85+116*light,62+106*light] :
              [53+159*light,56+153*light,59+141*light];
          im.data.set([...rgb,255*(1-Math.exp(-d*(kind==='ember'?4:2.3)))],i*4);
        }
        c.putImageData(im,0,0);
        clouds[kind].push(c.canvas);
      }
    }
  }
  function cloud(c,kind,id,x,y,w,h,rotation,a){
    if(a<.004||w<.2)return;
    c.save();c.globalAlpha=clamp(a);c.translate(x,y);c.rotate(rotation);
    c.drawImage(clouds[kind][id%9],-w/2,-h/2,w,h);c.restore();
  }
  function glow(c,x,y,r,h,a,hot=false){
    if(a<.003||r<1)return;
    c.save();c.translate(x,y);c.scale(r,h);c.globalAlpha=clamp(a);
    const g=c.createRadialGradient(0,0,0,0,0,1);
    g.addColorStop(0,hot?'#fffff8':'#ffd985');
    g.addColorStop(.19,hot?'#fff7aafa':'#ffb64ea0');
    g.addColorStop(.44,hot?'#ffb1379f':'#ff812842');
    g.addColorStop(1,'#fa682000');
    c.globalCompositeOperation='lighter';c.fillStyle=g;c.fillRect(-1,-1,2,2);c.restore();
  }
  function dust(c,shot,front){
    const {t,x,y,s,seed}=shot;
    if(t<0||t>=2.45)return;
    const rand=random(seed+72);
    for(let j=0;j<59;j++){
      const a=(j+rand()*.78)*tau/59;
      const age=t-.042-rand()*.156,life=1.18+rand()*1.03,travel=.94+rand()*1.11;
      const size=.69+rand()*1.24,rotation=rand()*tau,v=rand()*.44;
      if((Math.sin(a)>.015)!==front||age<0||age>=life)continue;
      const u=age/life,spread=1-Math.exp(-age*3.7);
      const rad=2.08+travel*spread;
      const px=x+s*(Math.cos(a)*rad+age*.23),py=y+s*(Math.sin(a)*rad*.5-v*age);
      const w=s*size*(.43+spread*.86+age*.22);
      const opacity=(.64-.28*v)*smooth(age/.101)*(1-smooth((u-.08)/.92));
      cloud(c,'dust',j,px,py,w,w*.66,rotation+age*.37,opacity);
    }
  }
  function flash(c,shot){
    const {t,tip,origin,dir,s,seed}=shot;
    if(t<0||t>=2.78)return;
    const rand=random(seed),a=Math.atan2(dir.y,dir.x);
    const detach=smooth(t/.176);
    const x=lerp(tip.x,origin.x,detach),y=lerp(tip.y,origin.y,detach);
    const rise=Math.min(1,Math.sqrt((t+.016)/.081));
    const m=1-smooth((t-.032)/.224);
    if(m>0){
      const len=s*rise*1.105;
      glow(c,x+dir.x*len*.66,y+dir.y*len*.66,3.02*len,2.71*len,m*.71);
      c.save();c.translate(x,y);c.rotate(a);
      for(let j=0;j<22;j++){
        const angle=(rand()-.5)*2.44;
        const d=(.31+rand()*1.53)*len*(1+t*1.38),w=len*(.88+rand()*.93);
        const yy=Math.sin(angle)*d*(j%2?.92:.62);
        cloud(c,'ember',j,Math.cos(angle)*d,yy,w,w*.9,angle+t*2.6,m*(.69+rand()*.31));
      }
      c.globalCompositeOperation='lighter';
      const heat=1-smooth((t-.029)/.128);
      for(let i=0;i<17;i++){
        const arm=(rand()-.5)*1.38+(i%3===0?(i%2?1:-1)*1.01:0);
        c.save();c.rotate(arm);
        const l=len*(.75+rand()*1.325);
        cloud(c,'ember',i,.45*l,0,l*1.74,len*(.21+rand()*.28),0,heat*.84);
        c.restore();
      }
      glow(c,len*.55,0,len*1.87,len*1.08,heat,true);
      glow(c,0,0,len*.89,len*.89,heat,true);
      c.restore();
    }
    // Detached embers get their own arcs, independent of the moving model.
    if(t<.7){
      const spark=random(seed+81);
      c.save();c.globalCompositeOperation='lighter';c.lineCap='round';
      for(let i=0;i<39;i++){
        const speed=1.3+spark()*2.35,angle=a+(spark()-.5)*3.21;
        const u=t/(.218+spark()*.423),fall=spark()*2.68;
        if(u>=1)continue;
        const point=v=>{
          const d=speed*(1-Math.exp(-v*2.73));
          return [origin.x+s*(Math.cos(angle)*d+t*.1),origin.y+s*(Math.sin(angle)*d+v*v*fall*.48)];
        };
        c.strokeStyle=i%2?'#ffc878':'#ff8d2c';c.globalAlpha=(1-u*u)*.93;
        c.lineWidth=s*(i%3?.012:.019);c.beginPath();c.moveTo(...point(Math.max(0,u-.061)));c.lineTo(...point(u));c.stroke();
      }
      c.restore();
    }
    const haze=random(seed+59);
    for(let i=0;i<36;i++){
      const born=i<26?.047+haze()*.095:.14+haze()*.219;
      const age=t-born,life=1.11+haze()*1.279,p=age/life;
      const theta=haze()*tau,d=.44+haze()*.75,spin=haze()-.5;
      const reach=i<26?.41+haze()*1.73:.08+haze()*.53;
      const extent=.95+haze()*.98;
      if(age<=0||p>1)continue;
      const r=(.35+.94*(1-Math.exp(-age*3)))*d;
      const fwd=reach*(.49+.74*(1-Math.exp(-age*4.5)));
      const px=origin.x+s*(dir.x*fwd+Math.cos(theta)*r+age*.48);
      const py=origin.y+s*(dir.y*fwd+Math.sin(theta)*r*.84-age*(.63+extent*.193));
      const w=s*extent*(.47+.68*(1-Math.exp(-age*4.4))+age*.37);
      const fade=smooth(age/.135)*(1-smooth((p-.056)/.944));
      cloud(c,i%5?'mist':'dust',i,px,py,w,w*.97,theta*.34+spin*age*1.26,fade*(.5-.22*p));
      if(t<.38&&i<17)glow(c,px,py,w*.42,w*.36,fade*.385*(1-smooth((t-.1)/.28)));
    }
    // Small pale wisps left behind as the bright cloud drifts clear.
    for(let i=0;i<9;i++){
      const age=t-.175-i*.074;
      if(age<0||age>1.07)continue;
      const w=s*(.28+age*.948);
      cloud(c,'mist',i,tip.x+s*(dir.x*.27+age*.19),tip.y+s*(dir.y*.24-age*.931),
            w,w*1.31,age*.418,.32*smooth(age/.114)*(1-smooth(age/1.07)));
    }
  }
  return {init,dust,flash,glow};
})();
