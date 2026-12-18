// One V09 master for the two chapters. The cab faces -Z. Bolt-on twin
// lifting frames sit outside the load, leaving the deck clear end to end.
window.FreightWorks=(()=>{
  const two=[-1,1],deck=.665,center=.434,reach=2.38;
  const ramp=(a,b,t)=>{const v=Math.max(0,Math.min(1,(t-a)/(b-a)));return v*v*(3-2*v);};
  function rollingStock(k,axles,radius,x,dual=false) {
    const {cylinder,box,bevel,beam}=k;
    for(const z of axles){
      cylinder(0,radius,z,.068,x*2,'steel').rotation.z=Math.PI/2;
      for(const s of two){
        const thick=dual||z>0?.256:.192, xx=(x-thick/2)*s;
        const wheel=(u,r,d,mat,n=16)=>cylinder(u*s,radius,z,r,d,mat,n).rotateZ(Math.PI/2);
        wheel(x-thick/2,radius,thick,'rubber');
        wheel(x-.008,radius*.82,.042,'dark');
        wheel(x+.013,radius*.58,.038,'steel');
        wheel(x+.032,radius*.354,.041,'dark');
        wheel(x+.05,radius*.199,.026,'edge',8);
        for(let i=0;i<12;i++){
          const a=i*Math.PI/6;
          box(xx,radius+Math.cos(a)*radius,z+Math.sin(a)*radius,thick*.99,.014,.043,'dark').rotation.x=a;
        }
        bevel(xx,radius*2+.04,z,thick+.043,.068,radius*1.79,'steel',.01);
        for(const d of two)beam([xx,2*radius+.04,z+d*radius*.855],
          [xx,radius*1.53,z+d*radius*1.18],thick+.041,.059,'steel');
      }
    }
  }
  function hauler(k){
    const {part,box,bevel,cylinder,beam,pipe,roofVent,vent}=k;
    part('twin spars, bogies, lockers and loading deck','foundation',[0,0,0],()=>{
      rollingStock(k,[-.934,.452,1.042],.238,.63);
      for(const s of two){
        bevel(s*.29,.39,0,.138,.18,2.727,'steel',.022);
        bevel(s*.469,.344,-.176,.25,.274,.522,'steel',.031);
        for(const z of [-.335,-.018])box(s*.47,.347,z,.275,.292,.047,'dark');
        box(s*.585,.329,-.732,.21,.054,.474,'edge');
        bevel(s*.576,.615,.468,.077,.12,1.27,'paint',.01);
        for(let i=0;i<4;i++)box(s*.62,.612,-.041+i*.345,.018,.038,.164,i%2?'edge':'yellow');
        box(s*.495,.238,1.306,.25,.268,.03,'rubber');
      }
      bevel(0,.544,.445,1.16,.142,1.918,'dark',.027);
      for(let j=-3;j<=3;j++)box(j*.143,deck-.028,.448,.137,.056,1.745,'steel');
      for(const z of [-.365,1.24])bevel(0,.63,z,1.31,.144,.17,'steel',.021);
      bevel(0,.385,1.411,1.23,.14,.111,'steel',.018);
      box(0,.43,1.476,.716,.118,.034,'yellow');
      for(let j=-2;j<=2;j++)box(j*.139,.428,1.498,.06,.12,.013,'dark').rotation.z=-.45;
      for(const s of two) {
        bevel(s*.496,.476,1.392,.232,.14,.09,'dark',.01);
        box(s*.52,.499,1.446,.095,.061,.028,'brick');
        box(s*.433,.499,1.446,.055,.061,.028,'lamp');
      }
    });
    part('stepped rail cab, split glazing and intake','shell',[0,0,0],()=>{
      bevel(0,.697,-.973,1.189,.392,.929,'paint',.067);
      bevel(0,.765,-1.226,1.167,.218,.495,'paint',.04);
      bevel(0,1.035,-.955,1.095,.452,.745,'dark',.067);
      bevel(0,1.052,-.945,1.113,.33,.726,'glass',.035);
      for(const s of two){
        box(.257*s,1.074,-1.307,.479,.303,.062,'glass').rotation.x=-.137;
        for(const z of [-1.255,-.795,-.609])box(.545*s,1.045,z,.055,.392,.044,'paint');
        bevel(.575*s,.771,-.956,.068,.266,.529,'paint',.016);
        box(.616*s,.84,-.786,.017,.032,.124,'edge');
        beam([.54*s,1.163,-1.182],[.698*s,1.184,-1.313],.031,.03,'steel');
        bevel(.698*s,1.116,-1.315,.086,.189,.07,'steel',.018);
        box(.699*s,1.12,-1.276,.064,.146,.015,'glass');
        box(.45*s,.647,-1.451,.222,.138,.077,'steel');
        box(.442*s,.657,-1.497,.156,.063,.03,'lamp');
        box(.41*s,1.284,-1.303,.145,.054,.046,'lamp');
      }
      box(0,1.077,-1.331,.041,.339,.059,'steel').rotation.x=-.136;
      bevel(0,1.257,-.952,1.198,.116,.847,'paint',.031);
      bevel(0,1.306,-.939,.887,.053,.627,'steel',.018);
      roofVent(-.163,1.347,-.94,.377,.454);
      bevel(.226,1.339,-.957,.297,.055,.404,'paint',.014);
      for(const s of two)box(s*.47,1.309,-.934,.041,.054,.668,'edge');
      bevel(0,.62,-1.448,.633,.361,.075,'dark',.019);
      for(let j=0;j<5;j++)box(0,.51+j*.056,-1.489,.57,.018,.016,'steel');
      bevel(0,.421,-1.462,1.253,.148,.137,'steel',.023);
      box(0,.42,-1.538,.416,.096,.031,'edge');
      bevel(0,.883,-.553,1.032,.482,.123,'steel',.022);
      vent(.066,.92,-.476,.544,.235,false,5);
      for(let j=-1;j<=1;j++)box(j*.345,.83,-.48,.042,.575,.042,'edge');
      cylinder(-.49,1.206,-.501,.054,.565,'steel');
      cylinder(-.49,1.505,-.501,.072,.04,'dark');
      cylinder(.495,1.349,-.765,.06,.127,'yellow');
      cylinder(.495,1.427,-.765,.056,.049,'lamp');
      pipe([[.39,.71,-.481],[.512,.933,-.481],[.501,1.278,-.502]],.024,'dark');
    });
  }
  function store(k,kind){
    const {box,bevel,part}=k;
    return part('lift skid '+kind,'cladding',[0,0,0],()=>{
      for(const x of [-.432,0,.432])bevel(x,.043,0,.104,.086,1.226,'steel',.012);
      box(0,.093,0,1.035,.056,1.23,'brick');
      if(kind===3){
        const first=k.root.children.at(-1),base=first.children.length;
        ShimenStores.drums(k,0,0);
        for(const item of first.children.slice(base))item.position.y+=.107;
        for(const s of two)box(s*.454,.362,0,.04,.511,.061,'steel');
        box(0,.62,0,.962,.046,.061,'yellow');
      }else if(kind===2){
        ShimenStores.crate(k,0,.105,-.184,.99);
        bevel(0,.359,.372,.957,.469,.365,'steel',.034);
        for(const s of two)box(.298*s,.36,.377,.048,.484,.386,'edge');
        box(0,.71,-.176,.27,.021,.187,'wall');
      }else{
        for(const s of two){
          bevel(0,.398,s*.273,.97,.533,.527,'wall',.058);
          box(0,.417,s*.536,.81,.18,.052,'steel');
          for(let i=-1;i<=1;i++)box(i*.27,.418,s*.568,.153,.06,.018,'edge');
        }
        for(const x of [-.279,.279])box(x,.408,0,.062,.555,1.128,'steel');
      }
      for(const s of two){
        bevel(0,.131,s*.595,1.115,.116,.075,'steel',.014);
        for(const d of two){
          box(.524*s,.412,d*.549,.048,.598,.047,'steel');
          box(.5*s,.691,.551*d,.099,.095,.096,'yellow');
        }
        box(0,.69,s*.548,1.04,.043,.05,'steel');
      }
    });
  }
  function rig(k,load){
    const {part,box,cylinder,bevel}=k;
    const vec=(...a)=>new THREE.Vector3(...a),up=vec(0,1,0);
    const move=(mesh,a,b)=>{
      const line=b.clone().sub(a);
      mesh.position.copy(a).lerp(b,.5);mesh.scale.y=line.length();
      mesh.quaternion.setFromUnitVectors(up,line.normalize());
    };
    const arms=two.map(end=>{
      const z=center+end*.813;
      const joints=[],pins=[],feet=[];
      let link,rod,ram,cap,sling,spreader,sleeve;
      part('side lift '+end,'systems',[0,0,0],()=>{
        for(const s of two){
          const foot=part('jack '+s+' '+end,'detail',[0,0,0],()=>{
            box(-s*.23,.528,0,.515,.12,.148,'dark');
            cylinder(0,.39,0,.064,.348,'steel');
            cylinder(0,.242,0,.051,.174,'edge');
            cylinder(0,.149,0,.112,.059,'steel');
          });
          feet.push(foot);
        }
        for(let j=0;j<3;j++){
          joints.push(cylinder(0,0,0,j===2?.074:.091,.149,'steel').rotateX(Math.PI/2));
          pins.push(cylinder(0,0,0,.044,.18,'edge').rotateX(Math.PI/2));
        }
        link=box(0,0,0,.127,1,.113,'steel');
        sleeve=box(0,0,0,.166,1,.144,'paint');
        cap=box(0,0,0,.103,1,.098,'edge');
        ram=box(0,0,0,.133,1,.123,'yellow');
        rod=box(0,0,0,.055,1,.064,'edge');
        sling=box(0,0,0,.036,1,.037,'dark');
        spreader=part('end lock '+end,'detail',[0,0,0],()=>{
          bevel(0,0,0,1.096,.098,.096,'yellow',.015);
          for(let i=-3;i<=3;i++)box(i*.14,0,end*.049,.065,.098,.014,'dark').rotation.z=-.45;
          for(const s of two)box(.494*s,-.059,0,.079,.133,.116,'steel');
        });
      });
      return (side,t,x,y,extension)=>{
        const base=vec(0,.7,z),elbow=vec(-.415+extension*(.415+.39*side),1.069+extension*1.092,z);
        const head=vec(x,Math.max(y+1.034,1.117+extension*.537),z);
        const latch=vec(x,y+.794,z-.242*end);
        move(link,base,elbow);move(cap,elbow,head);
        move(sleeve,base,base.clone().lerp(elbow,Math.min(1,.513/base.distanceTo(elbow))));
        move(ram,elbow,elbow.clone().lerp(head,Math.min(1,.57/elbow.distanceTo(head))));
        move(rod,vec(.24,.69,z+.068*end),elbow.clone().add(vec(.08,-.063,.068*end)));
        move(sling,head,latch);spreader.position.copy(latch);
        [base,elbow,head].forEach((p,j)=>{joints[j].position.copy(p);pins[j].position.copy(p);});
        const set=ramp(0,.115,t)*(1-ramp(.905,1,t));
        feet.forEach((p,j)=>p.position.set(two[j]*(.54+set*.426),-.115*set,z));
      };
    });
    return (side,t)=>{
      const out=ramp(.269,.506,t),back=ramp(.771,.932,t);
      const lift=ramp(.107,.286,t),lower=ramp(.5,.644,t),free=ramp(.671,.774,t),fold=ramp(.926,1,t);
      const x=side*reach*(out-back);
      const y=deck+.427*lift-(deck+.427)*lower+1.092*free-.943*fold;
      if(load)load.position.set(side*reach*out,deck+.427*lift-(deck+.427)*lower,center);
      for(const update of arms)update(side,t,x,y,lift*(1-fold));
    };
  }
  return {rollingStock,store,hauler,rig};
})();
