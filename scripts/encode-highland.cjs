// Preview only. Synthesised stereo accents, never played on the host desktop.
const fs=require('node:fs'),path=require('node:path'),{spawnSync}=require('node:child_process');
const dir=path.resolve(__dirname,'../.cache/highland-tools/preview');
const review=path.resolve(__dirname,'../art/source/highland-v01/review');
const rate=48000,tau=Math.PI*2;
function sound({cues,total,FPS}){
  const n=Math.round(total*rate/FPS),out=new Float32Array(n*2);
  let seed=9917;
  const noise=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/2147483648)-1;
  function mix(start,length,pan,gain,synth){
    const at=Math.round(start*rate),end=Math.min(n-at,Math.round(length*rate));
    for(let i=0;i<end;i++){
      const v=synth(i/rate)*gain*Math.min(1,i/36,(end-i)/160);
      out[(i+at)*2]+=v*Math.sqrt(1-pan);
      out[(i+at)*2+1]+=v*Math.sqrt(1+pan);
    }
  }
  function clunk(at,volume,pan){
    let low=0;
    mix(at,.28,pan,volume,t=>{
      low+=.28*(noise()-low);
      return (low*1.45*Math.exp(-27*t)+.33*Math.sin(tau*119*t)*Math.exp(-34*t)
             +(.17*Math.sin(tau*703*t)+.06*Math.sin(tau*1476*t))*Math.exp(-22*t));
    });
  }
  function motor(at,volume,duration,pan){
    let low=0;
    mix(at,duration,pan,volume,t=>{
      low+=.085*(noise()-low);
      const ramp=Math.pow(Math.sin(Math.PI*t/duration),.63);
      return ramp*(low+.18*Math.sin(tau*(55*t+12*t*t))+.11*Math.sin(tau*(191*t+7*t*t)));
    });
  }
  motor(.094,.145,.864,.13);clunk(.94,.121,.15);
  cues.forEach((frame,j)=>{
    const at=frame/FPS,vol=j?.69:1,pan=[-.07,-.23,.33,-.39][j];
    let bass=0,mid=0;
    mix(at,1.94,pan,vol,t=>{
      const w=noise();
      bass+=.016*(w-bass);mid+=.16*(w-mid);
      const air=mid*1.68*Math.exp(-t*10)+w*.66*Math.exp(-t*52);
      const thud=Math.sin(tau*(46*t+2.2*(1-Math.exp(-t*33))));
      return air+thud*.63*Math.exp(-t*7.6)+bass*3.29*Math.exp(-t*2.96);
    });
    for(const [delay,side] of [[.086,-.35],[.187,.4],[.341,-.15]]){
      let low=0,high=0;
      mix(at+delay,1.94,side,vol*.53,t=>{
        low+=.009*(noise()-low);high+=.082*(noise()-high);
        return (2.62*low*Math.exp(-t*2.45)+.52*high*Math.exp(-t*5))*Math.min(1,t*58);
      });
    }
    clunk(at+.144,.34*vol,pan);
    motor(at+.31,.115*vol,1.156,pan);
    clunk(at+1.445,.17*vol,pan);clunk(at+1.485,.103*vol,pan);
  });
  const pcm=Buffer.alloc(out.length*2);
  for(let i=0;i<out.length;i++)pcm.writeInt16LE(Math.round(26500*Math.tanh(out[i]*1.27)),i*2);
  return pcm;
}
function encode(){
  const stage=JSON.parse(fs.readFileSync(path.join(dir,'stage.json'),'utf8'));
  const exe=process.env.GREYHAVEN_FFMPEG||'ffmpeg';
  const seq=['-framerate',String(stage.FPS),'-i','shot-%03d.jpg'];
  function ff(args){
    const p=spawnSync(exe,['-v','error','-nostdin','-y',...args],{cwd:dir,windowsHide:true,encoding:'utf8'});
    if(p.error)throw p.error;
    if(p.status!==0)throw Error(p.stderr.slice(-800));
  }
  fs.mkdirSync(review,{recursive:true});
  fs.writeFileSync(path.join(dir,'preview.pcm'),sound(stage));
  ff([...seq,'-f','s16le','-ar',String(rate),'-ac','2','-i','preview.pcm','-frames:v',String(stage.total),
    '-c:v','libx264','-crf','15','-threads','4','-preset','medium','-pix_fmt','yuv420p','-c:a','aac',
    '-b:a','192k','-movflags','+faststart','motion.mp4']);
  ff(['-xerror','-i','motion.mp4','-f','null','-']);
  ff([...seq,'-vf','fps=24,scale=720:450:flags=lanczos','-c:v','libwebp_anim','-quality','79',
    '-compression_level','3','-loop','0','-an','motion.webp']);
  for(const file of ['motion.mp4','motion.webp'])fs.copyFileSync(path.join(dir,file),path.join(review,file));
}
module.exports=encode;
if(require.main===module)encode();
