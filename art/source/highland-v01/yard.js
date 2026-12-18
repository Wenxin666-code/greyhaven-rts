// V09 field workshop. The circular slewing table and the carrier have
// different headings. The upper works point at the lift, never the camera.
window.SummitYard = function(index) {
  const k=ArchitectureKit.create("highland",{w:4,d:4});
  const {root,box,bevel,cylinder,beam,part,windowBand,sideWindows,vent,roofVent,pipe,rail}=k;
  const both=[-1,1];
  root.rotation.y=Math.PI/4;
  if(index<6){
    FreightWorks.store(k,2+index%3);
    root.rotation.y+=(index<3?-1:1)*Math.PI/8;
  } else if(index===6) {
    const carrier=part("four axle carrier and stabilizers","foundation",[0,0,0],()=>{
      FreightWorks.rollingStock(k,[-1.45,-.73,.79,1.51],.305,.856,true);
      for(const s of both){
        bevel(.418*s,.506,.03,.183,.228,3.77,'steel',.02);
        for(const z of [-1.152,1.152]){
          bevel(s*1.14,.633,z,.955,.193,.274,'steel',.018);
          box(s*1.207,.724,z,.738,.035,.25,'yellow');
          for(let i=-2;i<=2;i++)box(s*1.207+i*.137,.746,z,.07,.014,.258,'dark').rotation.y=.337;
          cylinder(s*1.557,.561,z,.145,.668,'yellow');
          cylinder(s*1.557,.295,z,.097,.393,'edge');
          cylinder(s*1.557,.083,z,.238,.121,'steel');
          bevel(s*1.557,.032,z,.611,.06,.568,'brick',.013);
          cylinder(s*1.557,.903,z,.146,.054,'dark');
        }
        bevel(s*.751,.488,0,.308,.371,.74,'steel',.02);
        for(let j=-1;j<=1;j++)box(s*.956,.458+j*.133,0,.155,.053,.66,'edge');
      }
      bevel(0,.786,.016,1.868,.217,3.964,'steel',.072);
      for(const s of both)bevel(s*.882,.902,0,.121,.093,3.781,'yellow',.017);
      bevel(0,.991,-1.574,1.556,.214,.674,'yellow',.041);
      for(const s of both)roofVent(s*.383,1.115,-1.61,.611,.502);
      bevel(0,1.183,1.436,1.717,.766,1.001,'yellow',.074);
      windowBand(0,1.358,1.933,1.508,.372,3);
      sideWindows(.851,1.373,1.447,.785,.341,2);
      bevel(0,1.637,1.431,1.829,.122,1.121,'steel',.029);
      bevel(0,1.706,1.452,1.528,.056,.829,'yellow',.013);
      roofVent(.355,1.746,1.471,.557,.54);
      bevel(0,.746,2.003,1.805,.208,.181,'dark',.026);
      vent(0,1.007,1.955,.811,.239,false,4);
      for(const s of both){
        box(s*.649,1.01,1.967,.308,.14,.07,'steel');
        box(s*.648,1.018,2.016,.212,.081,.049,'lamp');
        beam([s*.803,1.555,1.736],[s*1.011,1.526,1.844],.043,.05,'steel');
        bevel(s*1.011,1.419,1.844,.078,.238,.126,'dark',.021);
        cylinder(s*.69,1.789,1.047,.082,.119,'lamp');
      }
    });
    carrier.rotation.y=-.699;
    const x=4.97,z=-1.36;
    carrier.position.set(x+.109,0,z-.146);
    part('slew bearing, cab, ballast and valve gallery','systems',[0,0,0],()=>{
      cylinder(x,1.021,z,.804,.279,'dark',24);
      cylinder(x,1.187,z,.842,.099,'edge',24);
      cylinder(x,1.347,z,.823,.23,'steel',24);
      for(let i=0;i<18;i++){
        const a=i*Math.PI/9;
        cylinder(x+.777*Math.cos(a),1.247,z+.777*Math.sin(a),.043,.049,'steel',6);
      }
      bevel(x+.112,1.596,z,2.082,.323,1.849,'yellow',.063);
      bevel(x+.382,1.948,z,1.445,.524,1.632,'steel',.056);
      for(let j=0;j<3;j++)bevel(x+1.038,1.771+j*.236,z,.483,.209,1.859,j===1?'yellow':'steel',.028);
      bevel(x-.448,2.069,z+.683,.968,1.011,.792,'yellow',.055);
      windowBand(x-.448,2.214,z+1.076,.824,.512,3);
      box(x-.922,2.201,z+.683,.038,.516,.666,'glass');
      bevel(x-.434,2.649,z+.694,1.029,.093,.929,'steel',.021);
      box(x-.479,2.695,z+.714,.701,.054,.664,'yellow');
      box(x-.787,2.493,z+1.129,.291,.085,.09,'lamp');
      vent(x+.465,1.959,z+.818,.603,.37,false,6);
      roofVent(x+.564,2.254,z-.486,.579,.491);
      rail([x+.176,1.767,z+.973],[x+1.132,1.767,z+.973],.357,'edge');
      for(const dx of [-.85,-.47])beam([x+dx,.748,z+1.161],[x+dx,1.656,z+1.161],.033,.04,'steel');
      for(let j=0;j<5;j++)box(x-.66,.788+j*.177,z+1.171,.436,.036,.092,'edge');
    });
    part('telescopic boom, ram pair, wire drums and sheave block','shell',[0,0,0],()=>{
      const a=(f,offset=0,dz=0)=>[x*(1-f)+offset,2.169+4.352*f+offset,z*(1-f)+dz];
      const boom=(i,j,r,m)=>beam(a(i),a(j),r,r,m);
      boom(-.09,.482,.548,'yellow');
      boom(.484,.78,.423,'steel');boom(.766,.998,.318,'edge');
      for(const [f,r] of [[.002,.585],[.431,.583],[.47,.594],[.748,.461],[.777,.47],[.944,.364]]){
        boom(f-.012,f+.012,r,'dark');
      }
      for(const s of both){
        const pin=[x-.823,1.608,z+s*.25];
        const pin2=a(.41,-.172,.313*s);
        beam(pin,pin2,.141,.144,'edge');
        beam(pin,pin.map((v,i)=>v*.367+pin2[i]*.633),.202,.201,'steel');
        beam(a(.026,.227,.145*s),a(.994,.153,.145*s),.027,.027,'dark');
        for(const f of [.028,.206,.392])beam(a(f,0,s*.296),a(f+.071,0,s*.296),.08,.065,'steel');
        pipe([[x+.56,2.194,z+.256*s],[x+.514,2.599,z+.358*s],a(.118,.228,s*.223)],.042,'dark');
      }
      cylinder(x,2.16,z,.243,.925,'steel',16).rotation.x=Math.PI/2;
      bevel(0,6.419,0,.492,.454,.442,'yellow',.05);
      for(const s of both){
        cylinder(0,6.418,s*.231,.172,.055,'dark',16).rotation.x=Math.PI/2;
        cylinder(0,6.418,s*.272,.082,.038,'edge',12).rotation.x=Math.PI/2;
      }
    });
    // Frame the full carrier and its cast shadow, preserving V09 density.
    for(const child of root.children)child.position.x-=2.6;
  } else if(index===7) {
    part('portable lighting trailer','systems',[0,0,0],()=>{
      FreightWorks.rollingStock(k,[0],.167,.523);
      bevel(0,.427,0,.738,.426,.911,'steel',.061);
      vent(0,.439,.463,.518,.233,false,4);
      bevel(0,.677,0,.806,.071,.958,'yellow',.017);
      for(const s of both){
        beam([0,.176,.226],[s*.321,.069,.871],.057,.054,'steel');
        cylinder(0,1.29,0,.054,1.42,'edge');
        beam([0,.721,0],[s*.276,.093,-.536],.048,.045,'steel');
        bevel(s*.256,2.038,0,.479,.349,.3,'steel',.045);
        box(s*.256,2.041,.158,.368,.234,.037,'lamp');
        for(const d of both)box(s*.256+d*.149,2.041,.188,.018,.267,.032,'steel');
      }
    });
  } else {
    part('paired sheaves, lifting eye and equalizer','systems',[0,0,0],()=>{
      bevel(0,.036,0,.465,.329,.324,'yellow',.047);
      for(const s of both){
        cylinder(0,.057,s*.157,.132,.064,'steel',16).rotation.x=Math.PI/2;
        cylinder(0,.057,s*.199,.047,.035,'edge').rotation.x=Math.PI/2;
      }
      pipe([[-.069,-.104,0],[-.029,-.239,0],[.081,-.242,0],[.085,-.153,0]],.038,'dark');
    });
  }
  return k.finish();
};
