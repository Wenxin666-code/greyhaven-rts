// Shared industrial kit, grid scale and material IDs from buildings-v09.
// Only paint is tinted. Steel, cast concrete, windows, freight and safety stripes stay neutral.
(() => {
  const parent = window.BuildingMasterV08;
  const masters = window.ShimenMasters = {
    warehouse: {w:7, d:3, name:"货运库房", build:warehouse},
    "shimen-containers": {w:5, d:2, build:cargo},
    "shimen-outbound": {w:5, d:2, build:outbound},
    "shimen-pallets": {w:5, d:2, build:pallets},
    "shimen-shelter": {w:5, d:2, build:shelter},
    "shimen-gate": {w:1, d:7, build:gate},
    "shimen-gantry": {w:3, d:7, build:gantry}
  };
  window.BuildingMasterV08 = {
    ...parent, specs:{...parent.specs, ...masters},
    build(key) {
      if (!masters[key]) return parent.build(key);
      const k = ArchitectureKit.create(key, masters[key]);
      masters[key].build(k);
      k.root.userData.civilian = key === "warehouse";
      window.ShimenRoot = k.finish();
      return window.ShimenRoot;
    }
  };

  // Sealed cases use the same corner castings and pale straps as the harbour consignments.
  function container(k,x,y,z,width,coat) {
    const {box,bevel} = k;
    bevel(x,y+.31,z,width,.62,.77,coat,.017);
    for (let i=1; i<12; i++)
      box(x-width*.5+width*i/12,y+.31,z+.39,.035,.54,.032,"edge");
    for (const sign of [-1,1]) {
      const end=x+sign*(width*.5-.04);
      box(x,y+.61,z+sign*.36,width,.052,.065,"steel");
      box(end,y+.319,z,.065,.64,.817,"edge");
      for (const side of [-1,1]) {
        box(end,y+.6,z+side*.363,.102,.096,.102,"steel");
        box(end,y+.06,z+side*.363,.102,.096,.102,"steel");
      }
      box(x+width*.5+.016,y+.31,z+sign*.17,.034,.53,.03,"edge");
    }
    box(x+width*.5+.006,y+.31,z,.026,.53,.028,"dark");
    for(let i=-1;i<=1;i++) bevel(x+i*width*.294,y+.645,z,width*.275,.032,.64,coat,.005);
    box(x+width*.5-.22,y+.39,z+.42,.21,.14,.018,"wall");
  }

  function crate(k,x,y,z,width=.8) {
    const {box,bevel,beam} = k;
    for (const dx of [-.32,.32]) box(x+dx*width,y+.04,z,.105,.08,.66,"steel");
    bevel(x,y+.33,z,width,.51,.67,"brick",.024);
    for (const i of [-1,1]) {
      box(x+i*(width*.5-.105),y+.338,z,.046,.54,.705,"edge");
      box(x,y+.338+i*.20,z+.341,width,.046,.03,"concrete");
      box(x+width*.5,y+.344,z+i*.254,.032,.5,.045,"wall");
    }
    beam([x-width*.32,y+.15,z+.36],[x+width*.32,y+.52,z+.36],.032,.032,"wall");
    box(x+width*.5+.016,y+.388,z,.018,.114,.185,"edge");
  }

  function drums(k,x,z) {
    for(const dx of [-.215,.215]) for(const dz of [-.215,.215]) {
      k.cylinder(x+dx,.288,z+dz,.194,.556,"steel",12);
      for(const y of [.093,.423,.565]) k.cylinder(x+dx,y,z+dz,.208,.038,y<.5?"yellow":"edge",12);
      k.cylinder(x+dx,.587,z+dz,.169,.015,"steel",12);
      k.cylinder(x+dx+.076,.60,z+dz,.033,.022,"edge",8);
    }
  }

  // The eight outbound loads and the loose stacks on the platform share the masters.
  window.ShimenStores={crate,drums};

  function cargo(k) {
    k.part("marshalled empty and loaded cases","shell",[0,0,0],()=>{
      container(k,-1.22,0,-.49,2.22,"steel");
      container(k,-1.22,.67,-.49,2.22,"wall");
      container(k,1.19,0,-.49,2.31,"brick");
      container(k,-1.22,0,.45,2.22,"concrete");
      for (let i=0;i<2;i++) crate(k,.58+i*1.21,0,.44,1.06);
    });
  }

  function outbound(k) {
    k.part("outbound cases by the engine","shell",[0,0,0],()=>{
      container(k,1.142,0,-.485,2.421,"brick");
      container(k,1.142,.67,-.485,2.421,"steel");
      container(k,1.142,0,.434,2.421,"steel");
      for (const x of [-1.89,-.77]) crate(k,x,0,-.454,.986);
      crate(k,-.77,.609,-.454,.986);
      crate(k,-.77,0,.394,.986);
      drums(k,-1.885,.422);
    });
  }

  function pallets(k) {
    k.part("spare parts and drum pallet","shell",[0,0,0],()=>{
      for(let i=0;i<4;i++) crate(k,-1.87+i*1.05,0,-.48,.96);
      for(let i=0;i<2;i++) crate(k,-1.87+i*1.05,.61,-.48,.96);
      for(let i=0;i<3;i++) crate(k,-1.87+i*1.05,0,.38,.96);
      drums(k,1.94,.39);
      drums(k,1.04,.47);
    });
  }

  function shelter(k) {
    const {part,box,bevel,beam,lamp}=k;
    part("transit dock","foundation",[0,0,0],()=>{
      bevel(0,.068,0,4.96,.136,1.96,"concrete");
      for(const i of [-2,-1,0,1,2]) box(i,.092,.975,.175,.086,.045,"rubber");
      for(let i=0;i<3;i++) crate(k,-1.74+i*1.08,.14,-.25,.98);
      crate(k,-1.72,.74,-.25,.95);
      crate(k,1.49,.14,.18,1.05);
    });
    part("cantilever canopy","shell",[0,.14,0],()=>{
      for(const x of [-2.24,0,2.24]) {
        bevel(x,.91,-.76,.119,1.56,.148,"steel",.012);
        box(x,.34,-.75,.175,.4,.17,"yellow");
        beam([x,.98,-.73],[x,1.59,.46],.072,.072,"edge");
        box(x,1.62,-.07,.15,.11,1.74,"steel");
      }
      for (let i=0;i<8;i++) bevel(-2.17+i*.62,1.742,-.024,.596,.094,1.82,"paint",.018);
      for(const edge of [-1,1]) box(0,1.69,edge*.887,4.97,.156,.088,"edge");
      for(const x of [-1.17,1.17]) lamp(x,1.53,.807,.21);
    });
  }

  function warehouse(k) {
    const {part,box,bevel,prism,beam,vent,sideWindows,windowBand,sidePanel,panel,
      rail,hvac,roofVent,pipe,lamp,hazard,door,stairs,antenna}=k;
    part("platform and buffer blocks","foundation",[0,0,0],()=>{
      bevel(0,.055,0,6.98,.11,2.98,"concrete",.016);
      bevel(-.81,.179,-.018,5.25,.149,2.84,"wall",.015);
      box(-.81,.144,1.401,5.24,.085,.037,"steel");
      for (let i=0;i<3;i++) {
        const x=-2.5+i*1.69;
        for(const side of [-1,1]) {
          box(x+.562*side,.168,1.421,.148,.169,.096,"rubber");
          box(x+.562*side,.22,1.474,.125,.049,.021,"yellow");
        }
        hazard(x,.259,1.262,.76,.184);
      }
      stairs(2.57,1.19,.75,5);
    });
    part("transfer hall posts and doors","shell",[-.82,.24,-.29],()=>{
      prism(-.82,.245,-.33,5.12,1.372,2.10,"wall",.987);
      for(let i=0;i<4;i++) {
        const x=-3.36+i*1.69;
        bevel(x,.956,.754,.144,1.48,.156,"edge",.016);
        box(x,.415,.838,.145,.32,.043,"steel");
        beam([x,.989,.827],[x,1.348,1.34],.061,.061,"steel");
      }
      for(let i=0;i<3;i++) {
        const x=-2.51+i*1.69;
        box(x,.785,.745,1.33,1.084,.065,"dark");
        const rows=[4,11,2][i];
        for(let j=0;j<rows;j++) box(x,1.247-.09*j,.791,1.226,.081,.049,j===rows-1?"edge":"steel");
        for(const dx of [-.673,.673]) {
          box(x+dx,.794,.811,.068,1.079,.081,"steel");
          for(let j=0;j<3;j++) box(x+dx,.414+j*.207,.862,.072,.089,.029,"yellow");
        }
        if (i===0) crate(k,x-.188,.26,1.04,.819);
        if (i===2) for(const dx of [-.287,.259]) crate(k,x+dx,.26,1.025,.481);
        windowBand(x,1.534,.76,1.359,.174,5);
        lamp(x,1.311,.87,.165);
      }
      bevel(-.824,1.355,1.101,5.24,.083,.721,"steel",.014);
      box(-.824,1.345,1.457,5.235,.078,.055,"paint");
    });
    part("sawtooth clerestory and roof caps","roof",[-.818,1.64,-.31],()=>{
      bevel(-.821,1.68,-.317,5.266,.126,2.255,"edge",.015);
      for(let i=0;i<3;i++) {
        const x=-2.522+i*1.7;
        prism(x,1.73,-.321,1.65,.107,2.115,"concrete",.96);
        box(x,1.982,.65,1.59,.425,.137,"wall");
        windowBand(x,2.042,.72,1.382,.183,6);
        for(let j=0;j<4;j++) {
          const z=-1.098+j*.532;
          const y=1.91+j*.113;
          box(x,1.784+j*.055,z,1.572,.15+j*.11,.545,"steel");
          bevel(x,y,z,1.668,.114,.547,"paint",.017).rotation.x=-.209;
          box(x+.765,y+.057,z,.035,.029,.54,"edge").rotation.x=-.209;
        }
        // Sloping metal sheets sit above a recessed band of high windows.
        for (const side of [-1,1])
          beam([x+.82*side,1.867,-1.41],[x+.82*side,2.32,.766],.052,.058,"edge");
        box(x,2.295,.781,1.66,.09,.065,"paint");
        for (const offset of [-.408,0,.408])
          beam([x+offset,1.916,-1.36],[x+offset,2.357,.712],.026,.043,"edge");
        if (i===1) {
          // A single bank of roof lights breaks up the repeating exhaust cowls.
          bevel(x,2.143,-.336,1.295,.111,.713,"steel",.016).rotation.x=-.209;
          for (let j=-1;j<=1;j++)
            box(x+j*.41,2.208,-.336,.363,.034,.588,"glass").rotation.x=-.209;
        } else {
          bevel(x-.324,2.13,-.29,.568,.17,.471,"steel");
          roofVent(x-.324,2.225,-.29,.475,.372);
        }
      }
    });
    part("glazed dispatch office","shell",[2.559,.11,-.096],()=>{
      prism(2.558,.11,-.106,1.715,1.78,2.584,"wall",.98);
      for (const x of [1.752,3.361]) for(const z of [-1.331,1.112])
        bevel(x,1.006,z,.1,1.797,.102,"edge",.012);
      box(2.558,.918,1.18,1.686,.115,.09,"steel");
      box(3.417,.918,-.11,.085,.115,2.56,"steel");
      windowBand(2.556,1.442,1.173,1.42,.553,4);
      sideWindows(3.388,1.442,-.105,2.182,.55,6);
      door(2.58,.14,1.182,.485,.704);
      for (const x of [2.008,3.145]) panel(x,.534,1.193,.364,.554);
      for(let i=0;i<4;i++) sidePanel(3.418,.519,-.93+i*.536,.474,.53);
      vent(3.444,.526,.143,.335,.25,true,5);
      bevel(2.56,1.923,-.095,1.804,.126,2.677,"edge",.015);
      for (const x of [2.158,2.966]) for(const z of [-.705,.518])
        bevel(x,2.007,z,.779,.051,1.179,"paint",.009);
      rail([1.79,2.03,-1.28],[3.32,2.03,-1.28],.113);
      hvac(2.758,2.045,-.585,.732,.576);
      pipe([[3.045,2.11,-.54],[3.23,2.106,-.54],[3.232,2.06,.52]],.038);
      antenna(1.996,2.04,.768,.634);
      lamp(2.576,.899,1.255,.197);
    });
  }

  function gantry(k) {
    const {part,box,bevel,beam,rail,pipe,cylinder,hazard,windowBand,sideWindows,vent,lamp}=k;
    part("runway bogies and lattice bents","foundation",[0,0,0],()=>{
      for (const sign of [-1,1]) {
        const z=3*sign;
        bevel(0,.192,z,2.966,.166,.513,"steel",.014);
        bevel(0,.302,z,2.749,.094,.589,"edge",.012);
        for (const dx of [-1,1]) {
          const x=dx*1.118;
          for(const offset of [-.17,.17]) {
            cylinder(x+offset,.136,z,.134,.555,"rubber",12).rotation.x=Math.PI/2;
            cylinder(x+offset,.136,z,.079,.579,"steel",10).rotation.x=Math.PI/2;
          }
          bevel(x,.415,z,.67,.244,.641,"paint",.017);
          hazard(x,.539,z,.56,.449);
          const near=dx*.344;
          for(const face of [-1,1]) {
            beam([x,.483,z+.182*face],[near,2.988,z+.182*face],.102,.115,"steel");
            for(let j=0;j<4;j++) {
              const a=x+(near-x)*j/4, b=x+(near-x)*(j+1)/4;
              beam([a,.49+j*.62,z-.17*face],[b,1.11+j*.62,z+.17*face],.048,.048,"edge");
            }
          }
          beam([x,.53,z-.27*sign],[near,2.979,z-sign*.94],.082,.082,"steel");
          beam([x,.538,z+.24],[near,2.95,z+.24],.087,.082,"paint");
          bevel(near,2.833,z,.38,.362,.61,"paint",.025);
        }
        box(0,2.44,z,1.157,.118,.451,"steel");
      }
    });
    part("walking platform and cross bracing","shell",[0,3.02,0],()=>{
      for(const x of [-.332,.332]) {
        for(const y of [2.99,3.501]) box(x,y,0,.197,.104,6.91,"paint");
        box(x,3.58,0,.076,.077,6.842,"edge");
        for(let i=0;i<12;i++) {
          const z=-3.36+i*.56;
          beam([x,i%2?3.5:3,z],[x,i%2?3:3.5,z+.56],.073,.068,"steel");
          if(i%3===0) box(x,3.252,z,.142,.498,.078,"edge");
        }
        for(const sign of [-1,1]) bevel(x,3.253,sign*2.92,.236,.46,.929,"paint",.018);
      }
      box(.622,2.994,0,.481,.071,6.828,"steel");
      rail([.852,3.033,-3.37],[.852,3.033,3.37],.238,"edge");
      for(const z of [-3.35,-1.74,0,1.74,3.35]) box(0,3.002,z,.9,.076,.096,"steel");
      for(const z of [-3.17,3.17]) lamp(.468,3.273,z,.22,true);
    });
    part("suspended operator cab","systems",[.747,2.447,2.28],()=>{
      bevel(.72,2.503,2.206,.786,.813,.859,"paint",.048);
      bevel(.72,2.137,2.206,.854,.102,.91,"steel",.014);
      windowBand(.72,2.596,2.637,.649,.422,3);
      sideWindows(1.102,2.596,2.201,.724,.42,2);
      for(const x of [.443,1.038]) beam([x,2.889,2.635],[x,2.992,2.945],.051,.056,"steel");
      pipe([[1.154,2.86,2.621],[1.256,2.86,2.77],[1.265,.44,3.12]],.029);
      for(const z of [2.85,3.18]) box(1.259,1.71,z,.044,2.596,.044,"edge");
      for(let j=0;j<15;j++) box(1.26,.493+j*.17,3.014,.032,.033,.343,"edge");
    });
    part("hoist drum and spreader","systems",[0,3.6,-1.3],()=>{
      bevel(0,3.665,-1.42,1.164,.148,1.276,"steel",.014);
      bevel(0,3.944,-1.689,.887,.473,.592,"paint",.036);
      vent(.451,3.966,-1.697,.409,.271,true,5);
      cylinder(0,3.925,-1.143,.18,.837,"dark",16).rotation.z=Math.PI/2;
      for(const x of [-.397,-.14,.14,.397])
        cylinder(x,3.925,-1.143,.217,.032,"edge",16).rotation.z=Math.PI/2;
      for (const dx of [-1,1]) for(const z of [-1.621,-1.16])
        beam([dx*.344,3.564,z],[dx*.471,1.724,z],.035,.035,"dark");
      bevel(0,1.691,-1.39,1.41,.117,.593,"yellow",.015);
      hazard(0,1.754,-1.39,1.279,.44);
      for (const x of [-.618,.618]) box(x,1.57,-1.395,.127,.143,.577,"steel");
    });
  }

  function gate(k) {
    const {part,box,bevel,beam,sidePanel,cylinder,vent,lamp}=k;
    for(const sign of [-1,1]) {
      const z=sign*2.272;
      part("checkpoint plinth "+sign,"foundation",[0,0,z],()=>{
        bevel(0,.064,sign*2.65,.819,.128,1.618,"concrete",.016);
        bevel(0,.483,sign*3.003,.29,.766,.731,"wall",.025);
        bevel(0,.896,sign*3.003,.382,.101,.794,"steel",.019);
        bevel(0,.482,z,.61,.71,.697,"steel",.038);
        sidePanel(.308,.472,z,.56,.525);
        vent(.344,.44,z,.383,.262,true,5);
        bevel(0,.861,z,.669,.126,.768,"paint",.011);
        for(const dx of [-.326,.326]) {
          cylinder(dx,.279,z-.291*sign,.063,.416,"yellow",8);
          cylinder(dx,.347,z-.291*sign,.067,.098,"dark",8);
        }
      });
      part("raised barrier and signal "+sign,"systems",[0,.9,z],()=>{
        cylinder(0,1.028,z,.152,.494,"dark").rotation.z=Math.PI/2;
        for(let i=0;i<9;i++) {
          beam([0,.997+i*.189,z-i*.039*sign],[0,1.186+i*.189,z-(i+1)*.039*sign],
            .117,.126,i%2?"yellow":"edge");
        }
        cylinder(0,1.332,sign*3.21,.048,1.653,"steel",8);
        bevel(0,2.19,sign*3.21,.348,.218,.32,"steel",.013);
        lamp(.183,2.209,sign*3.21,.23,true);
      });
    }
  }
})();
