using System;
using System.Drawing;
using System.Linq;
namespace Greyhaven {
public partial class Campaign {
 // A vehicle cannot order another commander's infantry to step aside.
 // Allow an adjacent cell, but keep the vehicle off their position even
 // when an old route, a guard order or a moving unit changes the traffic.
 const float AlliedFootGap=Tile*.95f;
 bool AlliedVehicleAndFoot(Piece a,Piece b){
  return ShimenMission&&a.T.Foot!=b.T.Foot&&a.Side!=b.Side&&AreAllies(a.Side,b.Side);
 }
 static bool WithinFootGap(PointF a,PointF b){
  return Math.Abs(a.X-b.X)<AlliedFootGap&&Math.Abs(a.Y-b.Y)<AlliedFootGap;
 }
 bool AlliedFootAt(Piece vehicle,PointF point){
  return ShimenMission&&!vehicle.T.Foot&&Units.Any(u=>u.Deployed&&u.Path.Count==0&&
   AlliedVehicleAndFoot(vehicle,u)&&WithinFootGap(point,u.P));
 }
 bool TrafficConflict(Piece mover,PointF point,Piece other,PointF at){
  return AlliedVehicleAndFoot(mover,other)?WithinFootGap(point,at):TrafficContact(mover.T,point,other.T,at);
 }
 RectangleF[] MarchTraffic(Piece unit,PointF goal){
  if(unit.T.Foot||unit.Side<0)return null;
  if(!ShimenMission)return MineTraffic(unit,goal,ParkedNeutral);
  return MineTraffic(unit,goal,u=>ParkedNeutral(u)||u.Path.Count==0&&AlliedVehicleAndFoot(unit,u));
 }
 // Ground cells, not the circumcircle around the rendered turret/barrel. This
 // admits adjacent vehicle cells while preserving a small gap between bodies.
 public static bool TrafficContact(TypeInfo a,PointF ap,TypeInfo b,PointF bp){
  float x=Math.Abs(ap.X-bp.X),y=Math.Abs(ap.Y-bp.Y);
  if(!a.Foot&&!b.Foot)return x<a.TrafficRadius+b.TrafficRadius&&y<a.TrafficRadius+b.TrafficRadius;
  if(a.Foot&&b.Foot)return x*x+y*y<(a.TrafficRadius+b.TrafficRadius)*(a.TrafficRadius+b.TrafficRadius);
  float square=a.Foot?b.TrafficRadius:a.TrafficRadius,circle=a.Foot?a.TrafficRadius:b.TrafficRadius;
  x=Math.Max(0,x-square);y=Math.Max(0,y-square);return x*x+y*y<circle*circle;
 }
}
}
