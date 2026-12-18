using System;
using System.Drawing;
using System.Linq;

namespace Greyhaven;

internal sealed class BasinHeavySupport
{
    internal enum Phase { Waiting, Arriving, Ready, Ignition, InFlight, Spent }
    internal const float InnerRadius = 5 * Campaign.Tile, OuterRadius = 8 * Campaign.Tile;
    internal const float DrivingSeconds = 4.0f, ArrivalSeconds = 7.0f, IgnitionSeconds = 2.3f, FlightSeconds = 2.4f;
    private static readonly PointF Entrance = RiverbendMap.PortPoint(-8, 116);
    internal static readonly Rectangle ParkingLot = new(10, 117, 6, 3);
    internal static readonly PointF Parking = RiverbendMap.PortPoint(13, 118);
    internal static readonly RectangleF ParkingFootprint = new(ParkingLot.X * Campaign.Tile, ParkingLot.Y * Campaign.Tile,
        ParkingLot.Width * Campaign.Tile, ParkingLot.Height * Campaign.Tile);
    private readonly Campaign world;

    internal Phase Stage { get; private set; }
    internal float Seconds { get; private set; }
    internal PointF Target { get; private set; }
    internal PointF ReturnCamera { get; private set; }
    internal float ReturnZoom { get; private set; }
    internal int HitFactions { get; private set; }
    internal bool Cinematic => Stage is Phase.Arriving or Phase.Ignition;
    internal bool Driving => Stage == Phase.Arriving && Seconds < DrivingSeconds;
    internal bool Visible => Stage != Phase.Waiting;
    internal bool ShowingImpact => Stage == Phase.Spent && Seconds < 1.85f;
    // Render the same vehicle and its animation in the final chapter without
    // exposing the player's targeting commands or writing to the Basin report.
    internal static PointF HighlandSite => RiverbendMap.Ridge(21,76);
    internal bool HighlandShot => world.HighlandMission;
    internal void PoseHighlandShot(PointF target, float relativeTime)
    {
        Target = target;
        if (relativeTime >= 0) { Stage = Phase.Spent; Seconds = relativeTime; }
        else if (relativeTime >= -FlightSeconds) { Stage = Phase.InFlight; Seconds = relativeTime+FlightSeconds; }
        else if (relativeTime >= -FlightSeconds-IgnitionSeconds)
        {
            Stage = Phase.Ignition;
            Seconds = relativeTime+FlightSeconds+IgnitionSeconds;
        }
        else
        {
            Stage = Phase.Arriving;
            Seconds = DrivingSeconds + Math.Clamp((relativeTime+14)*.83f,0,ArrivalSeconds-DrivingSeconds);
        }
    }
    internal PointF Position => HighlandShot ? HighlandSite : Driving ? RoadAt(Seconds / DrivingSeconds) : Parking;
    internal int Direction
    {
        get
        {
            if (!Driving) return 4;
            var ahead = RoadAt(Math.Min(1, (Seconds + .06f) / DrivingSeconds));
            var now = RoadAt(Math.Max(0, (Seconds - .06f) / DrivingSeconds));
            return ((int)MathF.Round(MathF.Atan2(ahead.X - now.X, ahead.Y - now.Y) * 8 / MathF.PI) + 16) % 16;
        }
    }
    internal float Deployment => Stage switch
    {
        Phase.Arriving => Math.Clamp((Seconds - DrivingSeconds) / (ArrivalSeconds - DrivingSeconds - .35f), 0, 1),
        Phase.Waiting => 0,
        Phase.Spent => 1 - Math.Clamp((Seconds - .25f) / 2.25f, 0, 1),
        _ => 1
    };

    internal BasinHeavySupport(Campaign world) => this.world = world;

    private static PointF RoadAt(float progress)
    {
        // Accelerate gently, straighten into the parking apron and brake before unfolding.
        float travel = progress * progress * (3 - 2 * progress);
        float turn = Math.Clamp((travel - .50f) / .32f, 0, 1);
        turn = turn * turn * (3 - 2 * turn);
        return new PointF(Entrance.X + (Parking.X - Entrance.X) * travel, Entrance.Y + (Parking.Y - Entrance.Y) * turn);
    }

    internal bool TryBeginArrival(PointF camera, float zoom)
    {
        var basin = world.BasinOperation;
        if (Stage != Phase.Waiting || world.Won || world.Lost || !basin.CommandTaken ||
            basin.Orders.ReadCount == 0 || basin.Orders.UnreadCount != 0 ||
            !basin.Orders.Defeats.Any(defeat => defeat.Winner == 0) ||
            !world.Units.Any(unit => unit.Alive && unit.Side > 0 && unit.T.CountsForElimination)) return false;

        ReturnCamera = camera;
        ReturnZoom = zoom;
        Stage = Phase.Arriving;
        Seconds = 0;
        world.RevealSceneGround(Parking, 15 * Campaign.Tile);
        return true;
    }

    internal bool CanTarget(PointF point) => Stage == Phase.Ready && !world.Won && !world.Lost &&
        world.Explored(0, point) && world.Units.Any(unit => unit.Alive && unit.Side > 0 &&
            unit.T.Building && !unit.T.Civilian && !unit.T.IsWall && !unit.T.IsOilDerrick &&
            Campaign.Dist(point, unit.P) <= InnerRadius);

    internal bool TryFire(PointF target, float zoom)
    {
        if (!CanTarget(target)) return false;
        Target = target;
        ReturnZoom = zoom;
        Stage = Phase.Ignition;
        Seconds = 0;
        return true;
    }

    internal void AdvanceCinematic(float seconds)
    {
        Seconds += seconds;
        if (Stage == Phase.Arriving && Seconds >= ArrivalSeconds)
        {
            Stage = Phase.Ready;
            Seconds = 0;
            world.BasinOperation?.AnnounceHeavySupportReady();
        }
        else if (Stage == Phase.Ignition && Seconds >= IgnitionSeconds)
        {
            Stage = Phase.InFlight;
            Seconds = 0;
        }
    }

    internal void AdvanceBattle(float seconds)
    {
        if (Stage == Phase.Spent)
        {
            Seconds = Math.Min(12, Seconds + seconds);
            return;
        }
        if (Stage != Phase.InFlight) return;
        Seconds += seconds;
        if (Seconds < FlightSeconds) return;
        Stage = Phase.Spent;
        Seconds = 0;
        HitFactions = world.ResolveBasinStrike(Target);
    }
}

public partial class Campaign
{
    private BasinHeavySupport heavySupport;
    internal BasinHeavySupport HeavySupport => BasinOperation == null ? null : heavySupport ??= new BasinHeavySupport(this);
    internal int BasinStrikeReport { get; set; }

    internal void RestoreHeavySupport(BasinHeavySupport support) => heavySupport = support;

    // The finale uses the same footprint as the Basin display, including
    // passengers. It never modifies the campaign's Basin incident report.
    internal void ResolveHighlandImpact(PointF center)
    {
        var caught=Units.Where(unit=>unit.Alive && unit.Side>=0 && !unit.T.Civilian &&
            !unit.T.IsOilDerrick && unit.Carrier?.T.Civilian!=true &&
            Dist(center,unit.Carrier?.P ?? unit.P)<=BasinHeavySupport.OuterRadius)
            .OrderByDescending(unit=>unit.Carrier!=null).ToArray();
        foreach(var unit in caught)
        {
            if(!unit.Alive)continue;
            unit.HitAt=VisualTime;
            CombatKill(unit,null);
        }
    }

    internal int ResolveBasinStrike(PointF center)
    {
        int factions = 0;
        foreach (var victim in Units.Where(unit => unit.Alive && unit.Side > 0 &&
            !unit.T.Civilian && !unit.T.IsOilDerrick && unit.Carrier?.T.Civilian != true &&
            Dist(center, unit.Carrier?.P ?? unit.P) <= BasinHeavySupport.OuterRadius)
            .OrderByDescending(unit => unit.Carrier != null).ToArray())
        {
            if (!victim.T.IsWall) factions |= 1 << victim.Side;
            victim.HitAt = VisualTime;
            victim.Hp = 0;
            if (!victim.T.IsWall) BasinOperation.Orders.RecordLoss(victim, 0, ResistanceAsset(victim));
            CombatKill(victim, null);
            if (victim.T.Building && !victim.T.IsWall)
            {
                float radial = Math.Clamp(Dist(center, victim.P) / BasinHeavySupport.OuterRadius, 0, 1);
                victim.Dead = Math.Max(victim.Dead, 1.14f - radial * .44f);
            }
        }
        return factions;
    }
}
