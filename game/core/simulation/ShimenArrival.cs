using System.Collections.Generic;
using System.Drawing;

namespace Greyhaven;

public sealed partial class RiverbendMap
{
    internal readonly bool IsShimenArrival;
    internal static RiverbendMap ShimenArrival() => new RiverbendMap(false, false, null, shimenArrival: true);

    internal static readonly PointF ShimenSeam = RelayWorld(92, 66);
    internal static readonly PointF ShimenRailView = PortPoint(310, -7);
    internal static readonly PointF ShimenEngine = PortPoint(313, 0);
    internal static readonly IReadOnlyList<PointF> ShimenRail = new[]
    {
        new PointF(249, 5.5f), new PointF(265, .5f), new PointF(333, .5f)
    };
    internal static readonly Rectangle ShimenApron = new(295, -13, 38, 19);

    private void GenerateShimenArrival()
    {
        // The two maps use the same coordinates and generator through the bend.
        InstallFreightTerminal();
        GenerateRelayGround();
        EdgeRelayWater();
        FinishFreightGround();
    }

    // At the western edge of the playable yard the hills still slope down
    // from Mist Ridge. Sample this strip identically on both sides of the cut.
    private Cell ShimenApproachGround(int x, int y)
    {
        var valley = FreightGround(x, y);
        int u = x - y;
        if (u >= 254 || y <= 6 || valley.Ground == Surface.Water) return valley;
        var hill = RelayHillsideGround(x, y);
        float blend = 1 - (1 - Smooth((u - 240) / 14f)) * Smooth((y - 6) / 8f);
        float height = hill.Height + (valley.Height - hill.Height) * blend;
        var cell = blend < .45f || hill.Ground == Surface.Road && blend < .78f ? hill : valley;
        cell.Height = height;
        return cell;
    }
}

public partial class Campaign
{
    internal static Campaign OpenShimenArrival() => new Campaign(RiverbendMap.ShimenArrival());

    private void SetupShimenArrival()
    {
        SetupShimenBattle();
        RevealSceneGround(RiverbendMap.ShimenSeam, Tile * 30);
        RevealSceneGround(RiverbendMap.ShimenRailView, Tile * 39);
    }

    private Piece PlaceShimenPiece(string type, int side, float x, float y)
    {
        var native = new PointF(x * Tile, y * Tile);
        if (ShimenMission && Info(type).Building) native = Middle(Footprint(Info(type), native));
        var point = ShimenMission ? River.FromShimenArrival(native) : native;
        return Spawn(type, side, point.X, point.Y);
    }

    private void PlaceShimenArrival()
    {
        if (!River.IsShimenArrival && !River.FreightYard)
        {
            // Only the command vehicle is needed until the archived units are restored.
            PlaceShimenPiece("mcv", 0, 291, -12);
            return;
        }
        var hall = RiverbendMap.FreightHall;
        PlaceShimenPiece("warehouse", -1, hall.X, hall.Y);
        PlaceShimenPiece("factory", 3, 328, -10);

        foreach (int x in new[] { 306, 310 })
        {
            var truck = PlaceShimenPiece("miner", -1, x, -6.4f);
            truck.Mining = false;
            truck.Cargo = x == 306 ? ReferenceBalance.MinerStorage : 0;
            truck.Turn = truck.Dir = 8;
        }
        PlaceShimenPiece("squad", 3, 297, -8);
        PlaceShimenPiece("squad", 3, 325, -5);
        PlaceShimenPiece("ifv", 3, 328, -6);
        PlaceShimenPiece("mcv", 0, RiverbendMap.MotorPool.X, RiverbendMap.MotorPool.Y);
        PlaceShimenPiece("ifv", 0, RiverbendMap.EscortBay.X, RiverbendMap.EscortBay.Y);
    }
}
