// Chapter six art only. One timeline drives the V09 bake and glTF clips.
window.HighlandMotion=(()=>{
  const T=THREE;
  const clamp=v=>Math.max(0,Math.min(1,v));
  function ease(v){v=clamp(v);return v*v*(3-2*v);}
  const lead=1.2,tail=2.6;
  const targets=['Slide','MantleL','MantleR','Crown'];
  function sample(t,turn=false) {
    const advance=turn ? .46*(1-ease((t+1.08)/.796))-.008*Math.sin(clamp((t+.32)/.26)*Math.PI) : 0;
    const q=new T.Quaternion().setFromAxisAngle(new T.Vector3(0,1,0),advance);
    const p=Math.max(0,t);
    const shock=Math.sin(p*32)*Math.exp(-p*8)*clamp(1-p/.63);
    const sink=ease(p/.122)*(1-ease((p-.122)/.285));
    const pull=1.075*(1-Math.pow(1-clamp(p/.145),2.65))*(1-ease((p-.245)/1.245));
    const settle=.031*Math.sin(Math.PI*clamp((p-1.395)/.22));
    const dt=p<.63?shock:0;
    return [[0,0,-pull+settle],[-.058*dt,-.044*sink,-.16*sink-.049*dt],
            [.058*dt,-.044*sink,-.16*sink-.049*dt],[0,-.03*sink,0],q.toArray()];
  }
  function pose(root,time,turn,yaw){
    const v=sample(time,turn);
    targets.forEach((name,i)=>root.getObjectByName(name).position.fromArray(v[i]));
    const crown=root.getObjectByName('Crown');
    crown.quaternion.fromArray(v[4]);
    crown.rotateY(yaw);
  }
  function clip(turn){
    const offset=turn?lead:0, duration=offset+tail;
    const times=[],values=[[],[],[],[],[]];
    for(let i=0;i<=Math.round(duration*60);i++){
      const t=i/60;
      times.push(t);
      sample(t-offset,turn).forEach((v,j)=>values[j].push(...v));
    }
    const tracks=targets.map((name,i)=>new T.VectorKeyframeTrack(name+'.position',times,values[i]));
    if(turn)tracks.push(new T.QuaternionKeyframeTrack('Crown.quaternion',times,values[4]));
    return new T.AnimationClip(turn?'TurnAndFire':'Fire',duration,tracks).optimize();
  }
  return {pose,lead,tail,clips:()=>[clip(false),clip(true)]};
})();
