using Greyhaven;
using System;
using System.Drawing;
using System.Linq;
using static Greyhaven.RiverbendMap;

internal sealed partial class HighlandSequence : ChapterSequence
{
    private enum Phase { Arrival, Battle, Departure, Result, Strike }
    private readonly Campaign world;
    private Phase phase;
    private float elapsed;
    private PointF cameraFrom, bend;
    private Piece[] convoy = new Piece[10];
    private RiverbendMap Map => world.River;
    private HighlandOperation State => world.Highland;
    internal float Elapsed => elapsed;
    internal override bool Opening => phase == Phase.Arrival;
    internal const float ArrivalEnd = 80, YardAt = 106, BridgeAt = 119, HarborAt = 130,
        FadeOut = 144, ThanksAt = 148, ClosingEnd = 162, StrikeDuration = 24, ImpactAt = 15,
        // Stay with the launcher until the projectile has cleared the frame.
        StrikeCut = ImpactAt - BasinHeavySupport.FlightSeconds + .6f;
    internal bool Striking => phase == Phase.Strike;
    internal bool Credits => Departing && elapsed >= ThanksAt;
    // The two oblique lanes straddle the watch house. Each cab can reverse
    // along its arrival path without crossing any of the discharged freight.
    internal const float DockAt=10, ReverseAt=36.95f, NightAt=42, DawnAt=54;
    internal const float LiftDuration=6.75f;
    internal static float LiftTime(int i) => 15.6f+i%2*.52f+i/2*1.91f;
    internal static float UnloadAt(int i) => LiftTime(i)+.644f*LiftDuration;
    internal static int LoadType(int i) => i switch { 1 or 4=>3, 3 or 6=>4, _=>2 };
    internal static float ParkV(int i) => 12.78f+i/2*3.66f;
    internal static int Lane(int i) => i%2==0 ? 1 : -1;
    internal static float LaneOffset(float v) => 9.41f-(v-12.78f)*.41421356f;
    internal static PointF ParkPoint(int i) => Ridge(Lane(i)*LaneOffset(ParkV(i)),ParkV(i));
    internal int FreightIndex(Piece p) => Opening && elapsed<NightAt ? Array.IndexOf(convoy,p,0,8) : -1;

    // Version 4 saves used the two-loop road and an 18-minute defense.
    // Keep every vehicle on that road and every running cinematic at its frame.
    // The opening radio exchange and the first wave still start at the old times.
    internal void RestoreShortClock()
    {
        var h = State;
        float old = h.Seconds;
        if (old <= 93) return;
        // Stretch the silence after the first exchange; from B07 on the clock doubles.
        int extra = old < 180 ? (int)MathF.Round(180*60*(old-93)/87) : h.Frames;
        h.Frames += extra;
        h.NextCheck += extra / 60f;
        noticeUntil += extra / 60f;
        foreach (var m in h.Orders)
        {
            if (m.ReleaseAt > old) m.ReleaseAt += extra / 60f;
            if (m.BuildAt > old) m.BuildAt *= 2;
        }
    }

    internal bool BeginStrike(PointF from, float zoom)
    {
        if (phase != Phase.Battle || State.StrikeResolved || world.Won || world.Lost ||
            State.Frames != HighlandOperation.StrikeAt * 60 - 1) return false;
        State.SelectStrikeSite();
        if (State.StrikeSite < 0) return false;
        cameraFrom = from;
        bend = new(zoom,0);
        elapsed = 0;
        phase = Phase.Strike;
        return true;
    }
    internal PointF ReturnPosition => cameraFrom;
    internal float ReturnZoom => bend.X;
    internal static PointF LauncherSite => BasinHeavySupport.HighlandSite;
    internal PointF StrikeTarget => State.Guns[State.StrikeSite].P;
    internal override bool CanTakeCommand => Opening && elapsed >= ArrivalEnd;
    internal override bool Departing => phase == Phase.Departure;
    internal override bool Complete => phase == Phase.Result;
    internal override Piece CommandVehicle => State.Tower;
    internal override float Fog => Opening ? Smooth((elapsed-74)/6) :
        Striking ? Smooth((elapsed-21)/3) : 0;
    internal override PointF OpeningPanTarget => Map.RidgeSeam;

    internal HighlandSequence(Campaign campaign)
    {
        world = campaign;
        for (int i = 0; i < convoy.Length; ++i)
        {
            var start = Vehicle(i, 0);
            convoy[i] = i < 8 ? world.CreateShimenConvoyTruck(start)
                : world.Spawn(i == 8 ? "tank" : "mcv", 0, start.X, start.Y);
        }
        MoveConvoy();
    }

    // Grades are derived from terrain, so they need no extra save fields.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<RiverbendMap,Grade[]> BayRoutes=new();
    private static Grade[] MakeBayRoutes(RiverbendMap map)
    {
        Grade LanePath(int side)
        {
            var road=map.HillRoad;
            int sign=Lane(side);
            PointF Exit(float distance) => road.Sample(road.Length-distance,sign*1.75f);
            // Work backwards from the two parking aisles, joining the road
            // tangentially before the fork. Sample each lane by arc length.
            var a=Ridge(sign*LaneOffset(24),24);
            var b=Ridge(sign*LaneOffset(29.5f),29.5f);
            var d=Exit(14);
            var e=Exit(14.45f);
            var c=new PointF(d.X+(d.X-e.X)*14,d.Y+(d.Y-e.Y)*14);
            var points=new System.Collections.Generic.List<PointF>{ParkPoint(side)};
            for(int i=0;i<=72;i++)
            {
                float u=i/72f,v=1-u;
                float Coord(float p,float q,float r,float s) => v*v*v*p+3*v*v*u*q+3*v*u*u*r+u*u*u*s;
                points.Add(new PointF(Coord(a.X,b.X,c.X,d.X),Coord(a.Y,b.Y,c.Y,d.Y)));
            }
            for(int i=1;i<=96;i++)points.Add(Exit(14+i*.25f));
            return new Grade(points);
        }
        return [LanePath(0),LanePath(1)];
    }
    private Grade BayRoute(int i) => BayRoutes.GetValue(Map,MakeBayRoutes)[i%2];

    // First follow the same eight loaded trucks past the Shimen crossing.
    // The two lead vehicles clear the summit fork before the trucks pull in.
    private PointF Vehicle(int i, float t)
    {
        if (t<DockAt)
        {
            float distance=FreightTravel(ShimenSequence.DispatchEnd,Math.Min(i,7))/Campaign.Tile;
            if(i>=8)distance=FreightTravel(ShimenSequence.DispatchEnd,0)/Campaign.Tile+(10-i)*4;
            return Map.HillApproach.Sample(distance+5.55f*t);
        }
        if (i>=8)
        {
            var gate = i==8 ? Map.EastGate : Map.WestGate;
            float d=(t-DockAt)*5.5f+8.5f;
            var goal=i==8 ? Ridge(6,10) : world.Units.First(p=>p.Side==0 && p.T.Key=="hq").P;
            return d<gate.Length ? gate.Sample(d) : Glide(gate.Sample(gate.Length),goal,(d-gate.Length)/15);
        }
        // Each pair brakes on a separate marked row. Trucks back out rear
        // first. They retain their heading in reverse, including in the bend.
        int row=i/2, side=i%2;
        float stop=14.75f+side*.29f+row*.38f;
        float brake=Math.Max(0,stop-t);
        float reverse=Math.Max(0,t-ReverseAt-(3-row)*.58f-side*.18f);
        float parked=Campaign.Dist(ParkPoint(i),ParkPoint(side))/Campaign.Tile;
        float distanceToBay=4.25f*(brake<1 ? .5f*brake*brake : brake-.5f)
            +2.21f*(reverse<1 ? .5f*reverse*reverse : reverse-.5f);
        return BayRoute(i).Sample(parked+distanceToBay);
    }

    internal float AssemblyProgress(int site)
    {
        float start=NightAt+(site switch { 2=>.55f, 1=>2.3f, _=>3.9f });
        return Math.Clamp((elapsed-start)/6,0,1);
    }
    internal float LiftHeight(int site) => 1.6f*(1-Smooth((AssemblyProgress(site)-.07f)/.78f));

    private void MoveConvoy()
    {
        for (int i = 0; i < convoy.Length; ++i)
        {
            var p=convoy[i];
            var point=Vehicle(i,elapsed);
            if(elapsed<DockAt)
            {
                float at=FreightTravel(ShimenSequence.DispatchEnd,i<8?i:0)/Campaign.Tile+5.55f*elapsed+(i>=8?(10-i)*4:0);
                p.Turn=Campaign.Bearing(Map.HillApproach.Sample(at-.55f),Map.HillApproach.Sample(at+.55f));
            }
            else
            {
                // Wheelbase tangent keeps the cab facing uphill while reversing.
                bool backing=i<8 && elapsed>=ReverseAt;
                var next=Vehicle(i,elapsed+.114f);
                var prev=Vehicle(i,Math.Max(DockAt,elapsed-.114f));
                if(Campaign.Dist(prev,next)>.01f)
                    p.Turn=backing ? Campaign.Bearing(next,prev) : Campaign.Bearing(prev,next);
                else if(i<8)p.Turn=10-Lane(i);
            }
            p.TurretTurn=p.Turn;
            p.Dir=(int)Math.Round(p.Turn)%16;
            if(i<8)p.Cargo=elapsed < UnloadAt(i) ? ReferenceBalance.MinerStorage : 0;
            world.PlaceShimenConvoyTruck(p,point);
        }
    }
    internal bool Hidden(Piece p)
    {
        if(!Opening)return false;
        int i=Array.IndexOf(convoy,p);
        if(i>=0)return i>=8 ? elapsed<DockAt || elapsed>=16.65f : elapsed>=NightAt;
        if(p.Side>0)return elapsed<60;
        if(p.Side<0 || p.T.Key is "beacon" or "grand")return false;
        if(p.T.Key=="hq" || (p.T.Key=="tank" && RidgeUV(p.P).X>0))return elapsed<16.65f;
        if(p.T.IsOilDerrick)return elapsed<DawnAt;
        if(p.T.Key=="engineer")return elapsed<DawnAt;
        return elapsed<NightAt;
    }
    internal override bool TakeCommand()
    {
        if (!CanTakeCommand) return false;
        foreach (var p in convoy) world.Units.Remove(p);
        convoy = [];
        phase = Phase.Battle;
        elapsed = 0;
        world.Radio = MissionBriefing.Highland.Title;
        return true;
    }
    internal override bool BeginDeparture(PointF from)
    {
        if (phase != Phase.Battle || !world.Won || !world.OutcomeReady) return false;
        cameraFrom = from;
        bend = State.Orders.Where(m => m.Unit?.Deployed == true && m.Left && !m.Home)
            .OrderByDescending(m => m.Moved).FirstOrDefault()?.Unit.P ?? Map.HillRoad.Sample(Map.HillRoad.Length-26);
        elapsed = world.HighlandBreakthrough ? BreakthroughCalls[0].From - .5f : 0;
        phase = Phase.Departure;
        return true;
    }
    internal override void Tick(float step)
    {
        world.TickVisuals(step);
        if (CanTakeCommand || Complete) return;
        elapsed += step / MatchTempo.DefaultRate;
        if (Opening)
        {
            if (elapsed < NightAt) MoveConvoy();
            var baseUnit = world.Units.First(p => p.Side == 0 && p.T.Key == "hq");
            baseUnit.Ready = Math.Clamp((elapsed-16.65f)/4.2f, 0, 1);
            baseUnit.BaseTransition = baseUnit.Ready < 1;
        }
        if (Striking)
        {
            if (elapsed >= ImpactAt) State.ResolveStrike(world);
            if (Current?.Status is { } status) world.Radio = status;
            if (elapsed >= StrikeDuration)
            {
                elapsed = 0;
                phase = Phase.Battle;
            }
        }
        if (Departing)
        {
            world.ReturnColumns(step / MatchTempo.DefaultRate);
            if (elapsed >= ClosingEnd) phase = Phase.Result;
        }
    }

    private static float Smooth(float t)
    {
        float f = Math.Clamp(t, 0, 1);
        return f*f*(3-2*f);
    }
    private static PointF Glide(PointF a, PointF b, float t)
    {
        float f = Smooth(t);
        return new(a.X+(b.X-a.X)*f, a.Y+(b.Y-a.Y)*f);
    }
    internal float Shade
    {
        get
        {
            float Fade(float at, float span) => 1 - Smooth(Math.Abs(elapsed-at)/span);
            if (Opening) return Math.Max(Math.Max(Fade(DockAt,.85f),Fade(NightAt,1)),Math.Max(Fade(DawnAt,.8f),Math.Max(Fade(60,.82f),Fade(0,.55f))));
            if (Striking) return Math.Max(Fade(0,.6f),Fade(StrikeCut,.38f));
            if (!Departing) return 0;
            if (elapsed>=FadeOut) return Smooth((elapsed-FadeOut)/(ThanksAt-FadeOut));
            return Math.Max(Math.Max(Fade(20,.8f),Fade(YardAt,1.15f)),Math.Max(Fade(BridgeAt,.88f),Fade(HarborAt,1)));
        }
    }
    internal float CameraZoom
    {
        get
        {
            float t=elapsed;
            float Zoom(float a,float b,float t0,float duration)=>a+(b-a)*Smooth((t-t0)/duration);
            if (Opening) return t switch {
                <10 => Zoom(ShimenSequence.ApproachZoom,1.37f,0,10),
                <15 => Zoom(1.07f,1.69f,10,5),
                <20 => Zoom(1.69f,2.69f,15,5),
                <29 => Zoom(2.69f,1.53f,20,9),
                <36 => Zoom(1.53f,2.16f,29,7),
                <NightAt => Zoom(2.16f,1.01f,36,6),
                <48 => Zoom(1.88f,2.18f,NightAt,6),
                <DawnAt => Zoom(2.18f,.61f,48,6),
                <60 => Zoom(.61f,.69f,DawnAt,6),
                <69 => Zoom(.69f,.34f,60,9),
                _ => Zoom(.34f,.74f,73,6)
            };
            if (Striking) return t<StrikeCut ? Zoom(1.42f,2.64f,0,9) :
                Zoom(1.52f,.95f,13,6)+(ReturnZoom-.95f)*Smooth((t-20)/4);
            return t switch {
                <0 => Zoom(.49f,.78f,-22,20),
                <20 => Zoom(.78f,1.18f,0,19),
                <52 => Zoom(.84f,1.26f,20,32),
                <69 => Zoom(1.26f,.31f,52,17),
                <81 => Zoom(.31f,.78f,69,12),
                <YardAt => Zoom(.78f,.5f,81,23),
                <BridgeAt => Zoom(1.65f,1.15f,YardAt,12.5f),
                <HarborAt => Zoom(1.56f,1.09f,BridgeAt,11),
                _ => Zoom(1.18f,1.6f,HarborAt,16)
            };
        }
    }
    internal override PointF Camera()
    {
        float t=elapsed;
        PointF Above(PointF p,float height) => BattlefieldView.ElevatedCenter(p,height);
        PointF Peak(float u,float v) => Above(Ridge(u,v),Map.SummitLevel);
        if (Opening)
        {
            if(t<DockAt)return ShimenSequence.ApproachCenter(Map,ShimenSequence.DispatchEnd+t);
            if(t<15)return Glide(Peak(0,26),Peak(-2,15.8f),(t-10)/5);
            if(t<20)return Glide(Peak(-2,15.8f),Peak(-6.15f,13.7f),(t-15)/5);
            if(t<29)return Glide(Peak(-6.15f,13.7f),Peak(0,17.5f),(t-20)/9);
            if(t<36)return Glide(Peak(0,17.5f),Peak(0,15),(t-29)/7);
            if(t<NightAt)return Glide(Peak(0,15),Peak(0,28),(t-36)/6);
            if(t<48)return Glide(Peak(-11.4f,10.3f),Peak(-11.4f,11.7f),(t-NightAt)/6);
            if(t<DawnAt)return Glide(Peak(-11.4f,11.7f),Peak(0,-3),(t-48)/6);
            if(t<60)return Glide(Peak(0,-3),Peak(2,-1),(t-DawnAt)/6);
            if(t<69)return Glide(Peak(2,-1),Ridge(0,79),(t-60)/9);
            return Glide(Ridge(0,79),Peak(0,-1),(t-73)/6);
        }
        if (Striking)
        {
            if (t<StrikeCut) return Glide(Ridge(15,78),LauncherSite,t/6);
            var target=Above(StrikeTarget,Map.SummitLevel+2);
            return Glide(target,cameraFrom,(t-20)/4);
        }
        if(t<0)
        {
            float start = BreakthroughCalls[0].From - .5f;
            float progress = (t-start)/-start;
            var camps = Glide(Ridge(-53,89),Ridge(54,93),(progress-.08f)/.55f);
            return Glide(Glide(cameraFrom,camps,progress/.1f),Peak(0,-3),(progress-.56f)/.36f);
        }
        if(t<20)return world.HighlandBreakthrough ? Glide(Peak(0,-3),Peak(8,7),t/18)
            : Glide(cameraFrom,Above(bend,world.GroundHeight(bend)),t/18);
        if(t<52)return Glide(Peak(8,7),Peak(0,-3),(t-20)/32);
        // Follow the road out of the courtyard. Pull back before crossing the
        // cliff so the bend, the foot of the pass and the camps share the shot.
        if(t<64)return Glide(Peak(0,-3),Peak(5,25),(t-52)/12);
        if(t<76)return Glide(Peak(5,25),Ridge(-26,79),(t-64)/12);
        if(t<92)return Glide(Ridge(-26,79),Ridge(33,89),(t-76)/16);
        return Glide(Ridge(33,89),Ridge(86,99),(t-92)/14);
    }
}
