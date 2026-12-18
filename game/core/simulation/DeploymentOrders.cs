using System;
using System.Linq;
using System.Drawing;
namespace Greyhaven {
public partial class Campaign {
 const float VehicleRepathDelay=.6f;
 const float NeutralBlockageTimeout=60f/ReferenceBalance.FramesPerGameSecond;
 // A parked neutral vehicle cannot yield to a marching unit.
 static bool ParkedNeutral(Piece unit){
  return unit.Side<0&&unit.Deployed&&!unit.T.Building&&!unit.T.Foot&&unit.Path.Count==0;
 }
 bool NeutralParkingBlocked(Piece unit,PointF destination){
  return !unit.T.Foot&&Units.Any(blocker=>blocker!=unit&&ParkedNeutral(blocker)&&
   TrafficContact(unit.T,destination,blocker.T,blocker.P));
 }
 bool ResolveParking(Piece unit,ref PointF destination){
  if(NeutralParkingBlocked(unit,destination))return false;
  if(!AlliedFootAt(unit,destination))return true;
  if(Blocked(destination,Clearance(unit),null))return false;
  // Preserve the click, but park on the near side of an occupied point.
  // Hover and orders use the same choice. Don't stack a formation's slots.
  float best=float.MaxValue;
  var chosen=destination;
  foreach(var dir in ExitYieldDirections){
   var p=new PointF(destination.X+dir.X*Tile,destination.Y+dir.Y*Tile);
   float cost=Dist(p,unit.P)+Dist(p,destination);
   if(cost>=best||!FreeCombatSlot(unit,p)||Units.Any(u=>u!=unit&&u.Deployed&&u.Path.Count>0&&
      AreAllies(unit.Side,u.Side)&&TrafficConflict(unit,p,u,u.Path.Last())))continue;
   best=cost;chosen=p;
  }
  destination=chosen;
  return best<float.MaxValue;
 }
 PointF TrackStep(Piece o,PointF waypoint,PointF next,float dt){
  if(Dist(o.P,waypoint)<.001f)return waypoint;
  var obstacle=Units.FirstOrDefault(u=>u!=o&&u.Deployed&&!u.T.Building&&TrafficConflict(o,next,u,u.P)&&
   Dist(u.P,next)<Dist(u.P,o.P)&&!CanCrush(o,u));
  if(obstacle==null){
   if(o.Side>=0&&o.T.CrushesInfantry)CrushOnTrack(o,next);
   o.TrafficBlocked=0;return next;
  }
  o.TrafficBlocked+=dt;
  if(obstacle.Path.Count>0){
   var ahead=obstacle.Path.Peek();
   float dx=ahead.X-obstacle.P.X,dy=ahead.Y-obstacle.P.Y;
   float dot=dx*(next.X-o.P.X)+dy*(next.Y-o.P.Y);
   if(AlliedVehicleAndFoot(o,obstacle)){
    // Let a crossing finish. A premature detour can turn down the very
    // lane the infantry is taking. Still replan for stalled/head-on traffic.
    float cross=dx*(next.Y-o.P.Y)-dy*(next.X-o.P.X);
    float crossingTime=2.5f*Tile/Math.Max(1,ReferenceBalance.Speed(obstacle));
    if(o.TrafficBlocked<VehicleRepathDelay||Math.Abs(cross)>Math.Abs(dot)&&
       obstacle.StalledFor<VehicleRepathDelay&&o.TrafficBlocked<crossingTime)return o.P;
   }else if(dot>0&&o.TrafficBlocked<VehicleRepathDelay)return o.P;
  }
  if(o.TrafficWait<=0){
   o.TrafficWait=.45f+(o.Id%4)*.07f;
   if((ParkedNeutral(obstacle)||AlliedVehicleAndFoot(o,obstacle)&&obstacle.Path.Count==0)&&o.Side>=0&&o.Path.Count>0&&!o.Mining&&o.Target==null&&!o.FirePoint.HasValue&&!o.GuardHome.HasValue){
    var destination=o.Path.Last();
    bool destinationOccupied=NeutralParkingBlocked(o,destination)||AlliedFootAt(o,destination);
    if(!destinationOccupied&&PlanRoute(o,destination,MineTraffic(o,destination))){
     o.TrafficBlocked=0;
    }else if(destinationOccupied&&Dist(o.P,destination)<2.25f*Tile||o.TrafficBlocked>=NeutralBlockageTimeout){
     // An already-issued leg ends safely if the goal can no longer be reached.
     o.Path.Clear();o.Goal=o.P;o.TrafficBlocked=0;
     if(o.Waypoints.Count==0)o.Advancing=false;
    }
    return o.P;
   }
   if(o.TrafficBlocked>.4f)NudgeIdleFriend(o,obstacle);
   if(o.Target!=null&&o.TrafficBlocked>.4f&&FindFiringPosition(o,o.Target.P))return o.P;
   if(o.TrafficBlocked>=VehicleRepathDelay&&!TrafficDetour(o,obstacle,waypoint)){
    // A stopped car can occupy an intermediate turn point. Retry the FINAL
    // destination around nearby traffic instead of repeatedly aiming at it.
    var destination=o.Path.Last();if(PlanRoute(o,destination,MineTraffic(o,destination)))o.TrafficBlocked=0;

   }
  }return o.P;
 }
 // Door and dock cells are operational destinations, not extra building foundation.
 public static RectangleF ExitApron(TypeInfo t,RectangleF lot){
  return UnloadingLane(lot);
 }
 public static RectangleF UnloadingLane(RectangleF lot){return new RectangleF(lot.Left+(float)Math.Floor(lot.Width/Tile/2)*Tile,lot.Bottom,Tile,Tile);}
 bool ParkingAllowed(int side,PointF p){return true;}
 public void Halt(Piece o){o.BurstRemaining=0;o.BurstTarget=null;o.Entering=null;ClearMission(o);o.Mining=false;o.Dock=null;o.DockReserved=false;o.DockTicket=0;o.DockRetryAfter=0;o.DockBlockedFor=0;o.Unload=0;o.Path.Clear();o.FirePoint=null;o.Target=null;o.Contact=ContactOrder.None;o.ResumeMarch=false;o.Formation=null;o.Advancing=false;}
 public bool Suppress(Piece o,PointF p){
  if(!o.Deployed||!Armed(o)||!Battlefield.Contains(p))return false;
  Halt(o);o.FirePoint=p;o.Replan=0;return true;
 }
 bool GroundFireTick(Piece o,float dt){
  if(ChangingStance(o))return true;var p=o.FirePoint.Value;if(Dist(o.P,p)>ReferenceBalance.Range(o)||Dist(o.P,p)<MinimumRange(o)){
   if(o.Replan<=0&&!o.T.Building&&!o.Entrenched){ApproachPoint(o,p);o.Replan=1.8f;}return false;
  }
  if(HighlandMission&&!HighlandTrajectory(o,o.P,p)){
   if(o.Replan<=0&&!o.T.Building&&!o.Entrenched){FindFiringPosition(o,p);o.Replan=.6f;}
   return false;
  }
  bool aimed=AimWeapon(o,p,dt);
  if(o.Cool<=0&&aimed&&ReadyToAimFire(o)){
   var hit=WallAt(p)??Units.Where(e=>e!=o&&e.Deployed&&!e.T.IsWall&&Dist(e.P,p)<(e.T.Building?Radius(e.T):14)).OrderBy(e=>Dist(e.P,p)).FirstOrDefault();
   if(hit!=null&&CanShootAt(o,hit))Fire(o,hit);else FireGround(o,p);
  }return true;
 }
}
}
