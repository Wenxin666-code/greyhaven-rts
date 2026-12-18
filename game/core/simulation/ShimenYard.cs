using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Greyhaven;

public sealed partial class RiverbendMap
{
    // All alignments are in the arrival's ground grid. Only the renderer projects them.
    private static readonly Point YardOrigin = new(268, -76);
    internal static readonly PointF[] MainTrack = RoundBends([
        new(217, -29), new(232, -14), new(248, 4), new(265, .5f), new(338, .5f),
        new(356, 3.5f), new(378, 11.5f), new(405, 21), new(428, 26)
    ]).ToArray();
    private static readonly PointF[] FreightRail = MainTrack
        .Select(p => new PointF(p.X - YardOrigin.X, p.Y - YardOrigin.Y)).ToArray();

    private static readonly PointF[] DispatchRoad = RoundBends([
        new(310, -6.4f), new(301, -6.4f), new(300.5f, -9), new(300.5f, -15.5f),
        new(297, -15.5f), new(289, -17), new(274, -17), new(268, -21), new(258, -21),
        new(244, -19), new(236, -13), new(221, -12), new(199, -16)
    ]).ToArray();
    // Continue the loading lane back along the train, stopping short of the shed.
    // Keep the original bends (and the terrain shared with chapter four) identical.
    internal const float LoadingLaneExtension = 7.4f * Campaign.Tile;
    private static readonly PointF[] FreightConvoy = DispatchRoad.Prepend(new PointF(317.4f, -6.4f))
        .Select(p => new PointF((p.X - YardOrigin.X) * Campaign.Tile, (p.Y - YardOrigin.Y) * Campaign.Tile)).ToArray();

    // The closing shot and the next chapter share the same truck spacing,
    // departures, curve lengths and final instant on the loading lane.
    internal static float FreightTravel(float seconds, int index)
    {
        float delay = index * .12f + (index >= 4 ? .35f : 0);
        float t = Math.Max(0, seconds - 2.2f - delay);
        float rollingTime = t < 1.6f ? t * t / 3.2f : t - .8f;
        float climb = Math.Max(0, t - 5);
        float cruising = climb < 3 ? climb * climb / 6 : climb - 1.5f;
        float offset = (7 - index) * 3.2f + (index < 4 ? 1.25f : 0);
        // The flatbeds need a longer gap through the right-angle platform
        // bends. Close up gradually on the straight before the climb.
        float initial=(7-index)*4.55f;
        offset+=(initial-offset)*(1-Smooth((seconds-10)/8f));
        return (offset + 4.8f * rollingTime + .75f * cruising) * Campaign.Tile;
    }

    // The road leaves the creek bridge, crosses the track squarely, then forks
    // into the motor pool and the loading apron. The camera uses this same alignment.
    private static readonly PointF[] DescentBends = [
        RelayGrid(92, 66), RelayGrid(97, 68), RelayGrid(103, 67),
        new(273, 6), new(273, -3), new(281, -3)
    ];
    internal static readonly PointF MotorPool = new(289, -10), EscortBay = new(285, -9);
    private static readonly IReadOnlyList<PointF> Descent = RoundBends([
        .. DescentBends, new(294, -2), new(300, -6.4f)
    ]);
    private static readonly IReadOnlyList<PointF> MotorAccess = RoundBends([
        new(277, -3), new(283, -3), EscortBay, MotorPool
    ]);
    internal PointF YardOffset => FreightYard ? new(YardOrigin.X * Campaign.Tile, YardOrigin.Y * Campaign.Tile) : PointF.Empty;

    internal static IReadOnlyList<PointF> DepartureRoute()
    {
        var upper = RelayRoads.Single(road => road.Id == "Shimen").Points;
        var route = RoundBends([
            .. upper.Take(3), .. DescentBends, new(283, -3), new(284, -8.75f), EscortBay
        ]).ToList();
        route.Add(MotorPool);
        return route.Select(p => new PointF(p.X * Campaign.Tile, p.Y * Campaign.Tile)).ToArray();
    }

    private static readonly IReadOnlyList<PointF> GarrisonRoad = RoundBends([
        new(240, -61), new(276, -46), new(291, -34), new(342, -34), new(353, -39), new(361, -42),
        new(378, -44), new(392, -51)
    ]);
    private static readonly IReadOnlyList<PointF> MineAccess = RoundBends([
        new(339, -33), new(339, -41), new(345, -44), new(354, -44), new(361, -42)
    ]);
    private static readonly IReadOnlyList<PointF> StationRoad = RoundBends([
        new(300.5f, -15.5f), new(337, -15.5f), new(345, -18), new(350, -17)
    ]);
    private static readonly IReadOnlyList<PointF> DepotRoad = RoundBends([
        new(299, -6), new(299, 6), new(302, 10), new(306, 12), new(307, 15),
        new(308, 29), new(304, 48), new(308, 72)
    ]);
    private static readonly IReadOnlyList<PointF> EastApproach = RoundBends([
        new(339, -20), new(339, -12), new(336, -6), new(336, 8), new(332, 11), new(325, 11)
    ]);

    private static Cell FreightGround(int nx, int ny)
    {
        float x = nx + .5f, y = ny + .5f;
        var p = new PointF(x, y);
        int seed = Hash(nx + 493, ny + 631);
        var cell = new Cell { Variation = seed, Ground = Surface.Meadow };
        float waves = MathF.Sin(x * .19f + y * .11f) + .62f * MathF.Sin(y * .28f - x * .07f);
        float bend = Math.Min(Math.Abs(x - 301), Math.Abs(x - 339));
        float meander = Smooth((bend - 4) / 11);
        float channel = -25 + meander * (1.85f * MathF.Sin((x - 312) * .154f)
            + .68f * MathF.Cos(x * .31f)) - 7 * Smooth((295 - x) / 23) - 9 * Smooth((245 - x) / 22);
        float shoreline = Math.Abs(y - channel) - 3.5f - meander *
            (.42f * waves + 3.4f * Smooth((Math.Abs(x - 320) - 42) / 22));
        if (bend < 3 && ny is >= -30 and < -20)
        {
            cell.Ground = Surface.Bridge;
            return cell;
        }
        if (shoreline < 0)
        {
            cell.Ground = Surface.Water;
            return cell;
        }

        float railDistance = y is > -32 and < 29 ? RoadDistance(p, MainTrack) : float.MaxValue;
        float descentDistance = x < 303 && y > -11 ? RoadDistance(p, Descent) : float.MaxValue;
        bool climb = x <= 312 && y < -4 && RoadDistance(p, DispatchRoad) < 1.78f;
        bool road = climb || bend < 3 && y is >= -35 and <= -15 ||
            Math.Abs(x - 301) < 2 && y < -32 && (y > -46 || y < -52) ||
            y is < -29 and > -65 && (RoadDistance(p, GarrisonRoad) < 1.84f || RoadDistance(p, MineAccess) < 1.82f) ||
            y is < -12 and > -21 && RoadDistance(p, StationRoad) < 1.84f ||
            descentDistance < 1.9f ||
            x is > 275 and < 292 && RoadDistance(p, MotorAccess) < 1.65f ||
            x is >= 296 and <= 312 && RoadDistance(p, DepotRoad) < 1.8f ||
            x is >= 322 and <= 343 && RoadDistance(p, EastApproach) < 1.88f;
        bool camp = x is > 284 and < 362 && y is >= -58 and < -31;
        bool field = x is >= 275 and <= 345 && y is > -20 and < 23;
        bool pad = (Math.Abs(x - 301) < 5 || Math.Abs(x - 341) < 5) && y is >= -52 and < -43 ||
            x is > 307 and < 330 && y is > 5 and < 14;
        float west = 1.1f * (Smooth((282 - x) / 10) + Smooth((269 - x) / 11));
        float bluff = Math.Max(Math.Max(-y - 59, y - 26), Math.Abs(x - 320) - 44);
        float hill = Smooth((bluff + 4 * waves + 1) / 13);
        float forest = MathF.Cos(x * .22f - y * .07f) + MathF.Sin(y * .17f + x * .093f) + waves * .43f;
        float bank = Smooth((shoreline - .85f) / 6);
        cell.Height = !field && !camp ? bank * hill * (1.8f + .55f * waves) : 0;
        if (x < 283 && y < -7 && y > channel)
            cell.Height = west * bank + (climb ? 0 : .9f * hill * Smooth((Math.Abs(y + 19) - 4) / 6));
        if (road)
        {
            cell.Height = climb ? west : y < -58 ? 1.45f * Smooth((-y - 58) / 15) :
                y > 23 ? 1.25f * Smooth((y - 23) / 19) : x > 363 ? Smooth((x - 363) / 12) : 0;
            cell.Ground = cell.Height is > .04f and < 2.16f ? Surface.Ramp : Surface.Road;
        }
        else if (shoreline < 1.45f + .36f * waves)
            cell.Ground = Surface.Sand;
        else if (shoreline < 3.1f && forest > .4f)
            cell.Ground = Surface.Marsh;
        else if (pad)
            cell.Ground = Surface.Square;
        else
        {
            bool fringe = !camp && !field || y < -39 && x is > 312 and < 329 ||
                x is > 316 and < 329 && y is > -34 and < -17 || x > 342 && y > -13;
            if (hill > .54f && forest + .57f * waves < -.22f && !camp && !field)
            {
                cell.Ground = Surface.Rock;
                if (hill > .77f && shoreline > 5 && forest < -.88f &&
                    RoadDistance(p, DispatchRoad) > 3.9f && railDistance > 3.2f &&
                    descentDistance > 3.4f && Math.Abs(x - 301) > 4)
                {
                    cell.Cliff = true;
                    cell.Height = Math.Max(1.8f, MathF.Round(cell.Height + .85f));
                }
            }
            else if (fringe && forest + .75f * hill > -.3f && seed % 11 < 5)
                cell.Tree = true;
            else if (seed % 59 == 0 || x is > 278 and < 294 && y is > -14 and < -5 && forest > .9f)
                cell.Ground = Surface.Soil;
        }
        if (descentDistance < 4.5f && !road)
        {
            cell.Height *= Smooth((descentDistance - 2) / 2.5f);
            if (descentDistance < 2.7f) cell.Tree = false;
        }
        if (railDistance < 3.2f)
        {
            cell.Height *= Smooth((railDistance - 1.55f) / 1.65f);
            // Keep foreground crowns and track ballast apart in isometric projection.
            if (railDistance < 2.95f) cell.Tree = false;
            if (railDistance < 1.65f)
            {
                cell.Railroad = railDistance <= .78f;
                cell.Tree = cell.Cliff = false;
                if (road) cell.Ground = Surface.Road;
                else if (cell.Ground == Surface.Rock) cell.Ground = Surface.Soil;
            }
        }
        return cell;
    }

    private void GenerateShimen()
    {
        InstallFreightTerminal();
        var bounds = TerrainBounds;
        for (int y = bounds.Top; y < bounds.Bottom; y++)
        for (int x = bounds.Left; x < bounds.Right; x++)
        {
            if (!WithinRadar(x, y)) continue;
            var cell = ShimenApproachGround(x + YardOrigin.X, y + YardOrigin.Y);
            if (x >= 0 && y >= 0 && x < WidthCells && y < HeightCells)
                Cells[y * WidthCells + x] = cell;
            else extension[CellKey(x, y)] = cell;
        }
        coastReady = true;
        FinishFreightGround();
        ShimenHouse("warehouse", "货运库房", FreightHall.X, FreightHall.Y);
    }

    private void PlaceFreightOre()
    {
        ShimenOre(279, -7, 7, 5, 0);
        ShimenOre(311, 18, 7, 5, 0);
        ShimenOre(287, -51, 7, 5, 0);
        ShimenOre(356, -49, 7, 5, 0);
        ShimenOre(279, -22, 6, 5, 0);
        ShimenOre(283, -36, 6, 5, 0);
        ShimenOre(355, -15, 6, 5, 0);
        ShimenOre(358, -34, 6, 5, 0);
    }

    internal static readonly Point FreightHall = new(305, -10);

    private void FinishFreightGround()
    {
        foreach (int x in new[] { 298, 336 })
        {
            var corner = FreightYard ? ShimenCell(x, -30) : new Point(x, -30);
            Bridges.Add(new Rectangle(corner, new Size(6, 10)));
        }
        PaveShimenApron();
        PlaceFreightOre();
    }
}
