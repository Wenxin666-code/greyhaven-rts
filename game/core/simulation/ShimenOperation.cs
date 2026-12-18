using System;
using System.Drawing;
using System.Linq;

namespace Greyhaven;

public partial class Campaign
{
    public bool ShimenMission => River?.IsShimen == true;
    internal static Campaign OpenLegacyShimen() => new(RiverbendMap.LegacyShimenMap());
    internal static Campaign OpenValleyShimen() => new(RiverbendMap.ValleyShimenMap());
    internal static Campaign OpenShimen() => new(RiverbendMap.Shimen());

    public int TeamOf(int side) => HighlandMission && side>0 ? 1 : ShimenMission ? side switch { 3 => 0, 2 => 1, _ => side } : side;
    public bool AreAllies(int a, int b) => a >= 0 && b >= 0 && TeamOf(a) == TeamOf(b);
    public bool AreHostile(int a, int b) => a >= 0 && b >= 0 && TeamOf(a) != TeamOf(b) && (!HighlandMission || !Highland.Ceasefire(Math.Max(a,b)));

    // Every side has the live map throughout this chapter, including restored
    // battles. Keep this separate from each base's power and satellite state.
    public bool GlobalVision => ShimenMission;

    private bool ShimenEnemy(int side) => ShimenMission && side is 1 or 2;

    private float AssaultInterval(int side)
    {
        if (ShimenEnemy(side)) return side == 1 ? 40 : 45;
        return MatchTempo.PushInterval + (side % 3) * 3;
    }

    // LastDispatch is checkpointed and changes only after a team receives orders.
    // Both camps share the interval, including when their targets differ.
    private bool ShimenDispatchPending(int side, bool raid)
    {
        if (!ShimenEnemy(side)) return false;
        const float gap = 15;
        for (int camp = 1; camp <= 2; camp++)
        {
            if (brains[camp] is not { } brain) continue;
            if (brain.LastDispatch.Any(last => Time - last < gap)) return true;
            // Only a successful main assault sets the shared recovery window.
            // Initial muster times are not cooldowns, and a raid cannot extend one.
            if (!raid && brain.Launches > brain.Raids && Time < brain.NextPush) return true;
        }
        return false;
    }

    // The live map is still available for movement and combat. Recruitment only
    // consults local observers on every third order, including after a reload.
    internal Piece[] RecruitmentContacts(int side, int orders, Piece[] known)
    {
        if (!ShimenEnemy(side)) return known;
        if (orders % 3 != 2) return Array.Empty<Piece>();
        var observers = Live(side).Where(u => !u.T.IsWall && !u.T.Civilian)
            .Select(u => (u.P, Radius: Sight(u))).ToArray();
        return known.Where(p => p.Deployed && (!p.T.Building || p.T.Key == "post") &&
            observers.Any(observer => Dist(observer.P, p.P) <= observer.Radius)).ToArray();
    }

    // An outpost across the river should not immobilize a whole camp. Only
    // mobile units get a short approach allowance beyond their current range.
    internal bool ThreatensAsset(Piece attacker, Piece asset, float usualRange = 420)
    {
        if (!ShimenEnemy(asset.Side)) return attacker.T.Hit > 0 && TargetDistance(attacker, asset) < usualRange;
        if (!attacker.Deployed || !UsefulTarget(attacker, asset)) return false;
        float distance = TargetDistance(attacker, asset);
        float approach = attacker.T.Building || attacker.Entrenched ? 0 : 2 * Tile;
        return distance >= MinimumRange(attacker) && distance <= CombatRange(attacker) + approach;
    }

    private int shimenRadioFlags, shimenRadioPending;
    internal int ShimenRadioFlags
    {
        get => shimenRadioFlags;
        set => shimenRadioFlags = value;
    }

    internal int ShimenRadioPending
    {
        get => shimenRadioPending;
        set => shimenRadioPending = value;
    }

    internal int ShimenEnemies => (ShimenActive(1) ? 1 : 0) + (ShimenActive(2) ? 1 : 0);
    internal bool ShimenAllyLost => !ShimenActive(3);
    private bool ShimenActive(int side) => Remaining(side) > 0 && !HasSurrendered(side);
    private static bool ShimenCore(Piece unit) => unit.T.Key is "hq" or "factory" or "refinery";

    internal bool ShimenUnderPressure => ShimenCritical ||
        Live(3).Any(unit => ShimenCore(unit) && unit.Hp < unit.T.Hp * .65f);

    private bool ShimenCritical => !Live(3).Any(unit => unit.T.Key == "hq") ||
        Live(3).Count(unit => unit.T.Building && !unit.T.Civilian && !unit.T.IsWall && !unit.T.IsOilDerrick) <= 1;

    internal string ShimenFailure => Remaining(0) == 0
        ? "先遣队失去作战能力，石门货场落入夺场部队手中。"
        : "铁轨运输卫队退出石门货场，上高地的器材与补给失去来源。";

    private bool IsShimenServiceTruck(Piece unit) => unit.Side < 0 && unit.T.Key == "miner";

    // Retire the six old lots without reindexing pieces in checkpoints. Keep
    // player property and orders, actual garrisons and engagements intact.
    internal void RetireUnusedShimenHouses()
    {
        if (River?.FreightYard != true) return;
        var lot = River.Houses.Single(house => house.Kind == "warehouse").Lot;
        foreach (var house in Units.Where(u => u.Alive && u.Side != 0 && u.T.Civilian))
        {
            if (house.T.Key == "warehouse" && lot.Contains((int)(house.P.X / Tile), (int)(house.P.Y / Tile)))
                continue;
            if (Units.Any(u => u.Alive && (u.Carrier == house || u.Side == 0 && u.Entering == house ||
                u.Target == house || u.SupportTarget == house || u.BurstTarget == house))) continue;
            // A computer-controlled unit en route is still outside. Let it pick a new order.
            foreach (var unit in Units.Where(u => u.Alive && u.Entering == house)) Halt(unit);
            house.Hp = 0;
            house.Dead = 25;
            Changed();
        }
    }

    private void SetupShimenBattle()
    {
        Ore.Clear();
        foreach (var cell in River.Ore)
            Ore.Add(new OrePatch((cell.X + .5f) * Tile, (cell.Y + .5f) * Tile, 2400));

        PlaceShimenArrival();
        if (!River.FreightYard && !River.IsShimenArrival) return; // The checkpoint supplies all remaining pieces.
        PlaceShimenPiece("squad", 0, 286, -12);
        PlaceShimenPiece("engineer", 0, 288, -7);
        Funds[0] = 9000;

        PlaceShimenCamp(1, 5800, [
            ("hq", 301, -49), ("power", 299, -55), ("power", 305, -55),
            ("refinery", 293, -54), ("barracks", 294, -47), ("factory", 305, -45),
            ("post", 296, -36), ("miner", 292, -51), ("tank", 299, -37), ("tank", 302, -37),
            ("basin-rocket", 303, -41), ("ifv", 298, -40), ("at", 304, -35), ("squad", 301, -35)
        ]);
        PlaceShimenCamp(2, 5800, [
            ("hq", 341, -49), ("power", 337, -55), ("power", 343, -55),
            ("refinery", 349, -53), ("barracks", 348, -47), ("factory", 335, -46),
            ("post", 344, -36), ("miner", 351, -50), ("tank", 340, -37), ("ifv", 337, -39),
            ("ifv", 341, -40), ("at", 336, -35), ("squad", 339, -35)
        ]);
        PlaceShimenCamp(3, 6500, [
            ("hq", 320, 9), ("power", 320, 15), ("power", 326, 15),
            ("refinery", 311, 10), ("barracks", 328, 7),
            ("post", 296, -18), ("post", 334, -18), ("miner", 311, 14),
            ("tank", 305, -17), ("ifv", 332, -14), ("at", 329, 9), ("squad", 316, -14)
        ]);

        // The mining guard fields a normal IFV with an engineer aboard.
        var repairCar = Live(2).First(unit => unit.T.Key == "ifv");
        var engineer = Spawn("engineer", 2, repairCar.P.X, repairCar.P.Y);
        engineer.Carrier = repairCar;
        Radio = "西侧展开，协防石门货场。";
    }

    private void PlaceShimenCamp(int side, int credits, (string Type, int X, int Y)[] roster)
    {
        Funds[side] = credits;
        foreach (var (type, x, y) in roster)
        {
            var unit = PlaceShimenPiece(type, side, x, y);
            if (type == "refinery") unit.StarterDelivered = true;
        }
    }

    private void TickShimenObjective()
    {
        Lost = Remaining(0) == 0 || ShimenAllyLost;
        Won = !Lost && ShimenEnemies == 0;
        if (Lost || Won) return;
        int pending = 1;
        if (Live(3).Any(unit => ShimenCore(unit) && unit.Hp < unit.T.Hp * .65f)) pending |= 2;
        if (ShimenCritical) pending |= 4;
        if (!ShimenActive(1)) pending |= 8;
        if (!ShimenActive(2)) pending |= 16;
        shimenRadioPending |= pending & ~shimenRadioFlags;
        if (Time < StoryNoticeUntil) return;

        if (ShimenRadio(1, 28, "西侧展开，协防石门货场。",
            "西侧空地先展开。货场里是梁绍的人，咱们共享视野，盯紧北口和东桥，别让站坪失守。")) return;
        if (ShimenRadio(2, 15, "梁绍：货场吃紧，请求支援！",
            "梁绍：货场这边吃紧！东口和北口压力太大，先遣队抽人过来顶一下！")) return;
        if (ShimenRadio(4, 15, "梁绍：站坪快守不住了！",
            "梁绍：站坪快扛不住了！再不把冲进货场的敌人清出去，我只能弃站撤人！")) return;
        if (ShimenRadio(8, 15, "北线已撤，转攻东南白石。",
            "北线退了！陆峥一撤，顾岚的侧翼就露出来了，趁势把东南边白石的营地端掉。")) return;
        ShimenRadio(16, 15, "白石已撤，合兵北压。",
            "白石扛不住撤了！没了顾岚的侧翼牵制，合兵往北压，把北线清出石门。");
    }

    private bool ShimenRadio(int flag, float seconds, string status, string line)
    {
        if ((shimenRadioPending & flag) == 0) return false;
        shimenRadioPending &= ~flag;
        shimenRadioFlags |= flag;
        ShowStoryRadio(line, seconds, status);
        return true;
    }

    internal Piece CreateShimenConvoyTruck(PointF point)
    {
        var truck = Spawn("miner", 3, point.X, point.Y);
        truck.Mining = false;
        truck.Cargo = ReferenceBalance.MinerStorage;
        return truck;
    }

    internal void PlaceShimenConvoyTruck(Piece truck, PointF point)
    {
        if (Dist(truck.P, point) < .001f) return;
        truck.Travel += Dist(truck.P, point);
        truck.P = point;
        truck.MovedAt = VisualTime;
    }
}
