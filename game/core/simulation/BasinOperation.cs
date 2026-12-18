using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Greyhaven {
internal sealed class BasinOperation {
    internal static readonly PointF Layby = RiverbendMap.PortPoint(RiverbendMap.BasinLayby.X, RiverbendMap.BasinLayby.Y);
    internal const string OpeningRadio = "指挥官，货车进换装站了。东西倒上火车，过了前面山谷就是石门。";
    internal const string BlockadeRadio = "不对，前面有人把铁路拦了。侦察组，沿线摸上去看看！";
    internal static string ReconRadio(int side) => side switch {
        1 => "侦察组回报：北坡道口是北线驻防军，正线被堵死了。",
        2 => "再往东是白石警卫队，正跟北线对着干。",
        3 => "折返道岔那边，铁轨卫队把道岔锁了。",
        4 => "南堤是南岸防卫队在把着。",
        _ => "石门东口还有边境独立旅……五家各卡一段，互相也在打。"
    };
    internal const string StagingRadio = "沿线全被掐断了，不把前面清开，列车根本出不去。准备展开基地吧。";
    internal const string HandoffRadio = "指挥官，旁边有口油田，占稳了能持续补军费。\n这五家各自为战，咱们先站稳脚跟，再一家一家清过去。";
    internal const string HeavySupportRadio = "指挥官，出发前司令部批的重火力车刚过河湾桥到了，就带了这一枚常规导弹。专门用来拔掉拒不放行的敌营，别打到正线。";
    internal const int OilPayout = 120, OilPayoutSeconds = 6;
    internal const string ClearRailRadio = "正线清干净了，通知车组发车！";
    internal const string LeadRadio = "五份令从二十一点零六分一直发到十八分，全赶在九点半断线前面，还都经雾脊转手。先发互相打架的令，再掐断长途通信，存心不让各家核对。";
    internal const string GoToRelayRadio = "石门的货交给车组，发射车留给换装站保障队。咱们轻装上雾脊中继站，查查这五份令是谁签的。";

    internal static string ContactReport(int side) => side switch {
        1 => "许岑：陆峥，把北坡道口让开，补给列车要过石门。\n陆峥：你们在灰港砸了我的码头，在河湾又抢了桥，现在还敢拿司令部说事？北坡收到的是 041 号封线令，谁来也别想过。",
        2 => "许岑：顾岚，让开装矿道口，我们只护补给车过线。\n顾岚：河湾桥头刚死了我那么多人，你现在跟我说让道？我们矿车拿着原通行单，北线在前头扣车，你们在后头打人，真当我白石好欺负？",
        3 => "许岑：梁绍，折返道岔放开，列车耽误不起。\n梁绍：043 号令让我把道岔封着，机车车皮留在站里等复令。你们真有本事，就自己打进来开。",
        4 => "许岑：方苓，我们带着司令部的撤卡令，补给车一过就走。\n方苓：借道？打仗那会儿这种话我听得多了，借着借着就不走了。外头都在传你们一路强占道口，南堤归各镇自己守，你们绕道吧。",
        _ => "许岑：魏旅长，石门东口压着整条线的补给，真没必要跟我们耗在这儿。\n魏廷：……"
    };

    readonly Campaign world;
    readonly Piece[] trucks;
    float transferWork, nextParkingOrder;
    internal readonly List<Piece> RailBarricades = new();
    internal bool CommandTaken { get; private set; }
    float guidanceUntil;
    float nextOilPayout = float.PositiveInfinity;
    internal readonly Piece CommandVehicle;
    internal Piece OilDerrick { get; }
    internal readonly BasinOrderCustody Orders = new();
    internal BasinFreight Freight { get; }
    internal string Guidance => world.Time < guidanceUntil ? HandoffRadio
        : world.Time < world.StoryNoticeUntil ? world.StoryNotice : null;
    internal bool StillBriefing => world.Time < guidanceUntil;
    internal PointF ConvoyFocus => HarborOperation.Glide(trucks[1].P, trucks[0].P, .57f);
    internal bool ConvoyParked => Docked(0) && Docked(1);
    internal bool IsStoryTruck(Piece unit) => unit == trucks[0] || unit == trucks[1];
    internal bool IsCheckpointVehicle(Piece unit) =>
        unit.GuardHome.HasValue && world.SignatureVehicle(unit.Side) == unit.T &&
        unit.GuardHome.Value == CheckpointVehiclePosition(unit.Side);

    PointF CheckpointVehiclePosition(int side) {
        var post = world.River.BasinPost(side);
        return RiverbendMap.PortPoint(post.X + 3, post.Y + 3);
    }

    internal BasinOperation(Campaign world) {
        this.world = world;
        Freight = new BasinFreight(world);
        var baseSite = world.River.Starts[0];
        CommandVehicle = Spawn("mcv", 0, baseSite.X, baseSite.Y);
        Spawn("squad", 0, baseSite.X + 3, baseSite.Y - 2);
        Spawn("squad", 0, baseSite.X + 3, baseSite.Y + 2);
        Spawn("at", 0, baseSite.X - 3, baseSite.Y + 2);
        OilDerrick = BuildAt("oilwell", 0, 15, 121);
        world.Funds[0] = 8200;

        var lot = RiverbendMap.TransferLot;
        BuildAt("municipal", -1, lot.X, lot.Y);
        trucks = new Piece[2];
        for (int i = 0; i < trucks.Length; i++) {
            var bay = Freight.LoadingBay(i);
            trucks[i] = world.Spawn("miner", -1, bay.X, bay.Y);
        }
        foreach (var truck in trucks) {
            truck.Mining = false;
            truck.Cargo = Campaign.LoadValue;
            truck.Dir = 4;
            truck.Turn = 4;
        }
        for (int side = 1; side < world.FactionCount; side++) {
            var home = world.River.Starts[side];
            BuildAt("hq", side, home.X - 1, home.Y - 1);
            BuildAt("power", side, home.X + 3, home.Y - 3);
            BuildAt("barracks", side, home.X - 6, home.Y - 3);
            var refinery = BuildAt("refinery", side, home.X - 5, home.Y + 3);
            refinery.StarterDelivered = true;
            var dock = Campaign.DockPoint(refinery);
            world.Spawn("miner", side, dock.X, dock.Y).DepartingDock = refinery;
            BuildAt("factory", side, home.X + 3, home.Y + 4);
            Spawn("squad", side, home.X + 1, home.Y + 4);
            Spawn("at", side, home.X + 5, home.Y + 2);
            Spawn("squad", side, home.X - 2, home.Y);
            Spawn(world.SignatureVehicle(side)?.Key ?? "tank", side, home.X + 7, home.Y + 1);
            world.Funds[side] = 5100;
        }
        for (int side = 1; side < world.FactionCount; side++) {
            var post = world.River.BasinPost(side);
            var bunker = BuildAt("bunker", side, post.X, post.Y);
            foreach (var run in world.River.BasinWallRuns(side))
                for (int y = run.Top; y < run.Bottom; y++)
                    for (int x = run.Left; x < run.Right; x++) BuildAt("wall", side, x, y);
            var barricade = world.River.BasinRailBarrier(side);
            for (int y = barricade.Top; y < barricade.Bottom; y++)
                for (int x = barricade.Left; x < barricade.Right; x++)
                    RailBarricades.Add(BuildAt("wall", side, x, y));
            var sentry = Spawn("squad", side, post.X + 3, post.Y + 1);
            if (!world.EnterHouse(sentry, bunker)) world.Guard(sentry);
            if (world.SignatureVehicle(side) is TypeInfo vehicle) {
                var position = CheckpointVehiclePosition(side);
                world.Guard(world.Spawn(vehicle.Key, side, position.X, position.Y));
            }
        }
        DeployOutriders(1, 97, 23, "tank");
        DeployOutriders(2, 110, 19, "ifv");
        DeployOutriders(3, 109, 89, "ifv");
        DeployOutriders(4, 99, 95, "ifv");
        DeployOutriders(4, 210, 148, "ifv");
        DeployOutriders(5, 220, 152, "ifv");
        foreach (var unit in world.Live(0).Where(piece => !piece.T.Building && piece != CommandVehicle)) world.Guard(unit);
    }

    void DeployOutriders(int side, float x, float y, string vehicle) {
        Spawn("squad", side, x, y);
        Spawn("squad", side, x + 1, y - 1);
        Spawn(vehicle, side, x + 2, y);
    }

    Piece Spawn(string key, int side, float x, float y) {
        var point = RiverbendMap.PortPoint(x, y);
        return world.Spawn(key, side, point.X, point.Y);
    }

    Piece BuildAt(string key, int side, int x, int y) {
        var type = Campaign.Info(key);
        return world.Spawn(key, side, (x + type.FoundationWidth * .5f) * Campaign.Tile,
            (y + type.FoundationHeight * .5f) * Campaign.Tile);
    }

    internal void HandOff() {
        CommandTaken = true;
        guidanceUntil = world.Time + 36;
        nextOilPayout = world.Time + OilPayoutSeconds;
        world.Radio = HandoffRadio;
    }

    internal void AnnounceHeavySupportReady() {
        guidanceUntil = 0;
        world.ShowStoryRadio(HeavySupportRadio, 14, "重火力车已就位，一枚常规导弹。");
    }

    internal void TickOilIncome() {
        if (world.Time < nextOilPayout || !OilDerrick.Deployed || OilDerrick.Side < 0) return;
        nextOilPayout += OilPayoutSeconds;
        world.Funds[OilDerrick.Side] += OilPayout;
        OilDerrick.LastReceipt = OilPayout;
        OilDerrick.ReceiptAt = world.Time;
    }

    internal void BeginArrival() {
        var column = world.Live(0).Where(unit => !unit.T.Building).ToArray();
        var stops = column.Select(unit => unit.P).ToArray();
        for (int i = 0; i < column.Length; i++) {
            column[i].P.X -= 6 * Campaign.Tile;
            column[i].Turn = column[i].Dir = 4;
        }
        for (int i = 0; i < column.Length; i++) world.Move(column[i], stops[i], false);
        for (int i = 0; i < trucks.Length; i++) {
            var truck = trucks[i];
            truck.P = RiverbendMap.PortPoint(1 - i * 6, 113.5f + .8f * i);
            var bend = RiverbendMap.PortPoint(8 - i * 2, 113 + .8f * i);
            var bay = Freight.LoadingBay(i);
            var wagon = Freight.Wagon(i);
            var lineUp = new PointF(bay.X - wagon.Direction.X * Campaign.Tile * 1.4f,
                bay.Y - wagon.Direction.Y * Campaign.Tile * 1.4f);
            if (!world.TrySetHarborRoute(truck, new[] { bend, lineUp, bay }, trucks))
                world.MoveHarborDeparture(truck, bay, trucks);
        }
    }

    bool Docked(int index) => trucks[index].Path.Count == 0 &&
        Campaign.Dist(trucks[index].P, Freight.LoadingBay(index)) <= Campaign.Tile * .5f;

    internal void AdvanceArrival(float dt) {
        foreach (var truck in trucks) world.MoveHarborVehicle(truck, dt, 2f, replanTraffic: true);
        if (Freight.Loads == trucks.Length) return;
        if (world.VisualTime >= nextParkingOrder) {
            nextParkingOrder = world.VisualTime + .65f;
            for (int i = 0; i < trucks.Length; i++)
                if (trucks[i].Path.Count == 0 && !Docked(i))
                    world.MoveHarborDeparture(trucks[i], Freight.LoadingBay(i), trucks);
        }
        int index = Freight.Loads;
        if (!Docked(index)) return;
        transferWork += dt;
        if (transferWork < 1.55f) return;
        trucks[index].Cargo = 0;
        Freight.Loads++;
        transferWork = 0;
    }

    internal void BeginFreightDeparture() {
        world.RemoveBasinRailBarricades(RailBarricades);
        Freight.PrepareDeparture();
    }
}

public partial class Campaign {
    internal BasinOperation BasinOperation { get; private set; }

    internal void RemoveBasinRailBarricades(IEnumerable<Piece> barriers) {
        foreach (var wall in barriers)
            if (wall.Alive) Kill(wall);
    }

    internal void RevealSceneGround(PointF center, float radius) {
        for (int y = Math.Max(0, FogRow(center.Y - radius)); y <= Math.Min(MapFogRows - 1, FogRow(center.Y + radius)); y++)
            for (int x = Math.Max(0, FogColumn(center.X - radius)); x <= Math.Min(MapFogCols - 1, FogColumn(center.X + radius)); x++) {
                var point = new PointF(FogOriginX + (x + .5f) * FogSize, FogOriginY + (y + .5f) * FogSize);
                if (Dist(center, point) <= radius) Discover(0, x, y);
            }
    }

}
}
