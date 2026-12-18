// Greyhaven • chapter six. Visual model only. The square pad is in ground cells.
// Coordinates, palette, edge wear and the two-pass recolour belong to the V09 kit.
(() => {
  const T = THREE;
  const base = window.BuildingMasterV08;
  const spec = {w:4, d:4, name:"巨炮"};
  const key = "highland";
  const pi = Math.PI;
  const signs = [-1,1];

  function make() {
    const k = ArchitectureKit.create(key,spec);
    const {part, box, bevel, cylinder, beam, panel, vent, roofVent, rail} = k;
    const root = k.root;
    root.name = "Greyhaven • Highland";
    const cache = new Map();

    // Faceted contour lofts. Preserve the kit's planar UV convention, fine
    // seams and worn-edge shader on custom silhouettes as well as regular boxes.
    function loft(rings, material, axis="y", open=false) {
      const hash = JSON.stringify([rings,axis,open]);
      if (!cache.has(hash)) {
        const vertices = [], n = rings[0][1].length;
        const add = (a,b,c) => vertices.push(...a,...b,...c);
        const rows = rings.map(([h,outline]) => outline.map(([x,z])=>axis==="z"?[x,-z,h]:[x,h,z]));
        for (let j=1;j<rows.length;j++) {
          const p=rows[j-1], q=rows[j];
          for(let i=0;i<n;i++) {
            const b=(i+1)%n;
            add(p[i],q[i],p[b]); add(p[b],q[i],q[b]);
          }
        }
        const low=rows[0], high=rows.at(-1);
        if(!open)for(let i=1;i<n-1;i++){
          add(low[0],low[i],low[i+1]); add(high[0],high[i+1],high[i]);
        }
        const g = new T.BufferGeometry();
        g.setAttribute("position",new T.Float32BufferAttribute(vertices,3));
        g.computeVertexNormals();g.computeBoundingBox();
        const center=g.boundingBox.getCenter(new T.Vector3());
        const size=g.boundingBox.getSize(new T.Vector3());
        g.translate(-center.x,-center.y,-center.z);
        const p=g.attributes.position,norm=g.attributes.normal,uv=[];
        for(let i=0;i<p.count;i++) {
          const top=Math.abs(norm.getY(i))>.6;
          uv.push((!top && Math.abs(norm.getX(i))>.6?p.getZ(i):p.getX(i))/.85,
                  (top?p.getZ(i):p.getY(i))/.85);
        }
        g.setAttribute("uv",new T.Float32BufferAttribute(uv,2));
        cache.set(hash,{g,center,size,lines:new T.EdgesGeometry(g,42)});
      }
      const {g,center,size,lines}=cache.get(hash);
      const node=box(center.x,center.y,center.z,size.x,size.y,size.z,material);
      node.geometry=g;
      for(const edge of node.children) if(edge.isLineSegments)edge.geometry=lines;
      return node;
    }
    function oct(w,d,c,dx=0,dz=0) {
      const x=w/2,z=d/2;
      return [[-x+c,-z],[x-c,-z],[x,-z+c],[x,z-c],[x-c,z],[-x+c,z],[-x,z-c],[-x,-z+c]]
        .map(([u,v])=>[u+dx,v+dz]);
    }
    function collar(y,r,h,material,n=24) {
      const ring = Array.from({length:n},(_,i)=>[r*Math.cos((i+.5)*2*pi/n),r*Math.sin((i+.5)*2*pi/n)]);
      return loft([[y,ring],[y+h,ring]],material);
    }
    function direction(id,yaw,fn) {
      return part(id,"cladding",[0,0,0],group => {group.rotation.y=yaw; fn();});
    }
    function light(x,y,z,w) {
      bevel(x,y,z,w+.07,.106,.07,"dark",.012);
      bevel(x,y,z+.038,w,.051,.022,"lamp",.004);
    }
    function stripedEdge(x,y,z,w) {
      box(x,y,z,w,.016,.116,"dark");
      for(let j=0;j<Math.floor(w/.14);j++)
        box(x-w*.5+.077+j*.14,y+.012,z,.066,.01,.116,"yellow").rotation.y=-.48;
    }
    part("Cast pad","foundation",[0,0,0],()=>{
      loft([[0,oct(3.98,3.98,.52)],[.085,oct(3.98,3.98,.52)],[.119,oct(3.9,3.9,.5)]],"concrete");
      loft([[.119,oct(3.77,3.77,.65)],[.175,oct(3.72,3.72,.65)]],"steel");
      loft([[.175,oct(3.61,3.61,.74)],[.198,oct(3.61,3.61,.74)]],"dark");
      loft([[.194,oct(3.56,3.56,.74)],[.445,oct(3.37,3.37,.79)]],"wall");
      loft([[.444,oct(3.42,3.42,.79)],[.501,oct(3.42,3.42,.79)]],"edge");
      loft([[.50,oct(3.30,3.30,.8)],[.576,oct(3.30,3.30,.8)]],"concrete");
      collar(.576,1.567,.048,"dark");
      collar(.624,1.493,.058,"edge");
      collar(.677,1.418,.102,"wall");
      collar(.776,1.338,.094,"dark");
      collar(.864,1.356,.074,"paint");
      collar(.937,1.263,.095,"dark");
    });

    for(let i=0;i<4;i++) {
      direction("Quarter "+i,i*pi/2,()=>{
        for(const s of signs){
          box(s*.9,.123,1.915,.025,.012,.065,"steel");
          bevel(s*1.26,.125,1.87,.21,.018,.105,"edge",.006);
          box(s*.905,.324,1.732,.53,.135,.051,"dark").rotation.x=-.27;
          bevel(s*.905,.348,1.752,.402,.103,.041,"paint",.007).rotation.x=-.27;
          box(s*.837,.55,1.653,.033,.08,.016,"dark");
        }
        if(i===0 || i===2){
          for(let j=0;j<4;j++) {
            const h=.105+j*.102;
            bevel(0,.12+h*.5,1.90-j*.116,.99,h,.154,"concrete",.011);
            box(0,.127+h,1.89-j*.116,.92,.019,.121,"steel");
          }
          for(const s of signs){
            beam([s*.526,.193,1.934],[s*.526,.64,1.49],.09,.102,"wall");
            beam([s*.516,.253,1.92],[s*.516,.79,1.92],.026,.026,"steel");
            beam([s*.516,.49,1.548],[s*.516,.99,1.548],.026,.026,"steel");
            beam([s*.516,.79,1.92],[s*.516,.99,1.548],.034,.034,"yellow");
          }
          stripedEdge(0,.586,1.568,.87);
        }else{
          bevel(0,.344,1.752,1.085,.22,.108,"steel",.017);
          vent(0,.33,1.817,.87,.151,false,4);
          rail([-.63,.575,1.603],[.63,.575,1.603],.232);
          for(const s of signs)light(s*.708,.465,1.713,.157);
        }
      });
      direction("Corner "+i,pi/4+i*pi/2,()=>{
        loft([[.119,oct(1.024,.79,.106,0,1.973)],[.476,oct(.91,.744,.09,0,2)]],"concrete");
        loft([[.471,oct(.918,.764,.088,0,2)],[.812,oct(.872,.776,.085,0,1.863)]],"steel");
        loft([[.801,oct(.893,.783,.09,0,1.857)],[.94,oct(.78,.716,.086,0,1.806)]],"paint");
        roofVent(0,.958,1.785,.53,.407);
        panel(0,.34,2.377,.627,.225);
        for(const s of signs)box(s*.371,.307,2.369,.052,.317,.064,"edge");
        bevel(0,.631,2.323,.633,.193,.048,"dark",.008).rotation.x=-.365;
        for(let j=-1;j<=1;j++)bevel(j*.157,.64,2.351,.096,.151,.019,"yellow",.004).rotation.set(-.365,0,-.46);
        light(0,.839,2.228,.277);
      });
    }
    for(let i=0;i<24;i++){
      const a=i*pi/12;
      direction("Seat "+i,a,()=>{
        bevel(0,.725,1.427,.244,.087,.036,i%6===0?"yellow":"dark",.005);
        cylinder(.158,.707,1.425,.032,.069,"edge",6);
        if(i%3===0)box(0,.894,1.351,.124,.052,.018,"edge");
      });
    }

    // Broad swept shoulders above a narrow waist. The back view keeps two distinct
    // peaks with a cutout between them, readable even in the small campaign view.
    const split=root.children.length;
    const section=(z,x,y,w,h,c)=>[z,oct(w,h,c,x,-y)];
    const shell=(material,...sections)=>loft(sections,material,"z");
    part("Upper silhouette","shell",[0,1.035,0],()=>{
      collar(1.017,1.25,.118,"edge");
      collar(1.132,1.296,.102,"steel");
      loft([[1.212,oct(2.19,2.31,.51,0,-.13)],
            [1.518,oct(2.98,2.89,.64,0,-.178)],
            [1.689,oct(3.01,2.876,.54,0,-.178)]],"dark");
      loft([[1.453,oct(2.924,2.695,.51,0,-.142)],
            [1.611,oct(3.085,2.89,.54,0,-.207)]],"steel");
      shell("steel",section(-1.685,0,1.98,1.925,.888,.18),section(-1.14,0,2.033,2.24,1.1,.24),
            section(.45,0,2.01,2.09,1.18,.263),section(1.22,0,1.975,1.54,.82,.177));
      shell("dark",section(-1.31,0,2.19,1.533,1.02,.234),section(-.88,0,2.29,1.69,1.17,.267),
            section(.177,0,2.28,1.69,1.15,.223),section(.577,0,2.163,1.606,1.198,.28));
      shell("paint",section(-1.413,0,2.52,1.174,.392,.106),section(-.97,0,2.621,1.235,.597,.12),
            section(-.319,0,2.607,1.235,.626,.115),section(.07,0,2.539,1.042,.504,.105));
      for(const i of signs){
        roofVent(i*.248,2.93,-.844,.404,.543);
        bevel(i*.586,2.743,-.649,.073,.142,1.069,"steel",.011);
        bevel(i*.872,1.589,.974,.242,.19,.409,"steel",.02);
      }
      bevel(0,2.927,-.417,.894,.04,.137,"steel",.007);
      bevel(0,2.913,-.189,.486,.036,.055,"edge",.006).rotation.x=.322;
    });
    for(const s of signs)part(s<0?"MantleL":"MantleR","cladding",[0,0,0],()=>{
      const sec=(z,x,y,w,h,c)=>section(z,x*s,y,w,h,c);
      shell("dark",sec(-1.847,1.156,2.254,.824,1.159,.143),
            sec(-1.468,1.17,2.237,1.006,1.605,.181),sec(.678,1.121,2.008,1.055,1.14,.2),
            sec(1.282,.978,1.945,.569,.68,.1));
      shell("paint",sec(-1.949,1.299,2.56,.77,1.051,.189),
            sec(-1.61,1.29,2.471,1.099,1.518,.225),sec(-.735,1.259,2.31,1.154,1.363,.199),
            sec(.14,1.208,2.185,1.164,1.14,.207));
      // Stepped nose and a light-coloured diagonal break in the dark blue.
      shell("edge",sec(.094,1.212,2.19,1.146,1.13,.2),sec(.246,1.197,2.163,1.134,1.089,.198));
      shell("paint",sec(.245,1.197,2.163,1.138,1.095,.198),sec(.884,1.144,2.046,1.03,.933,.179),
            sec(1.446,1.016,1.976,.657,.756,.137),sec(1.59,1.005,1.959,.513,.444,.079));
      shell("steel",sec(1.51,1.012,1.969,.578,.598,.1),sec(1.646,1.006,1.964,.468,.409,.079));
      bevel(s*1.006,2.011,1.651,.368,.187,.05,"dark",.009);
      bevel(s*1.006,2.043,1.681,.278,.063,.017,"lamp",.005);
      for(const dx of signs)box(s*1.006+dx*.093,1.924,1.681,.068,.036,.013,"steel");
      // Flared blue crests, with wide inset louvers following the same rake.
      const rake=.261;
      const facet=(x,y,z,w,h,d,m,angle=rake)=>{
        const o=bevel(s*x,y,z,w,h,d,m,.016);o.rotation.x=angle;return o;
      };
      facet(1.283,3.055,-1.057,.664,.115,1.215,"steel");
      facet(1.283,3.114,-1.046,.569,.054,1.082,"dark");
      for(let j=-2;j<=2;j++){
        const z=-1.046+j*.178;
        facet(1.283,3.159-j*.048,z,.488,.058,.104,"steel",.495);
      }
      facet(1.228,2.823,-.168,.66,.074,.42,"paint");
      facet(1.144,2.594,.637,.529,.051,.521,"paint",.239);
      facet(1.132,2.543,.908,.313,.045,.072,"edge",.321);
      for(const dx of signs)facet(1.281+dx*.348,3.091,-1.097,.059,.088,1.276,"paint");
      // A large round insignia plate, a heavy rim and warm-coloured enamel marks.
      const disk=(x,r,h,m,n=12)=>{
        const o=cylinder(s*x,2.061,-.153,r,h,m,n);o.rotation.z=pi/2;return o;
      };
      disk(1.725,.6,.232,"dark");
      disk(1.847,.519,.095,"steel");
      disk(1.899,.443,.076,"paint");
      disk(1.945,.318,.048,"dark",8);
      disk(1.976,.255,.04,"steel",8);
      for(let i=-1;i<=1;i++)
        box(s*2.005,2.065,-.155+i*.108,.02,.233,.053,"edge").rotation.x=.448;
      for(let j=0;j<8;j++){
        const a=(j+.5)*pi/4;
        cylinder(s*1.909,2.061+Math.sin(a)*.477,-.153+Math.cos(a)*.477,.022,.038,"edge",6).rotation.z=pi/2;
      }
      for(let j=0;j<3;j++){
        const z=-1.504+j*.205,y=2.54-j*.059;
        facet(1.839,y,z,.058,.499,.143,"dark",-.377);
        facet(1.871,y+.012,z,.035,.403,.067,"steel",-.377);
      }
      for(const [x,y,z,slope] of [[1.699,2.036,.696,.17],[1.667,2.015,.875,.365]]){
        const stripe=facet(x,y,z,.039,.224,.091,"yellow");
        stripe.rotation.set(-.425,-s*slope,0,"YXZ");
      }
    });
    direction("Rear deck",pi,()=>{
      bevel(0,2.004,1.611,1.571,.828,.347,"steel",.059);
      bevel(0,2.07,1.802,1.432,.566,.103,"dark",.021);
      for(const s of signs){
        vent(s*.35,2.092,1.867,.615,.399,false,5);
        bevel(s*.352,1.733,1.807,.628,.077,.084,"paint",.011);
        bevel(s*.926,1.779,1.795,.231,.329,.169,"steel",.025);
      }
      rail([-.666,2.411,1.642],[.666,2.411,1.642],.14);
    });
    // Parent the end details to their own shoulder. Their original coordinates
    // were in the deck's reversed frame, hence the opposite left/right sign.
    for(const s of signs){
      const grille=direction(s<0?"GrilleR":"GrilleL",pi,()=>{
        bevel(s*1.287,2.556,1.965,.494,.685,.091,"dark",.014);
        for(let j=0;j<4;j++)bevel(s*1.287,2.396+.121*j,2.022,.403,.06,.085,"steel",.01).rotation.x=-.37;
        light(s*1.287,2.909,1.968,.303);
      });
      root.getObjectByName(s<0?"MantleR":"MantleL").add(grille);
    }
    part("Long profile","systems",[0,2.028,0],group=>{
      group.rotation.x=-.269;
      const panelRing=(z,w,h,c)=>section(z,0,2.028,w,h,c);
      const plate=(m,...rings)=>shell(m,...rings.map(r=>panelRing(...r)));
      const circle=(z,r,n=16)=>[z,Array.from({length:n},(_,i)=>{
        // Match the octagonal outline's first corner to keep the inset untwisted.
        const a=(i+.5)*2*pi/n-3*pi/4;return [r*Math.cos(a),r*Math.sin(a)-2.028];
      })];
      const band=(m,...rows)=>shell(m,...rows.map(([z,r])=>circle(z,r)));
      plate("steel",[.012,1.36,1.21,.258],[.428,1.537,1.366,.284],[.972,1.479,1.298,.265]);
      plate("dark",[.935,1.5,1.338,.301],[1.156,1.453,1.265,.294],[1.317,1.336,1.253,.298]);
      plate("paint",[1.22,1.362,1.244,.274],[1.397,1.448,1.293,.289],[2.22,1.176,1.083,.234]);
      plate("steel",[2.199,1.203,1.11,.246],[2.34,1.193,1.091,.236],[2.415,1.045,.984,.218]);
      for(const s of signs){
        bevel(s*.354,2.702,.598,.156,.098,.814,"steel",.02);
        bevel(s*.322,2.68,1.753,.113,.064,.717,"paint",.01).rotation.x=.128;
        bevel(s*.665,2.047,1.775,.071,.283,.584,"dark",.016).rotation.y=-s*.164;
        for(let j=0;j<3;j++)bevel(s*(.727-.024*j),2.039,1.618+.147*j,.058,.188,.073,"steel",.008).rotation.x=.349;
      }
      band("dark",[2.33,.482],[2.505,.478],[2.692,.411]);
      const start=group.children.length;
      band("steel",[2.593,.395],[3.868,.352],[4.54,.354]);
      band("edge",[2.609,.443],[2.696,.443],[2.73,.419]);
      band("paint",[2.726,.417],[3.036,.409]);
      band("dark",[3.03,.41],[3.091,.41],[3.115,.387]);
      band("dark",[3.885,.381],[4.178,.409],[4.258,.43]);
      band("edge",[4.053,.421],[4.205,.421]);
      // Oversized faceted silhouette with a recessed, shaded face.
      plate("dark",[4.175,.844,.838,.232],[4.395,1.19,1.103,.305],[5.403,1.244,1.156,.31]);
      plate("paint",[4.304,1.083,1.04,.274],[4.484,1.266,1.203,.323],[5.159,1.303,1.224,.327]);
      plate("edge",[5.156,1.303,1.224,.327],[5.266,1.316,1.239,.334]);
      plate("steel",[5.258,1.316,1.239,.334],[5.456,1.33,1.25,.335]);
      for(const s of signs) {
        bevel(s*.647,2.028,4.802,.049,.427,.531,"dark",.009);
        for(let j=-1;j<=1;j++)
          bevel(s*.675,2.028,4.802+j*.151,.044,.329,.071,"steel",.009).rotation.x=.283;
      }
      loft([panelRing(5.425,1.34,1.27,.347),panelRing(5.531,1.34,1.27,.347),
            panelRing(5.59,1.231,1.175,.327),circle(5.59,.537,8)],"steel","z",true);
      loft([circle(5.59,.537,8),circle(5.578,.507,8),circle(5.458,.486,8)],"dark","z",true);
      const face=shell("dark",circle(5.456,.49,8),circle(5.46,.49,8));
      face.material=k.materials.dark.clone();
      face.material.userData.originalColor=0x06090a;
      face.material.name="graphite";
      face.material.envMapIntensity=.09;
      const slide=new T.Group();
      slide.name="Slide";
      slide.add(...group.children.slice(start));
      group.add(slide);
      const fx=new T.Object3D();
      fx.name="FlashOrigin";
      fx.position.set(0,0,5.59);
      slide.add(fx);
    });
    const crown=new T.Group();
    crown.name="Crown";
    crown.add(...root.children.slice(split));
    root.add(crown);
    root.userData.artPivot=crown.name;
    root.animations=HighlandMotion.clips();
    return k.finish();
  }

  window.BuildingMasterV08={
    ...base, specs:{...base.specs,[key]:spec},
    build(name) {
      const root=name===key?make():base.build(name);
      window.HighlandArt.current=root;
      return root;
    },
    pose(root,kind,t){
      base.pose(root,kind,t);
      if(root.userData.key===key){
        const art=window.HighlandArt;
        HighlandMotion.pose(root,art.time,art.traverse,art.turn*pi/180);
        root.updateMatrixWorld(true);
      }
    }
  };
  window.HighlandArt={current:null,turn:0,time:-2,traverse:false};
})();
