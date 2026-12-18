using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Greyhaven;

public sealed partial class RiverbendMap
{
    internal readonly bool IsShimen;
    internal static RiverbendMap Shimen() => new(false, false, null, shimen: true);

    internal readonly bool LegacyShimen;
    internal readonly bool ValleyShimen;
    internal bool FreightYard => IsShimen && !LegacyShimen && !ValleyShimen;
    internal static RiverbendMap ValleyShimenMap() => new(false, false, null, shimen: true, valleyShimen: true);

    // Checkpoints from the second layout contain positions but no terrain.
    private static readonly Rectangle OldApron = new(286, -17, 39, 26);
    private static readonly Point ValleyOrigin = new(279, -80);
    private Point ShimenOrigin => LegacyShimen ? LegacyOrigin : ValleyShimen ? ValleyOrigin : YardOrigin;
    internal Point ShimenCell(int x, int y) => new(x - ShimenOrigin.X, y - ShimenOrigin.Y);
    internal PointF ShimenWorld(float x, float y) => PortPoint(x - ShimenOrigin.X, y - ShimenOrigin.Y);
    internal PointF FromShimenArrival(PointF p) =>
        new(p.X - ShimenOrigin.X * Campaign.Tile, p.Y - ShimenOrigin.Y * Campaign.Tile);

    internal PointF[] ShimenBattleRail => LegacyShimen ? LegacyRail : ValleyShimen ? ValleyRail : FreightRail;
    internal PointF[] ShimenConvoyRoute => LegacyShimen ? LegacyConvoy : ValleyShimen ? ValleyConvoy : FreightConvoy;

    private Point[] ShimenStarts() => LegacyShimen
        ? [ShimenCell(291, -12), ShimenCell(310, -53), ShimenCell(376, -1), ShimenCell(322, -23)]
        : ValleyShimen ? [ShimenCell(291, -12), ShimenCell(342, -65), ShimenCell(369, -42), ShimenCell(320, 9)]
        : [ShimenCell(289, -10), ShimenCell(301, -49), ShimenCell(341, -49), ShimenCell(320, 9)];

    // Lay out the valley in screen axes. The two teams see the same crossing distances
    // even though buildings, the rail alignment and the station use isometric cells.
    private static readonly PointF[] ValleyRail = RoundBends([
        new(244, 7), new(265, .5f), new(325, .5f), new(332, 2.5f), new(337, 10),
        new(341, 20), new(352, 34), new(375, 54)
    ]).Select(p => new PointF(p.X - ValleyOrigin.X, p.Y - ValleyOrigin.Y)).ToArray();

    private static readonly IReadOnlyList<PointF> ValleyRoad = RoundBends([
        new(303, -4), new(290, -4), new(280, -6), new(269, -10), new(262, -17),
        new(253, -18), new(246, -13), new(237, -12), new(225, -15)
    ]);
    private static readonly PointF[] ValleyConvoy = ValleyRoad
        .Select(p => PortPoint(p.X - ValleyOrigin.X, p.Y - ValleyOrigin.Y)).ToArray();

    private static readonly IReadOnlyList<PointF> ArrivalRoad = RoundBends([
        new(257, 25), new(269, 26), new(278, 21), new(286, 11), new(297, 4), new(304, -3)
    ]);

    private static readonly IReadOnlyList<PointF> BankRoad = RoundBends([
        new(53, -35), new(39, -27), new(29, -26), new(25, -14),
        new(25, 14), new(29, 26), new(39, 27), new(53, 35)
    ]);

    private static readonly IReadOnlyList<PointF> HaulRoad = RoundBends([
        new(28, 30), new(33, 49), new(42, 57), new(62, 56), new(78, 48), new(92, 51), new(110, 65)
    ]);

    internal const int CrossingOffset = 30;
    internal const int CrossingHalfLength = 11;
    internal PointF ValleyPoint(float u, float v) =>
        FromShimenArrival(new PointF((329 + (u + v) * .5f) * Campaign.Tile, (-27 + (v - u) * .5f) * Campaign.Tile));

    private Cell ValleyGround(int x, int y)
    {
        int nx = x + ValleyOrigin.X, ny = y + ValleyOrigin.Y;
        var p = new PointF(nx + .5f, ny + .5f);
        float u = p.X - p.Y - 356, v = p.X + p.Y - 302;
        float a = Math.Abs(u), b = Math.Abs(v);
        var bank = new PointF(a, v);
        int seed = Hash(nx + 493, ny + 631);
        var cell = new Cell { Variation = seed, Ground = Surface.Meadow };

        float ripple = MathF.Sin(.13f * v + .07f * u) + .55f * MathF.Sin(.24f * u - .19f * v);
        float ridgeline = 79 + 8 * MathF.Sin(.085f * u) + 5 * MathF.Cos(.14f * u + v * .025f);
        float margin = Math.Max(b - ridgeline, a - 91 + 7 * MathF.Sin(.12f * v)) + ripple * 4;
        float bluff = Smooth((margin + 5) / 17);
        float knoll = Smooth((14 - MathF.Abs(a - 43) - .8f * b + ripple) / 11);
        float upper = Smooth((-v - 59) / 21) * Smooth((a - 8) / 22);
        bluff *= Smooth((b - 42) / 18) * Smooth((a - 8) / 12);
        cell.Height = Math.Max(1.8f * bluff, Math.Max(knoll, upper));
        float outcrop = MathF.Sin(u * .16f + v * .11f) + MathF.Cos(v * .21f - u * .08f);
        if ((bluff > .5f && outcrop + margin * .025f > .28f) || knoll > .78f)
            cell.Ground = Surface.Rock;
        float forest = MathF.Sin(.105f * a + .035f * v) + MathF.Cos(.145f * b - .032f * u) + ripple * .42f;
        bool shelter = b > 49 || a > 76 || (a < 23 && b < 18) || (b < 13 && a > 35);
        cell.Tree = shelter && forest + bluff * .7f > -.15f && seed % 13 < 6 && cell.Ground != Surface.Rock;

        // Two broad crossings and a single continuous watercourse. The bends widen
        // away from the bridgeheads, leaving room for the riverside service roads.
        float channel = 3.3f * MathF.Sin(v * .073f) + 1.7f * MathF.Sin(v * .148f);
        float shore = Math.Abs(u - channel) - (5.5f + 3 * Smooth((b - 46) / 34) + ripple * .65f);
        bool crossing = Math.Abs(b - CrossingOffset) < 5 && a <= 31;
        bool service = RoadDistance(bank, BankRoad) <= 3.4f || RoadDistance(new PointF(a, b), HaulRoad) <= 2.8f;
        bool exit = u < -42 && RoadDistance(p, ValleyRoad) <= 3.1f;
        bool entry = u < -43 && RoadDistance(p, ArrivalRoad) <= 3.2f;
        bool rail = RoadDistance(new PointF(x + .5f, y + .5f), ValleyRail) <= .8f;
        if (crossing && a <= CrossingHalfLength)
        {
            cell.Ground = Surface.Bridge;
            cell.Tree = false;
            cell.Height = 0;
        }
        else if (shore < 0)
        {
            cell.Ground = Surface.Water;
            cell.Tree = false;
            cell.Height = 0;
        }
        else if (crossing || service || exit || entry)
        {
            cell.Ground = cell.Height > .05f && cell.Height < .95f ? Surface.Ramp : Surface.Road;
            cell.Tree = false;
        }
        else if (shore < 2.2f)
        {
            cell.Ground = Surface.Sand;
            cell.Tree = false;
        }
        else if (shore < 4 + ripple)
            cell.Ground = Surface.Marsh;
        else if (a > 36 && a < 70 && b >= 16 && b <= 37)
        {
            cell.Ground = Surface.Square;
            cell.Tree = false;
            cell.Height = 0;
        }
        else if (cell.Ground == Surface.Meadow && seed % 71 == 0)
            cell.Ground = Surface.Soil;

        if (OldApron.Contains(nx, ny))
        {
            var arrival = RelayHillsideGround(nx, ny);
            cell.Ground = arrival.Ground == Surface.Road ? Surface.Road : Surface.Square;
            cell.Height = 0;
            cell.Tree = false;
        }
        if (a > 65 && a < 84 && b < 43)
        {
            cell.Tree = false;
            cell.Height = 0;
        }
        if (exit || u < -70 && v < -38)
            cell.Height = 1.2f * Smooth((-v - 40) / 24) * Smooth((-u - 65) / 16);
        if (rail)
        {
            cell.Railroad = true;
            cell.Tree = false;
            cell.Height = 0;
        }
        return cell;
    }

    private void GenerateValley()
    {
        var bounds = TerrainBounds;
        var north = Rectangle.Empty;
        var south = Rectangle.Empty;
        for (int y = bounds.Top; y < bounds.Bottom; y++)
            for (int x = bounds.Left; x < bounds.Right; x++)
            {
                if (!WithinRadar(x, y)) continue;
                var cell = ValleyGround(x, y);
                if (x >= 0 && y >= 0 && x < WidthCells && y < HeightCells)
                    Cells[y * WidthCells + x] = cell;
                else
                    extension[CellKey(x, y)] = cell;
                if (cell.Ground != Surface.Bridge) continue;
                ref var bridge = ref (x + y < (WidthCells + HeightCells) / 2 ? ref north : ref south);
                var tile = new Rectangle(x, y, 1, 1);
                bridge = bridge.IsEmpty ? tile : Rectangle.Union(bridge, tile);
            }
        coastReady = true;
        Bridges.Add(north);
        Bridges.Add(south);

        // The four rear deposits sit behind their own camp, clear of the through roads.
        ShimenOre(278, -15, 7, 6, 0);
        ShimenOre(311, 17, 7, 6, 0);
        ShimenOre(352, -76, 7, 6, 0);
        ShimenOre(381, -51, 7, 6, 0);
        ShimenOre(294, -44, 6, 5, 0);
        ShimenOre(312, -62, 6, 5, 0);
        ShimenOre(346, 8, 6, 5, 0);
        ShimenOre(364, -10, 6, 5, 0);

        ShimenHouse("municipal", "站务楼", 302, -14);
        ShimenHouse("shop", "货运库房", 321, -9);
        ShimenHouse("shop", "货运库房", 318, 5);
        ShimenHouse("residence", "北口值班房", 303, -38);
        ShimenHouse("residence", "铁路沿线民房", 341, -1);
        ShimenHouse("residence", "南侧道口值班房", 358, -18);
        foreach (var (name, x, y, style) in new[]
        {
            ("石门货场", 308, -7, 5), ("雾脊下山路", 275, 23, 0), ("高地山路", 254, -18, 0),
            ("北坡军路", 314, -42, 2), ("东口货运桥", 344, -12, 5), ("白石矿区", 380, -51, 6)
        })
        {
            var cell = ShimenCell(x, y);
            Label(name, cell.X, cell.Y, style);
        }
    }

    private static float RoadDistance(PointF p, IReadOnlyList<PointF> line)
    {
        float best = float.MaxValue;
        for (int i = 1; i < line.Count; i++)
            best = Math.Min(best, RelaySegment(p, line[i - 1], line[i], out _));
        return best;
    }

    private void ShimenHouse(string type, string name, int x, int y)
    {
        var info = Campaign.Info(type);
        // Authored arrival placements use the same footprint rounding as Spawn.
        var body = Campaign.Footprint(info, new PointF(x * Campaign.Tile, y * Campaign.Tile));
        var left = ShimenCell((int)(body.X / Campaign.Tile), (int)(body.Y / Campaign.Tile));
        var lot = new Rectangle(left.X, left.Y,
            info.FoundationWidth, info.FoundationHeight);
        int capacity = type == "municipal" ? 8 : type is "shop" or "warehouse" ? 6 : 4;
        if ((FreightYard ? ShimenApron : OldApron).Contains(x, y))
            Houses.Add(new House { Kind = type, Name = name, Lot = lot, Capacity = capacity });
        else
            AddHouse(type, name, lot.X, lot.Y, lot.Width, lot.Height, capacity);
    }

    private void ShimenOre(int x, int y, int width, int depth, float level)
    {
        var center = IsShimenArrival ? new Point(x, y) : ShimenCell(x, y);
        for (int row = center.Y - depth / 2; row < center.Y - depth / 2 + depth; row++)
            for (int col = center.X - width / 2; col < center.X - width / 2 + width; col++)
            {
                var cell = At(col, row);
                if (cell == null || cell.Railroad ||
                    cell.Ground is Surface.Water or Surface.Road or Surface.Ramp or Surface.Bridge) continue;
                cell.Ground = Surface.Soil;
                cell.Height = level;
                cell.Tree = cell.Cliff = false;
                Ore.Add(new Point(col, row));
            }
    }
}
