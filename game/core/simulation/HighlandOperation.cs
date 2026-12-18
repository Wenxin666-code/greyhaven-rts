using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static Greyhaven.RiverbendMap;

namespace Greyhaven;

internal sealed class HighlandOperation
{
    internal sealed class Member
    {
        internal Piece Unit;
        internal string Model, Passenger;
        internal int Side, Wave, Slot;
        internal float BuildAt, Moved, ReleaseAt;
        internal bool Formed, Left, InCourt, Returning, Home, Cancelled;
        // Moved is the distance along the main road. Negative values are
        // off-road, so checkpointed columns can keep their existing routes.
        internal const float SideRoute = -2;
        internal bool Flanking => Moved == SideRoute;
        // Older saves used slots 0..51. Keep their pending production and
        // lanes intact, without changing the serialized member layout.
        internal const int FormationBase=100;
        internal bool Organized => Slot>=FormationBase;
        internal int RankInColumn => Slot-FormationBase;
        internal bool Support => Model is "arty" or FactionVehicles.RocketCarrier;
    }
    internal Piece Tower;
    internal Piece[] Guns=new Piece[3], Works=new Piece[6];
    internal List<Member> Orders=new();
    internal Dictionary<Piece,Member> Column=new();
    internal int Frames, Released, Silenced, Warned, FirstVolleys;
    internal float Seconds=>Frames/60f;
    internal bool Ceasefire(int side)=>side>0&&(Silenced&(1<<side))!=0;
    // A station's first words suspend hostilities. Its commander orders the return
    // after hearing the report. Both clocks derive from the saved simulation frame.
    internal static readonly (int Listen, int Leave)[] StandDownTimes = [
        (0, 0), (2132, 2132), (1940, 1980), (1600, 1640), (1710, 1750), (1820, 1860)
    ];
    internal bool Withdrawing(int side)=>Ceasefire(side)&&Seconds>=StandDownTimes[side].Leave;
    internal const int StrikeAt = 900, Broadcast = 1080, Repeat = 1380, TransmissionComplete = 1500,
        PublicChannel = 1560, LastReport = 2100, SignaturesChecked = 2130, Duration = 2160;
    internal int Verified => Seconds >= LastReport ? 5 : StandDownTimes.Count(t=>t.Listen>0 && Seconds>=t.Listen);
    internal static readonly int[] StartsAt=[75,192,310,428,540,646,744,831,912,984,1054,1122,1191,1259,1327,1394,1459,1520];
    internal static readonly int[] Sizes=[13,16,18,19,20,22,24,26,28,29,30,31,32,33,34,35,35,36];
    // Each camp has its own orders. The original combined quotas are only
    // used by checkpoints whose units are already assigned to the old parade.
    internal static readonly int[] CampSizes=[5,6,6,7,7,7,8,8,8,8,8,8,8,8,8,8,8,7];
    // Allow for the march up the pass. The main body must be near the
    // summit when the five outposts come on air, not still at the factories.
    internal static readonly int[] AssaultAt=[75,220,395,580,765,945,1080,1220,1400,PublicChannel,1680,1800,1920];
    internal const int MainPush=7;
    internal bool Organized => Orders.Count>0 && Orders[0].Organized;
    internal float NextCheck;
    internal int Stage=>Seconds<Broadcast?0:Seconds<PublicChannel?1:2;
    // The three higher bits in the saved notice mask record the interrupted
    // position and whether its one scripted impact has already happened.
    private const int SiteShift = 8, Resolved = 1<<10;
    internal int StrikeSite => ((Warned >> SiteShift)&3)-1;
    internal bool StrikeResolved => (Warned&Resolved)!=0;
    internal void SelectStrikeSite(){
        if (StrikeResolved || StrikeSite>=0) return;
        for(int i=Guns.Length-1;i>=0;i--)
            if(Guns[i].Deployed){Warned|=(i+1)<<SiteShift;return;}
        Warned|=Resolved;
    }
    internal void ResolveStrike(Campaign battle){
        if(StrikeResolved)return;
        SelectStrikeSite();
        if(StrikeSite<0)return;
        var target=Guns[StrikeSite];
        Warned|=Resolved|8;
        if(!target.Alive)return;
        battle.ResolveHighlandImpact(target.P);
    }
    internal bool Active(int side)=>Orders.Any(m=>m.Side==side&&m.Left&&!m.Home&&m.Unit?.Alive==true);
}

public partial class Campaign
{
    internal static Campaign OpenDoublePass()=>new(RiverbendMap.DoublePass());
    internal static Campaign OpenOuterBend()=>new(RiverbendMap.OuterBend());
    internal static Campaign OpenNorthBend()=>new(RiverbendMap.NorthBend());
    internal static Campaign OpenHighland()=>new(RiverbendMap.Highland());
    internal static Campaign OpenOriginalHill()=>new(RiverbendMap.OriginalHill());
    internal bool HighlandMission=>River?.IsHighland==true;
    internal HighlandOperation Highland;
    private static readonly TypeInfo BeaconType=new("beacon","应急联播发射台","",2800,1500,0,0,166,0,1,0){SightCells=15};
    private static readonly WeaponProfile GrandEffect=new("Grand",151,275,37,0,1,1.54f,[1,1,1,1,1,1,.62f,.62f,.62f]);
    private static readonly TypeInfo GrandType=new("grand","战时旧巨炮","",2400,1050,151,37*Tile,154,0,1,GrandEffect.Reload)
        {SightCells=37,Weapon=GrandEffect,EliteWeapon=GrandEffect,Armor=ArmorKind.Steel};
    private Piece OnRidge(string key,int side,float u,float v){
        var q=Ridge(u,v);return Spawn(key,side,q.X,q.Y);
    }
    private void SetupHighland(){
        Highland=new();
        var h=Highland;Funds[0]=8000;
        Ore.Clear();
        // The late reserve is still paid for by ore deliveries. Cutting off a
        // mine or its refinery can deny that camp its final attack.
        float stock=River.Offensive ? 4000 : River.LegacyHighland ? 11000f/River.Ore.Count : River.WidePass ? 3000 : 2000;
        foreach(var p in River.Ore)
            Ore.Add(new OrePatch((p.X+.5f)*Tile,(p.Y+.5f)*Tile,stock));
        h.Tower=OnRidge("beacon",0,0,0);
        for(int i=0;i<3;i++){
            var at=Emplacement(i);
            var gun=h.Guns[i]=Spawn("grand",0,at.X,at.Y);
            gun.Turn=gun.TurretTurn=Bearing(h.Tower.P,at);
        }
        OnRidge("hq",0,-8,-7);OnRidge("power",0,1,-14);
        OnRidge("power",0,7,-15);OnRidge("radar",0,13,-11);
        OnRidge("factory",0,10,-7);OnRidge("barracks",0,14,1);
        if(River.LegacyHighland)OnRidge("refinery",0,-14,-2);
        else{
            OnRidge("oilwell",0,-17,-6);
            OnRidge("oilwell",0,-17,1);
            OnRidge("oilwell",0,-14,7);
        }
        OnRidge("residence",-1,1,12);
        for(int i=0;i<4;i++)OnRidge("squad",0,-3+i*2,7);
        foreach(int sign in new[]{-1,1}){
            OnRidge("at",0,sign*8,6);
            OnRidge("engineer",0,sign*4,-4);
            OnRidge("tank",0,sign*6,10);
        }
        OnRidge("ifv",0,0,4);
        for(int side=1;side<6;side++){
            var q=River.FieldCamp(side);
            Funds[side]=River.LegacyHighland ? 18000 : 3000;
            OnRidge("hq",side,q.X-5,q.Y+2);
            OnRidge("power",side,q.X+5,q.Y+3);
            if(!River.LegacyHighland)OnRidge("refinery",side,q.X,q.Y+5);
            h.Works[side]=OnRidge("factory",side,q.X+3,q.Y-2);
            StartConstruction(Info("barracks"),side);
        }
        if(River.Offensive){PlanAssaults();return;}
        // Each contingent has a vehicle line and an independent barracks line.
        // Wave slots request real production. No unit is created by the timetable.
        string[][] roster=[
            [],
            ["tank","squad",FactionVehicles.RocketCarrier,"ifv","tank","at"],
            ["squad","tank","ifv","at","arty","tank"],
            ["ifv","at","tank","squad","ifv","tank"],
            [FactionVehicles.FlameCarrier,"squad","ifv","tank","at","tank"],
            ["arty","tank","squad","ifv","sniper","tank"]
        ];
        int[] offset=new int[6];
        int[] sides=[3,1,4,2,5];
        for(int wave=0;wave<HighlandOperation.Sizes.Length;wave++){
            var start=HighlandOperation.StartsAt[wave];
            for(int i=0;i<HighlandOperation.Sizes[wave];i++){
                int side=sides[(i+2*wave)%5];
                var line=roster[side];
                var model=line[offset[side]++%line.Length];
                h.Orders.Add(new HighlandOperation.Member{Side=side,Model=model,Wave=wave,Slot=i,
                    BuildAt=Math.Max(0,start-100)+(i/5)*1.1f});
            }
        }
        // Reveal() now opens only the initial units' sight, bounded by the three guns.
    }

    private enum Assault { Screen, Armor, Siege, Infantry, Flank, Combined, Reserve }
    private const int RoadMarch=330, ShoulderMarch=130;
    private static Assault Assignment(int wave,int side)
    {
        if(wave==0)return Assault.Screen;
        if(wave>=HighlandOperation.MainPush)
        {
            // The last reserves can still reach the shoulder in time to fight.
            int remaining=HighlandOperation.StandDownTimes[side].Listen-HighlandOperation.AssaultAt[wave];
            if(remaining<=RoadMarch)return Assault.Flank;
            return wave==HighlandOperation.MainPush ? Assault.Combined : Assault.Reserve;
        }
        return ((wave+side)%5) switch {
            0=>Assault.Flank, 1=>Assault.Siege, 2=>Assault.Infantry,
            3=>Assault.Armor, _=>Assault.Siege
        };
    }
    private void PlanAssaults()
    {
        // These are requisitions, not spawns. Each camp pays for both lines.
        // Load guns in between tanks so a late build can still join its escorts.
        for(int wave=0;wave<HighlandOperation.AssaultAt.Length;wave++)
        for(int side=1;side<=5;side++)
        {
            int at=HighlandOperation.AssaultAt[wave];
            var role=Assignment(wave,side);
            int march=role==Assault.Flank ? ShoulderMarch : RoadMarch;
            if(at+march>=HighlandOperation.StandDownTimes[side].Listen)continue;
            var (tanks,guns,carriers,rifles,guards)=role switch {
                Assault.Screen => (2,0,1,1,1),
                Assault.Armor => (8,0,3,1,1),
                Assault.Siege => (5,6,0,0,4),
                Assault.Infantry => (0,0,3,12,6),
                Assault.Flank => (5,0,4,0,0),
                Assault.Combined => (7,3,0,2,2),
                _ => (4,2,1,2,1)
            };
            // Send advance sections while the camps are developing. Full
            // batteries follow the missile strike.
            if(wave is >=1 and <=5)
            {
                int Advance(int count)=> (count*(wave+2)+8)/9;
                (tanks,guns,carriers,rifles,guards)=
                    (Advance(tanks),Advance(guns),Advance(carriers),Advance(rifles),Advance(guards));
            }
            int slot=0;
            void Add(string key)
            {
                // Keep infantry from spending the whole vehicle budget up front.
                float prepare=Math.Max(0,at-(Info(key).Foot ? 134 : 235));
                Highland.Orders.Add(new HighlandOperation.Member{Side=side,Wave=wave,Model=key,
                    Slot=HighlandOperation.Member.FormationBase+slot++,BuildAt=prepare,ReleaseAt=at});
            }
            for(int i=0;i<Math.Max(tanks,guns);i++){
                if(i<tanks)Add("tank");
                if(i<guns)Add(side==1 && role==Assault.Siege && i%3==0 ? FactionVehicles.RocketCarrier : "arty");
            }
            for(int i=0;i<carriers;i++)Add(side==4 && i==0 ? FactionVehicles.FlameCarrier : "ifv");
            for(int i=0;i<Math.Max(guards,rifles);i++){
                if(i<rifles)Add("squad");
                if(i<guards)Add(side==5 && i==0 ? "sniper" : "at");
            }
        }
    }
    private void DevelopCamp(int side){
        var h=Highland;
        if(h.Ceasefire(side)||!Live(side).Any(p=>p.T.Key=="hq"))return;
        var job=Construction(side,0);
        if(job==null){
            bool Has(string key)=>Units.Any(p=>p.Side==side&&p.Alive&&p.T.Key==key);
            if(!Has("barracks"))StartConstruction(Info("barracks"),side);
            else if(OreReceipts[side]>0 && !Has("radar"))StartConstruction(Info("radar"),side);
            else if(!Has("miner")&&Has("refinery")&&VehicleQueue(side) is {Queue.Count:0})Train(Info("miner"),side,null);
            return;
        }
        if(!job.Ready)return;
        var q=River.FieldCamp(side);
        var site=job.Type.Key=="barracks"?Ridge(q.X-4,q.Y-2):Ridge(q.X+7,q.Y);
        // Search the camp's flat lots; never build over a doorway, road or moving column.
        for(int r=0;r<=5;r++)
        for(int x=-r;x<=r;x++)
        for(int y=-r;y<=r;y++){
            if(Math.Max(Math.Abs(x),Math.Abs(y))!=r)continue;
            var at = new PointF(site.X+x*Tile,site.Y+y*Tile);
            if(River.Offensive && Math.Abs(GroundHeight(at)-GroundHeight(Home(side)))>.05f)continue;
            if(River.At((int)MathF.Floor(at.X/Tile),(int)MathF.Floor(at.Y/Tile))?.Ground==Surface.Road)continue;
            if(PlaceConstruction(job.Type,at,side))return;
        }
    }

    // A negative BuildAt reserves an order already in a saved factory queue.
    private void RequestColumnUnit(HighlandOperation.Member m){
        if(m.BuildAt<0 || Highland.Seconds<m.BuildAt || Highland.Ceasefire(m.Side))return;
        var type=Info(m.Model);
        var producer=type.Foot?InfantryQueue(m.Side):VehicleQueue(m.Side);
        if(producer==null || producer.Queue.Count>0)return;
        if(Train(type,m.Side,producer))m.BuildAt=-1;
    }
    private bool JoinHighlandColumn(Piece unit){
        if(!HighlandMission||unit.Side<=0||unit.T.Key=="miner")return false;
        var m=Highland.Orders.FirstOrDefault(o=>o.Unit==null&&!o.Cancelled&&o.Side==unit.Side&&
            o.Model==unit.T.Key&&o.BuildAt<0);
        if(m==null)return false;
        m.Unit=unit;
        Highland.Column.Add(unit,m);
        var camp=River.FieldCamp(unit.Side);
        // Ordinary pathfinding gets the unit out of the industrial yard.
        if(River.Offensive)
        {
            // Fan out on home ground before feeding the road. A vehicle need
            // never cross another camp to reach a common assembly square.
            var departure=m.Organized
                ? Ridge(camp.X*.79f+(m.RankInColumn%6-2.5f)*2.15f,71+(m.RankInColumn/6)*2.2f+(m.Wave%2)*7)
                : Ridge(camp.X*.78f+(m.Slot%4-1.5f)*1.85f,74+(m.Slot%3)*1.9f);
            if(!Move(unit,departure,false))Move(unit,Ridge(camp.X,camp.Y-9),false);
        }
        else Move(unit,Ridge(camp.X+(unit.T.Foot?-4:3),camp.Y-7),false);
        return true;
    }
    private static PointF Muster(int slot)=>Ridge((slot%6-2.5f)*3.45f,72+slot/6*3.1f);
    private static float SlideAngle(float start,float target,float amount){
        float d=(target-start+24)%16-8;
        return (start+Math.Clamp(d,-amount,amount)+16)%16;
    }
    internal bool HighlandLine(Piece a,Piece b)=>HighlandLineFrom(a,a.P,b);
    private bool HighlandLineFrom(Piece shooter,PointF from,Piece target) =>
        HighlandTrajectory(shooter,from,TargetPoint(from,target));

    internal static float HighlandShellLift(PointF from,PointF to) => .3f*Dist(from,to)/Tile;

    private bool HighlandTrajectory(Piece shooter,PointF from,PointF end)
    {
        if(shooter.T.Key=="grand")return true;
        const float clearance=.75f;
        float origin=River.SurfaceHeight(from)+clearance;
        float rise=River.SurfaceHeight(end)+clearance-origin;
        float arc=shooter.T.Key=="arty" ? HighlandShellLift(from,end) : 0;

        // Within a terrain triangle the ground is linear and the shot is
        // linear or concave. A minimum clearance occurs at a triangle edge.
        // Check every grid edge and the NW-SE diagonal, even on grazing shots.
        bool CrossingsClear(float start,float finish)
        {
            float span=finish-start;
            if(Math.Abs(span)<.0001f)return true;
            int first=(int)MathF.Floor(Math.Min(start,finish)/Tile)+1;
            for(float edge=first*Tile;edge<Math.Max(start,finish);edge+=Tile)
            {
                float t=(edge-start)/span;
                var p=new PointF(from.X+(end.X-from.X)*t,from.Y+(end.Y-from.Y)*t);
                if(River.SurfaceHeight(p)>=origin+rise*t+4*arc*t*(1-t))return false;
            }
            return true;
        }
        return CrossingsClear(from.X,end.X) && CrossingsClear(from.Y,end.Y) &&
            CrossingsClear(from.X-from.Y,end.X-end.Y);
    }
    private void HighlandGun(Piece gun,float dt){
        var h=Highland;int i=Array.IndexOf(h.Guns,gun);
        if(gun.Target is { } previous&&(!previous.Deployed||!HostileTo(gun,previous)||!CanShootAt(gun,previous)))gun.Target=null;
        gun.ScanIn-=dt;
        if(gun.Target==null&&gun.ScanIn<=0){
            gun.ScanIn=.36f;
            gun.Target=Units.Where(p=>p.Deployed&&p.Side>0&&!p.T.Building&&HostileTo(gun,p)&&CanShootAt(gun,p))
                .MinBy(p=>Dist(p.P,h.Tower.P));
            gun.Contact=ContactOrder.Automatic;
        }
        if(gun.Target==null)return;
        float face=Bearing(gun.P,gun.Target.P);
        if(VisualTime-gun.FiredAt>.64f)gun.TurretTurn=SlideAngle(gun.TurretTurn,face,dt*3.7f);
        if(gun.Cool>0||Math.Abs((face-gun.TurretTurn+24)%16-8)>.21f||h.Guns.Any(other=>VisualTime-other.FiredAt<1.35f))return;
        Fire(gun,gun.Target);
        h.FirstVolleys|=1<<i;
    }
    private Piece AssaultTarget(HighlandOperation.Member m,bool inside)
    {
        var unit=m.Unit;
        float range=CombatRange(unit);
        Piece best=null;
        float bestScore=float.NegativeInfinity;
        foreach(var p in Units)
        {
            if(p.Side!=0 || !p.Deployed || !UsefulTarget(unit,p))continue;
            float d=TargetDistance(unit,p);
            bool inRange=WithinRange(d,MinimumRange(unit),range);
            if(!inRange && (!inside || d>Tile*13 || d<MinimumRange(unit)))continue;
            if(!VisibleTo(unit.Side,p) || !HighlandLine(unit,p))continue;
            if(unit.T.Key==FactionVehicles.RocketCarrier&&!RocketSalvoClear(unit,TargetPoint(unit.P,p)))continue;
            // Crews sharing a firing lane converge on the same vulnerable
            // target. Screening vehicles cover batteries and go for the guns.
            int value=m.Support ? p.T.Key switch{
                "arty"=>11,"grand" or "post" or "bunker"=>10,"tank" or "at"=>8,"beacon"=>9,_=>4
            } : m.Flanking ? p.T.Key switch {
                "oilwell" or "power" or "factory"=>11,"barracks" or "arty" or "beacon"=>9,_=>5
            } : p.T.Key switch{
                "beacon"=>12,"arty" or "grand" or "post"=>10,"tank" or "at"=>8,_=>5
            };
            float score=value+(inRange?15:0)-p.Hp/p.T.Hp*3-d/(Tile*6);
            if(score>bestScore){bestScore=score;best=p;}
        }
        return best;
    }

    private bool HighlandControl(Piece unit,float dt){
        var h=Highland;
        if(unit.T.Key=="grand"){HighlandGun(unit,dt);return true;}
        if(unit.Side<=0)return false;
        if(h.Ceasefire(unit.Side))return true;
        if(!h.Column.TryGetValue(unit,out var m))return false;
        if(m.InCourt){
            if(unit.Target==null&&unit.Replan<=0){
                var block=m.Organized ? AssaultTarget(m,true) :
                    Units.Where(other=>other.Side==0&&other.Deployed&&Dist(other.P,unit.P)<=Tile*9&&HighlandLine(unit,other))
                    .MinBy(other=>Dist(unit.P,other.P));
                Attack(unit,block??h.Tower);
            }
            return false;
        }
        if(m.Returning)return true;
        var close=unit.Target;
        if(close==null||!close.Deployed||!HostileTo(unit,close)||!CanShootAt(unit,close)){
            unit.Target=null;
            unit.ScanIn-=dt;
            if(unit.ScanIn<=0&&Armed(unit)){
                unit.ScanIn=.48f;
                unit.Target=m.Organized ? AssaultTarget(m,false) : Live(0).FirstOrDefault(p=>CanShootAt(unit,p));
            }
        }
        if(unit.Target is {} seen){
            if(unit.T.Key=="tank" && m.Left && River.WidePass)
            {
                // Track with the turret independently of the vehicle's steering.
                var point=TargetPoint(unit.P,seen);
                if(AimWeapon(unit,point,dt) && unit.Cool<=0 && unit.BurstRemaining==0)Fire(unit,seen);
                if(Dist(unit.P,point)>Tile*2)MoveColumn(m,dt/MatchTempo.DefaultRate);
            }
            else if(unit.Cool<=0&&unit.BurstRemaining==0&&AimWeapon(unit,seen.P,dt))Fire(unit,seen);
            return true;
        }
        if(RepairVehicle(unit)&&unit.Cool<=0){
            var other=Units.FirstOrDefault(q=>q.Side>0&&q.Deployed&&!q.T.Foot&&!q.T.Building&&q.Hp<q.T.Hp&&Dist(q.P,unit.P)<Tile*4);
            if(other!=null){other.Hp=Math.Min(other.T.Hp,other.Hp+15);other.RepairAt=VisualTime;unit.Cool=2;}
        }
        MoveColumn(m,dt/MatchTempo.DefaultRate);
        return true;
    }
    private static bool Approach(Piece p,PointF end,float distance){
        float d=Dist(p.P,end);
        if(d<.01f)return true;
        float k=Math.Min(1,distance/d);
        p.Turn=Bearing(p.P,end);p.Dir=(int)Math.Round(p.Turn)%16;
        p.TurretTurn=p.Turn;
        p.P=new(p.P.X+(end.X-p.P.X)*k,p.P.Y+(end.Y-p.P.Y)*k);
        return k==1;
    }
    private static float Lane(Piece p) => p.T.Foot
        ? (p.T.SpeedRating<4 ? 2.11f : 1.31f) : (p.T.SpeedRating<7 ? -2.02f : p.T.SpeedRating>7 ? .41f : -.81f);
    private void MoveColumn(HighlandOperation.Member m,float seconds){
        var p=m.Unit;var h=Highland;
        float budget=ReferenceBalance.Speed(p)*seconds*MatchTempo.DefaultRate;
        if(!m.Left){
            if(m.Formed)return;
            if(p.Path.Count>0){
                TickUnitMovement(p,seconds*MatchTempo.DefaultRate);
                if(p.StalledFor<2.5f)return;
                p.Path.Clear();
            }
            if(River.Offensive){m.Formed=true;return;}
            if(m.Wave>h.Released)return;
            m.Formed=Approach(p,Muster(m.Slot),budget);
            return;
        }
        if(h.Seconds<m.ReleaseAt)return;
        if(m.Flanking)
        {
            if(Dist(p.P,h.Tower.P)<Tile*25 && GroundHeight(p.P)>=River.SummitLevel-.8f)
            {
                p.Path.Clear();
                m.InCourt=true;
                p.Replan=0;
                return;
            }
            if(p.Path.Count==0 && p.Replan<=0)
            {
                p.Replan=1.6f;
                if(!RouteToShoulder(m))
                {
                    // The summit has been built over. Let ordinary combat
                    // navigation engage the blockade instead of crossing it.
                    m.InCourt=true;
                    p.Replan=0;
                    return;
                }
            }
            TickUnitMovement(p,seconds*MatchTempo.DefaultRate,
                m.Organized && p.T.Key=="ifv" && Dist(p.P,h.Tower.P)>Tile*35 ? .72f : 1);
            return;
        }
        if (River.WidePass)
        {
            ClimbPass(m, budget);
            return;
        }
        float lane=Lane(p);
        var road=River.HillRoad;
        if(m.Moved<0){
            if(Approach(p,road.Sample(0,lane),budget))m.Moved=0;
            return;
        }
        // Measure distance in cells on the road, and cap the actual displacement
        // on the outside of bends by the unit's ordinary movement budget.
        float step=budget/Tile;
        foreach(var ahead in h.Orders){
            if(!ahead.Left||ahead.Returning||ahead.InCourt||ahead.Moved<=m.Moved||
                ahead.Unit?.Alive!=true||Lane(ahead.Unit)!=lane)continue;
            step=Math.Min(step,Math.Max(0,ahead.Moved-m.Moved-(p.T.Foot?1.25f:2.5f)));
        }
        if(step<=0)return;
        float s=m.Moved+step;
        var gate=ColumnGate(m);
        var next=s<road.Length?road.Sample(s,lane):gate.Sample(s-road.Length,lane*.41f);
        if(Units.Any(o=>o.Side==0&&o.Deployed&&!o.T.Building&&Dist(o.P,next)<Tile*.91f)){
            if(m.Moved>=road.Length){m.InCourt=true;p.Replan=0;p.Target=null;}
            return;
        }
        float distance=Dist(p.P,next);
        if(Approach(p,next,budget))m.Moved=s;
        else if(distance<budget*1.8f)m.Moved+=step*budget/distance;
        if(m.Moved>=road.Length+gate.Length-3.4f){
            m.InCourt=true;p.Replan=0;p.Target=null;
        }
    }

    // Keep the first column on the road. Later flank sections stay together.
    private static bool TakeShoulder(HighlandOperation.Member m)
    {
        if(m.Organized)return Assignment(m.Wave,m.Side)==Assault.Flank;
        if(m.Wave==0)return false;
        int group=m.Slot%11 < HighlandOperation.CampSizes[m.Wave]/2 ? 0 : 1;
        return (m.Wave*2+group)%5+1==m.Side;
    }
    private bool RouteToShoulder(HighlandOperation.Member m)
    {
        // Only choose the objective. The player's pathfinder decides where
        // this particular chassis can cross the north and east slopes.
        for(int i=0;i<4;i++)
        {
            int lane=(m.Slot+i)%4;
            var goal=Ridge(15+lane,-15+lane*2);
            if(Move(m.Unit,goal,false))return true;
        }
        return false;
    }
    private static int PassFile(HighlandOperation.Member m) => m.Organized ?
        (m.Side*3+m.Wave*5+m.RankInColumn%4*2+m.RankInColumn/4)%8 : (m.Slot*3+m.Wave*5)%8;

    // Use the same lateral offsets going up and coming down. Otherwise everyone
    // converges on the same line as soon as the ceasefire begins.
    private PointF PassPoint(HighlandOperation.Member m,float d)
    {
        int file=PassFile(m);
        var road=River.HillRoad;
        return d<road.Length ? road.Sample(d,(file-3.5f)*1.73f) :
            ColumnGate(m).Sample(d-road.Length,((file%4)-1.5f)*1.6f);
    }

    // Rebuilt before moving any vehicle so update order cannot bias the escorts.
    private (float Sum,int Count)[] passBatteries;
    private void MeasurePassBatteries()
    {
        if(!Highland.Organized)return;
        passBatteries??=new (float,int)[HighlandOperation.AssaultAt.Length];
        Array.Clear(passBatteries);
        foreach(var m in Highland.Orders)
        {
            if(!m.Left || !m.Support || m.Moved<0 || m.InCourt || m.Cancelled || !m.Unit.Deployed)continue;
            ref var group=ref passBatteries[m.Wave];
            group.Sum+=PassProgress(m,Dist(m.Unit.P,PassPoint(m,m.Moved+PassStep)));
            group.Count++;
        }
    }
    private const float PassStep=3, PassArrival=.9f;
    // Saved mileage identifies the last waypoint. Measure the rest of the
    // distance continuously instead of stopping until the next waypoint is due.
    private static float PassProgress(HighlandOperation.Member m,float range) =>
        m.Moved+PassStep+PassArrival-range/Tile;
    private float ColumnSpeed(HighlandOperation.Member m,float range)
    {
        float full=ReferenceBalance.Speed(m.Unit);
        if(!m.Organized || m.Wave==0 || m.Moved<0 || m.Moved>=River.HillRoad.Length-22 ||
            m.Unit.Target!=null)return full;
        const float cruise=1.24f;
        float clock=Highland.Seconds-HighlandOperation.AssaultAt[m.Wave];
        float row=m.Support ? 8+m.RankInColumn%3*2 : m.RankInColumn/4*2.5f;
        float desired=(clock-18)*cruise-row;
        var group=passBatteries[m.Wave];
        if(!m.Support && group.Count>0)desired=Math.Min(desired,group.Sum/group.Count+11);
        float error=desired-PassProgress(m,range);
        // Lagging vehicles can catch up at their own top speed. Never force
        // a stop when the formation gets ahead or a battery is stuck behind it.
        float pace=Math.Max(.6f,cruise+.14f*error);
        return Math.Min(full,pace*Tile/MatchTempo.DefaultRate);
    }

    // A file is a preferred offset only. Local steering lets each driver take
    // either shoulder past a halt.
    private void ClimbPass(HighlandOperation.Member m,float budget)
    {
        var p=m.Unit;
        var road=River.HillRoad;
        int file=PassFile(m);
        float end=road.Length+ColumnGate(m).Length-7;
        float d=Math.Min(end, m.Moved<0 ? 0 : m.Moved+PassStep);
        PointF aim=PassPoint(m,d);
        if(p.Path.Count!=0)
        {
            TickUnitMovement(p,budget/ReferenceBalance.Speed(p));
            if(p.StalledFor>2){p.Path.Clear();p.StalledFor=0;}
            return;
        }
        float range=Dist(p.P,aim);
        if(range<Tile*PassArrival)
        {
            m.Moved=d;
            if(d>=end){m.InCourt=true;p.Replan=0;p.Target=null;return;}
            d=Math.Min(end,d+PassStep);
            aim=PassPoint(m,d);
            range=Dist(p.P,aim);
            if(range<.001f)return;
        }
        float dt=budget/ReferenceBalance.Speed(p);
        budget=Math.Min(range,ColumnSpeed(m,range)*dt);
        float dx=(aim.X-p.P.X)/range,dy=(aim.Y-p.P.Y)/range;
        float turn=file%2==0 ? 1 : -1;
        var blocks=Grid(Clearance(p)).Barriers;
        for(int j=0;j<9;j++)
        {
            float angle=j==0?0:turn*((j+1)/2)*.39f;
            float ca=MathF.Cos(angle),sa=MathF.Sin(angle);
            var q=new PointF(p.P.X+budget*(dx*ca-dy*sa),p.P.Y+budget*(dx*sa+dy*ca));
            turn=-turn;
            if(!TerrainOpen(q,Clearance(p)) || Math.Abs(GroundHeight(q)-GroundHeight(p.P))>MaxGroundStep ||
                !ClearOfBarriers(p.P,q,blocks))continue;
            if(PassOccupied(p,q))continue;
            p.Turn=Bearing(p.P,q);p.Dir=(int)Math.Round(p.Turn)%16;
            if(p.Target==null)p.TurretTurn=p.Turn;
            p.P=q;p.TrafficBlocked=0;
            return;
        }
        p.TrafficBlocked+=dt;
        if(p.TrafficBlocked<1.2f)return;
        p.TrafficBlocked=0;
        // Use the same swept routing as the player's vehicles around a
        // building or a hard edge. Never move to a waypoint by teleporting.
        if(d>road.Length && RidgeUV(p.P).Y<26){m.InCourt=true;p.Replan=0;p.Target=null;return;}
        if(!Route(p,aim) && d<road.Length)Route(p,road.Sample(d));
    }
    private bool PassOccupied(Piece mover,PointF next)
    {
        float x=next.X,y=next.Y;
        foreach(var other in Units)
        {
            if(Math.Abs(other.P.X-x)>Tile || Math.Abs(other.P.Y-y)>Tile ||
                mover==other || other.T.Building || !other.Deployed)continue;
            float gap=mover.T.TrafficRadius+other.T.TrafficRadius;
            float sq=(other.P.X-x)*(other.P.X-x)+(other.P.Y-y)*(other.P.Y-y);
            if(sq<gap*gap && sq<DistSquared(mover.P,other.P))return true;
        }
        return false;
        static float DistSquared(PointF a,PointF b)=>(a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y);
    }

    private void StandDown(int side){
        var h=Highland;if(h.Ceasefire(side))return;
        h.Silenced|=1<<side;
        foreach(var p in Units){
            if(p.Target?.Side==side||p.Side==side){p.Target=null;p.BurstTarget=null;p.BurstRemaining=0;p.Contact=ContactOrder.None;}
            if(p.Side==side){p.Path.Clear();p.Queue.Clear();p.FirePoint=null;p.Work=0;}
        }
        foreach(var m in h.Orders)
            if(m.Side==side)m.Cancelled=true;
    }
    private RiverbendMap.Grade ColumnGate(HighlandOperation.Member m) =>
        (River.WidePass ? PassFile(m)>=4 : m.Slot%2==0) ? River.EastGate : River.WestGate;
    private void BeginReturn(HighlandOperation.Member m){
        m.Returning=true;
        if(m.Flanking)
        {
            var camp=River.FieldCamp(m.Side);
            m.Unit.Goal=Ridge(camp.X-7+2.25f*(m.Wave%6),camp.Y-9-m.Slot%3*1.55f);
            m.Unit.Replan=0;
            return;
        }
        if(!m.Left)m.Moved=-1;
        if(!m.InCourt)return;
        var gate=ColumnGate(m);
        m.Moved=River.HillRoad.Length+gate.Length;
        Move(m.Unit,gate.Sample(gate.Length-2),false);
    }
    internal void ReturnColumns(float seconds){
        foreach(var m in Highland.Orders){
            if(m.Home||m.Unit?.Deployed!=true)continue;
            if(!m.Returning){
                if(!Highland.Withdrawing(m.Side))continue;
                BeginReturn(m);
            }
            if(seconds<=0)continue;
            var p=m.Unit;var old=p.P;
            float budget=ReferenceBalance.Speed(p)*seconds*MatchTempo.DefaultRate;
            if(m.Flanking)
            {
                // There is no road mileage to rewind. Walk back by a legal
                // route too, including if the ceasefire came during the climb.
                if(Dist(p.P,p.Goal)<Tile*2){m.Home=true;p.Path.Clear();continue;}
                if(p.Path.Count==0 && p.Replan<=0)
                {
                    p.Replan=2;
                    if(!Route(p,p.Goal))ApproachPoint(p,p.Goal);
                }
                TickUnitMovement(p,seconds*MatchTempo.DefaultRate);
            }
            else if(m.InCourt&&p.Path.Count>0)TickUnitMovement(p,seconds*MatchTempo.DefaultRate);
            else if(m.Moved>0){
                var gate=ColumnGate(m);
                float s=Math.Max(0,m.Moved-budget/Tile);
                var dest=River.WidePass ? PassPoint(m,s) :
                    s>River.HillRoad.Length?gate.Sample(s-River.HillRoad.Length,1.25f):River.HillRoad.Sample(s,1.79f);
                if(Approach(p,dest,budget))m.Moved=s;
            }else{
                var q=River.FieldCamp(m.Side);
                var home=Highland.Works[m.Side].Alive||m.Organized?Ridge(q.X-7+2.25f*(m.Wave%6),q.Y-8-m.Slot%3*1.55f):Muster(m.Slot);
                m.Home=Approach(p,home,budget);
            }
            if(Dist(p.P,old)>.001f){p.Travel+=Dist(old,p.P);p.MovedAt=VisualTime;}
            if(p.Passenger!=null)p.Passenger.P=p.P;
        }
    }
    // Combat defeat and the later radio ceasefires are different outcomes.
    // Surrender flags are already part of the campaign checkpoint.
    internal bool HighlandBreakthrough => HighlandMission &&
        HasSurrendered(1) && HasSurrendered(2) && HasSurrendered(3) &&
        HasSurrendered(4) && HasSurrendered(5);
    private void CheckHighlandCamps(){
        for(int side=1;side<=5;side++){
            if(HasSurrendered(side)||Highland.Ceasefire(side)||CanStillResist(side))continue;
            // A convoy already on the pass counts even after its factory falls.
            // Unarmed support buildings and ore trucks cannot resume the attack.
            Surrender(side);
            StandDown(side);
        }
    }
    private void MusterNext(){
        var h=Highland;
        if(River.Offensive)
        {
            if(!h.Organized && h.Seconds>=HighlandOperation.PublicChannel)return;
            var launches=h.Organized ? HighlandOperation.AssaultAt : HighlandOperation.StartsAt;
            while(h.Released<launches.Length && h.Seconds>=launches[h.Released])
                h.Released++;
            for(int side=1;side<=5;side++)
                if(!HasSurrendered(side))DevelopCamp(side);
            int pending=0;
            foreach(var m in h.Orders)
            {
                if(m.Cancelled||m.Left||m.Wave>h.Released+(h.Organized?1:0)||h.Ceasefire(m.Side))continue;
                if(m.Unit==null)
                {
                    if(m.BuildAt<0 || h.Seconds<m.BuildAt)continue;
                    int line=1<<(m.Side*2+(Info(m.Model).Foot?1:0));
                    if((pending&line)==0){
                        RequestColumnUnit(m);
                        if(m.BuildAt<0 || m.Model!="sniper")pending|=line;
                    }
                    continue;
                }
                if(!m.Unit.Deployed||h.Seconds<m.ReleaseAt)continue;
                // Dispatch independently, including late builds. Neither a
                // destroyed factory nor a slow ally can hold another line.
                m.Left=true;
                m.Moved=TakeShoulder(m) && RouteToShoulder(m) ? HighlandOperation.Member.SideRoute : -1;
                m.ReleaseAt=h.Seconds;
            }
            return;
        }
        if(h.Seconds>=HighlandOperation.PublicChannel||h.Released>=HighlandOperation.Sizes.Length)return;
        for(int side=1;side<=5;side++)DevelopCamp(side);
        foreach(var m in h.Orders)
            if(m.Unit==null&&!m.Cancelled&&m.Wave<=h.Released+2)RequestColumnUnit(m);
        float late=h.Seconds-HighlandOperation.StartsAt[h.Released];
        if(late<0)return;
        var expected=h.Orders.Where(m=>m.Wave==h.Released&&!m.Cancelled&&m.Unit?.Alive!=false).ToArray();
        var formed=expected.Where(m=>m.Formed).ToArray();
        if(formed.Length!=expected.Length&&late<20 &&
            (formed.Length<expected.Length*.80f || formed.Select(o=>o.Side).Distinct().Count()<5))return;
        if(formed.Length>0&&formed.All(m=>m.Side==formed[0].Side)&&expected.Any(m=>m.Side!=formed[0].Side))formed=[];
        int rank=0;
        foreach(var member in formed){
            member.Left=true;member.Moved=-1;member.ReleaseAt=h.Seconds+(River.WidePass ? rank/8*1.4f : rank*.56f);
            rank++;
        }
        h.Released++;
        foreach(var m in expected.Where(o=>!o.Left)){
            if(h.Released>=HighlandOperation.Sizes.Length){m.Cancelled=true;continue;}
            m.Wave=h.Released;m.Slot=HighlandOperation.Sizes.ElementAtOrDefault(h.Released)+rank++;
            m.Formed=false;
        }
    }
    private void TickHighland(float dt){
        var h=Highland;
        int before=h.Frames;
        h.Frames+=(int)Math.Round(dt*60/MatchTempo.DefaultRate);
        const int interval=(int)(60*BasinOperation.OilPayoutSeconds/MatchTempo.DefaultRate);
        if(h.Frames/interval>before/interval)
            foreach(var well in Units)
                if(well.Deployed&&well.T.IsOilDerrick&&well.Side>=0){
                    Funds[well.Side]+=BasinOperation.OilPayout;
                    well.LastReceipt=BasinOperation.OilPayout;
                    well.ReceiptAt=Time;
                }
        if(!h.Tower.Alive||!Units.Any(p=>p.Side==0&&p.Alive&&!p.T.HighlandFixed&&p.T.CountsForElimination)){Lost=true;return;}
        if(h.Frames%15==0 || h.Frames==HighlandOperation.StrikeAt*60-1)
        {
            CheckHighlandCamps();
            if(HighlandBreakthrough){Won=true;return;}
        }
        for(int side=1;side<HighlandOperation.StandDownTimes.Length;side++)
            if(h.Seconds>=HighlandOperation.StandDownTimes[side].Listen)StandDown(side);
        if(h.Seconds>=HighlandOperation.StrikeAt)h.ResolveStrike(this);
        if(h.Seconds>=HighlandOperation.Duration){ReturnColumns(0);Won=true;return;}
        ReturnColumns(dt/MatchTempo.DefaultRate);
        if(h.Seconds>=h.NextCheck){h.NextCheck=h.Seconds+.25f;MusterNext();}
    }
    internal void JumpHighland(int seconds){
        if(!HighlandMission||Won||Lost)return;
        Highland.Frames=Math.Max(seconds*60,Highland.Frames);
        TickMissionObjectives(0);
    }
}
