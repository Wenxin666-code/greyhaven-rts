using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Greyhaven;

public sealed partial class RiverbendMap
{
    internal static RiverbendMap LegacyShimenMap() => new(false, false, null, shimen: true, legacyShimen: true);

    // Version 1 checkpoints store world positions without terrain. Rebuild their original valley.
    private static readonly Point LegacyOrigin = new(266, -43);
    private static readonly PointF[] LegacyRail = ShimenRail
        .Concat(new[] { new PointF(350, 1.5f), new PointF(372, 6.5f), new PointF(406, 24.5f) })
        .Select(p => new PointF(p.X - LegacyOrigin.X, p.Y - LegacyOrigin.Y)).ToArray();

    private static readonly PointF[] HighlandRoad =
    [
        new(303, -4), new(290, -4), new(280, -6), new(268, -9),
        new(262, -16), new(254, -18), new(249, -23), new(247, -27)
    ];

    private static readonly PointF[] LegacyConvoy = HighlandRoad
        .Select(p => PortPoint(p.X - LegacyOrigin.X, p.Y - LegacyOrigin.Y)).ToArray();

    private static readonly PointF[] NorthRoad = [new(300,-14), new(303,-23), new(308,-33), new(307,-45), new(310,-60)];
    private static readonly PointF[] TimberRoad = [new(279,-12), new(282,-24), new(290,-35), new(302,-40), new(308,-33)];
    private static readonly PointF[] EastRoad = [new(320,-5), new(337,-7), new(351,-7), new(364,1), new(378,8)];
    private static readonly PointF[] MineRoad = [new(298,5), new(304,14), new(321,20), new(346,19), new(362,20), new(378,8)];
    private static readonly PointF[] MineCreek =
        [new(332,-121), new(323,-46), new(329,-22), new(341,-3), new(344,10), new(350,22), new(353,40), new(366,92)];

    private Cell ShimenGround(int x, int y)
    {
        int nx = x + LegacyOrigin.X, ny = y + LegacyOrigin.Y;
        var p = new PointF(nx + .5f, ny + .5f);
        var cell = RelayHillsideGround(nx, ny);
        bool apron = OldApron.Contains(nx, ny);
        if (apron)
        {
            cell.Tree = false;
            cell.Height = 0;
            if (cell.Ground != Surface.Road) cell.Ground = Surface.Square;
        }
        else if (nx >= 281)
        {
            float ridge = Math.Clamp((272 - p.X - p.Y) / 10, 0, 1);
            if (p.X < 294) ridge *= Math.Clamp((p.X - 281) / 13, 0, 1);
            cell.Height = ridge;
            float woods = MathF.Sin(p.X * .16f + p.Y * .07f) + MathF.Cos(p.Y * .19f);
            bool clearing = Ellipse(nx, ny, 315, -51, 18, 12) < 1 ||
                Ellipse(nx, ny, 377, 3, 22, 19) < 1;
            cell.Tree = !clearing && woods > .65f && cell.Variation % 11 < 4;
            if (RoadDistance(p, MineCreek) < 2.6f)
            {
                cell.Ground = Surface.Water;
                cell.Height = 0;
                cell.Tree = false;
            }
            else if (cell.Ground is not (Surface.Road or Surface.Bridge))
                cell.Ground = cell.Variation % 23 == 0 ? Surface.Soil : Surface.Meadow;
        }

        float highlandHeight = Math.Clamp((264 - p.X) / 14, 0, 1);
        if (nx < 264 && ny < -9 && cell.Ground is not (Surface.Water or Surface.Bridge))
        {
            float shoulder = Math.Clamp((-9 - p.Y) / 8, 0, 1);
            cell.Height = Math.Max(cell.Height, highlandHeight * shoulder);
        }
        if (RoadDistance(p, HighlandRoad) < 3.4f && !apron)
        {
            bool wet = cell.Ground is Surface.Water or Surface.Bridge;
            cell.Ground = wet ? Surface.Bridge : nx < 264 ? Surface.Ramp : Surface.Road;
            cell.Height = wet ? 0 : highlandHeight;
            cell.Tree = false;
        }

        bool addedRoad = RoadDistance(p, NorthRoad) < 3.6f || RoadDistance(p, TimberRoad) < 3 ||
            RoadDistance(p, EastRoad) < 3.7f || RoadDistance(p, MineRoad) < 3.5f;
        if (addedRoad && !apron)
        {
            cell.Ground = cell.Ground is Surface.Water or Surface.Bridge ? Surface.Bridge :
                cell.Height > 0 && cell.Height < 1 ? Surface.Ramp : Surface.Road;
            cell.Tree = false;
        }

        if (RoadDistance(new PointF(x + .5f, y + .5f), LegacyRail) < .8f)
        {
            cell.Railroad = true;
            cell.Tree = false;
            if (cell.Ground == Surface.Water) cell.Ground = Surface.Bridge;
        }
        return cell;
    }

    private void GenerateLegacyShimen()
    {
        var bounds = TerrainBounds;
        for (int y = bounds.Top; y < bounds.Bottom; y++)
            for (int x = bounds.Left; x < bounds.Right; x++)
            {
                if (!WithinRadar(x, y)) continue;
                var cell = ShimenGround(x, y);
                if (x >= 0 && y >= 0 && x < WidthCells && y < HeightCells)
                    Cells[y * WidthCells + x] = cell;
                else
                    extension[CellKey(x, y)] = cell;
            }
        coastReady = true;
        EdgeRelayWater();

        // Clear the four deployment yards and the refinery approaches.
        RelayFlat(ShimenCell(280, -13), 12, 9, 0);
        RelayFlat(ShimenCell(313, -55), 19, 12, 1);
        RelayFlat(ShimenCell(317, -64), 13, 15, 1);
        RelayFlat(ShimenCell(377, 0), 22, 12, 0);
        RelayFlat(ShimenCell(322, -24), 13, 7, 0);
        RelayFlat(ShimenCell(316, 14), 12, 10, 0);
        RelayFlat(ShimenCell(311, 25), 11, 10, 0);
        RelayFlat(ShimenCell(326, -1), 3, 3, 0);
        ShimenOre(280, -18, 6, 5, 0);
        ShimenOre(282, 3, 6, 6, 0);
        ShimenOre(311, 25, 7, 6, 0);
        ShimenOre(317, -68, 7, 5, 1);
        ShimenOre(377, 11, 7, 6, 0);
        ShimenOre(374, -12, 7, 5, 0);
        ShimenOre(319, -32, 6, 5, 0);
        ShimenOre(328, 29, 7, 5, 0);

        ShimenHouse("municipal", "站务楼", 302, -14);
        ShimenHouse("shop", "货运库房", 321, -9);
        ShimenHouse("shop", "货运库房", 318, 5);
        ShimenHouse("residence", "北口值班房", 315, -32);
        ShimenHouse("residence", "铁路沿线民房", 335, 8);
        ShimenHouse("residence", "南侧道口值班房", 336, 25);

        var eastBridge = ShimenCell(336, -11);
        var mineBridge = ShimenCell(346, 16);
        Bridges.Add(new Rectangle(eastBridge.X, eastBridge.Y, 9, 8));
        Bridges.Add(new Rectangle(mineBridge.X, mineBridge.Y, 11, 7));

        foreach (var (name, x, y, style) in new[]
        {
            ("石门货场", 308, -7, 5), ("雾脊下山路", 254, 29, 0), ("高地山路", 264, -26, 0),
            ("北坡军路", 303, -37, 2), ("东口货运桥", 340, -10, 5), ("白石矿区", 381, 11, 6)
        })
        {
            var cell = ShimenCell(x, y);
            Label(name, cell.X, cell.Y, style);
        }
    }

}
