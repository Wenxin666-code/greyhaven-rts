using System;
using System.Drawing;
using System.Linq;
namespace Greyhaven {
public partial class Campaign {
 public bool RelayMission {get{return River!=null&&River.IsRelay;}}
 public static readonly TypeInfo RelayType=new TypeInfo("relay","中继控制站","",720,1800,0,0,150,0,0,0);
 public Piece RelayStation {get;private set;}
 public const float RelayDuration=360;
 public const int RelaySupportTanks=10;
 public const int RelayDefenseAttackBonus=1000;
 public const int RelayDefenseRangeBonus=200;
 internal bool HasRelayDefenseBonus(Piece piece) => RelayMission && piece.Side == 1 && piece.T.Key == "post";
 public float RelayProgress {get;private set;}
 public string RelayFailure {get;private set;}
 public bool RelaySupportResolved {get;private set;}
 public bool RelaySupportGranted {get;private set;}
 public float RelaySupportAt {get;private set;}
 public string RelaySupportNotice {get;private set;}
 string relayRestorationNotice;
 float relayRestorationNoticeUntil;
 internal string RelayRestorationNotice => Time<relayRestorationNoticeUntil?relayRestorationNotice:null;
 int lastRelaySide=1,relayMilestone;bool relayEngineerWarning;
 public static bool IsRelayStation(Piece piece){return piece!=null&&piece.T.Key=="relay";}
 public string RelayStatus {get{return Lost?RelayFailure:Won?"区域通信已恢复":RelayStation==null||!RelayStation.Alive?"中继站已毁":RelayStation.Side==0?"正在恢复通信":RelayProgress>0?"失守暂停 · 重新占领":"派工兵占领中继站";}}
 Piece RelaySpawn(string key,int side,PointF origin,float dx,float dy){return Spawn(key,side,origin.X+dx*Tile,origin.Y+dy*Tile);}
 void SetupRelayMission(){
  Ore.Clear();foreach(var p in River.Ore)Ore.Add(new OrePatch((p.X+.5f)*Tile,(p.Y+.5f)*Tile,2400));
  var p0=Home(0);RelaySpawn("mcv",0,p0,0,0);RelaySpawn("squad",0,p0,2,-3);RelaySpawn("squad",0,p0,3.5f,-2);RelaySpawn("engineer",0,p0,-2,-3);RelaySpawn("ifv",0,p0,4,2);
  foreach(var h in River.Houses)Spawn(h.Kind,-1,(h.Lot.X+h.Lot.Width*.5f)*Tile,(h.Lot.Y+h.Lot.Height*.5f)*Tile);
  var p1=Home(1);RelaySpawn("hq",1,p1,0,0);RelaySpawn("power",1,p1,-7,-5);RelaySpawn("power",1,p1,7,-5);
  var refinery=RelaySpawn("refinery",1,p1,-9,7);refinery.StarterDelivered=true;
  var miner=Spawn("miner",1,DockPoint(refinery).X,DockPoint(refinery).Y);miner.DepartingDock=refinery;
  RelaySpawn("barracks",1,p1,5,6);RelaySpawn("factory",1,p1,10,0);RelaySpawn("post",1,p1,-7,-1);
  for(int i=0;i<4;i++)RelayGuard("squad",new PointF(p1.X+(-3+i)*Tile,p1.Y+4*Tile));
  RelaySpawn("tank",1,p1,1,8);RelaySpawn("ifv",1,p1,3,9);RelaySpawn("engineer",1,p1,-4,5);
  var outerCheckpoint=RiverbendMap.RelayWorld(53,48);
  foreach(var origin in new[]{outerCheckpoint,RiverbendMap.RelayWorld(58,23)}){
   RelayGuard("squad",new PointF(origin.X-2*Tile,origin.Y));RelayGuard("squad",new PointF(origin.X-2*Tile,origin.Y+2*Tile));RelayGuard("at",new PointF(origin.X+3*Tile,origin.Y+2*Tile));
  }
  var station=RiverbendMap.RelayWorld(53,21);RelayStation=Spawn("relay",1,station.X,station.Y);
  Radio="许岑：山脚展开，派工兵夺站。";
 }
 internal void RemoveRetiredRelayPost(){
  if(!RelayMission||RelayStation==null)return;
  // Retire only the two fixed approach posts from earlier maps.
  foreach(var checkpoint in new[]{RiverbendMap.RelayWorld(53,48),RiverbendMap.RelayWorld(58,23)}){
   var cell=new PointF(checkpoint.X+5*Tile,checkpoint.Y);
   var position=Middle(Footprint(Info("post"),cell));
   var post=Units.FirstOrDefault(unit=>unit.Alive&&unit.Side==1&&unit.Id<RelayStation.Id&&
    unit.T.Key=="post"&&unit.P==position);
   if(post==null)continue;
   post.Hp=0;
   post.Dead=25;
   Changed();
  }
 }
 void RelayGuard(string key,PointF p){var unit=Spawn(key,1,p.X,p.Y);Guard(unit);}
 void AnnounceRelayRestoration(string status,string notice){
  Radio=status;
  relayRestorationNotice=notice;
  relayRestorationNoticeUntil=Time+30;
 }
 void TickRelayObjective(float dt){
  if(RelayStation==null||!RelayStation.Alive){Lost=true;RelayFailure="中继控制站被毁，底档没能带出来。";return;}
  if(!Units.Any(u=>u.Alive&&u.Side==0&&!IsRelayStation(u))){Lost=true;RelayFailure="先遣队已失去全部部队与基地。";return;}
  if(RelayStation.Side!=0&&!Units.Any(u=>u.Alive&&u.Side==0&&(u.T.Key=="engineer"||u.T.Key=="barracks"||u.T.Key=="hq"||u.T.Key=="mcv"||u.T.Key=="factory"))&&!Enumerable.Range(0,2).Any(i=>Construction(0,i)!=null&&(Construction(0,i).Type.Key=="barracks"||Construction(0,i).Type.Key=="factory"))){Lost=true;RelayFailure="已失去工兵及重建生产的能力，无法继续夺控。";return;}
  if(lastRelaySide!=RelayStation.Side){
   lastRelaySide=RelayStation.Side;
   if(lastRelaySide==0){
    if(RelayProgress==0)AnnounceRelayRestoration("中继站接管了，守住机房。","中继站拿下了。守住机房，一边把线路接回来，一边翻当晚的底档。");
    else Radio="站拿回来了，接着恢复。";
   }else{
    relayRestorationNotice=null;
    Radio=lastRelaySide<0?"守军撤了，派工兵接管。":"失守。进度保留，派工兵夺回。";
   }
   SetEvent(RelayStation.P,Radio);
  }
  if(RelayStation.Side==0)RelayProgress=Math.Min(RelayDuration,RelayProgress+dt);
  int milestone=(int)(RelayProgress/90);
  if(milestone>relayMilestone){
   relayMilestone=milestone;
   if(milestone==1)AnnounceRelayRestoration("正在调阅当晚底档。","备用线路接通了几条，正在往外调底档，把手上五份令逐条对上。");
   else if(milestone==3)AnnounceRelayRestoration("查到签发记录了，再守会儿。","查到了！041 到 045 全是贺峻签的，发完令他才下令停掉跨区联络。再扛一会儿，把完整底档导出来！");
  }
  bool engineers=Units.Any(u=>u.Alive&&u.Side==0&&u.T.Key=="engineer");if(!engineers&&!relayEngineerWarning&&RelayStation.Side!=0){relayEngineerWarning=true;Radio="工兵没了，去兵营补造。";}if(engineers)relayEngineerWarning=false;
  ResolveRelaySupport();
  if(RelayStation.Side==0&&RelayProgress>=RelayDuration-.001f){Won=true;Radio="底档导完了，通了几条线。";}
 }
 void ResolveRelaySupport(){
  if(!RelayMission||RelaySupportResolved||RelayProgress<RelayDuration*.5f)return;
  // Resolve once against cumulative restoration, including a large simulation step.
  // Defeated factions stay defeated. The one-off convoy bypasses the slow
  // factory queue and enters on the existing eastern supply road.
  RelaySupportResolved=true;RelaySupportAt=Time;
  RelaySupportGranted=!HasSurrendered(1)&&CanStillResist(1);
  if(RelaySupportGranted){
   var entry=RiverbendMap.RelayWorld(68,18);
   var type=Info("tank");
   int arrived=0;
   for(int ring=0;ring<=12&&arrived<RelaySupportTanks;ring++)for(int step=0;step<(ring==0?1:24)&&arrived<RelaySupportTanks;step++){
    double angle=step*Math.PI/12;
    var p=new PointF(entry.X+(float)Math.Cos(angle)*ring*Tile,entry.Y+(float)Math.Sin(angle)*ring*Tile);
    if(Blocked(p,type.Clearance,null)||Units.Any(u=>u.Deployed&&TrafficContact(type,p,u.T,u.P)))continue;
    var probe=new Piece{T=type,Side=1,Hp=type.Hp,P=p};PointF approach;
    if(!RelayApproach(probe,null,out approach))continue;
    var tank=Spawn("tank",1,p.X,p.Y);arrived++;
    QueueAiMarch(new[]{tank},approach,true,true,true);
    relayWings.Add(new RelayWing{Units=new[]{tank},Approach=approach,InitialCount=1,OrderedAt=Time,ProgressAt=Time,BestDistance=float.MaxValue});
   }
   RelaySupportNotice=$"东麓公路冒出敌军坦克，{arrived} 辆，正往中继站开过来！";
  }else RelaySupportNotice="恢复过半了。守军抽不出人手反扑，东麓公路没动静。";
  Radio=RelaySupportGranted?"东麓公路来敌军坦克了！":"恢复过半，东麓没增援。";SetEvent(RelayStation.P,RelaySupportNotice);
 }
}
}
