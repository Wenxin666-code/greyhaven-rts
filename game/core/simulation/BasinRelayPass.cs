using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Greyhaven;

public sealed partial class RiverbendMap
{
    // Both chapters render this hillside in the same projected orientation.
    private const int PassOffsetX = 187;
    private const int PassOffsetY = -159;
    private static readonly Rectangle PassExtent = Rectangle.FromLTRB(256, 71, 365, 167);

    internal static PointF BasinExitView => PortPoint(303, 111);
    internal static PointF RelayEntryView => PortPoint(303 - PassOffsetX, 111 - PassOffsetY);

    private static readonly IReadOnlyList<PointF> PassRoad = RoundBends(new PointF[]
    {
        new(273, 140), new(283, 137), new(292, 132), new(299, 125),
        new(303, 117), new(303, 110), new(300, 102), new(298, 94), new(300, 82)
    });

    private static readonly IReadOnlyList<PointF> PassCreek = RoundBends(new PointF[]
    {
        new(351, 82), new(342, 87), new(334, 91), new(325, 94), new(316, 99), new(313, 106),
        new(304, 111), new(295, 111), new(289, 116), new(283, 125), new(274, 131), new(264, 135)
    });

    private static readonly IReadOnlyList<PointF> PassSlope = RoundBends(new PointF[]
    {
        new(309, 131), new(318, 124), new(326, 116), new(337, 109)
    });

    private static readonly Lazy<PointF[]> PassValleyRail = new(() =>
        BasinRail.Where(p => p.X > 255 && p.Y > 100 && p.X + p.Y > 405).ToArray());

    // The rail fringe is visible at the foot of the mountain on both maps.
    private static readonly Lazy<PointF[]> PassTrack = new(() =>
    {
        const float left = -180 + PassOffsetX - PassOffsetY;
        const float bottom = 420 + PassOffsetX + PassOffsetY;
        var exit = PassValleyRail.Value;
        var points = new List<PointF>();
        for (int i = 1; i < exit.Length; i++)
        {
            var a = exit[i - 1];
            var b = exit[i];
            if (b.X - b.Y < left || a.X + a.Y > bottom) continue;
            float start = a.X - a.Y >= left ? 0 : (left - a.X + a.Y) / (b.X - b.Y - a.X + a.Y);
            float end = b.X + b.Y <= bottom ? 1 : (bottom - a.X - a.Y) / (b.X + b.Y - a.X - a.Y);
            if (start > end) continue;
            PointF At(float t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
            if (points.Count == 0) points.Add(At(start));
            points.Add(At(end));
        }
        return points.ToArray();
    });

    private static readonly Lazy<HashSet<long>> PassRailBed = new(() =>
    {
        var cells = new HashSet<long>();
        Trace(cells, BasinRail, 2.15f);
        return cells;
    });

    internal static IReadOnlyList<PointF> RelayApproachRail => RelayApproachTrack.Value;
    private static readonly Lazy<PointF[]> RelayApproachTrack = new(() => PassTrack.Value
        .Select(p => new PointF(p.X - PassOffsetX, p.Y - PassOffsetY)).ToArray());

    private static float PassDistance(PointF cell, IReadOnlyList<PointF> path)
    {
        float distance = float.MaxValue;
        for (int i = 1; i < path.Count; i++)
            distance = Math.Min(distance, RelaySegment(cell, path[i - 1], path[i], out _));
        return distance;
    }

    private static bool IsBasinPassCell(int x, int y) => PassExtent.Contains(x, y);

    private static Cell BlendPassShoulder(float distance, float mottling, Cell shaped, Cell native)
    {
        const float shoulderWidth = 8;
        if (distance <= 0) return shaped;
        if (distance >= shoulderWidth) return native;

        float blend = Smooth(distance / shoulderWidth);
        float height = shaped.Height + (native.Height - shaped.Height) * blend;
        var surface = blend >= .54f + mottling * .13f ? native : shaped;
        surface.Height = height;
        if (native.Cliff && surface == shaped && blend > .17f + mottling * .075f)
        {
            // Let scree and exposed rock break up the transition into the cliff.
            surface.Ground = blend > .35f ? Surface.Rock : Surface.Soil;
            surface.Tree = false;
        }
        return surface;
    }

    private static float Smooth(float value)
    {
        float t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static Cell BasinPassGround(int x, int y, Cell native)
    {
        var cell = new PointF(x + .5f, y + .5f);
        int seed = Hash(x + 761, y + 129);
        bool rail = PassRailBed.Value.Contains(CellKey(x, y));
        float road = PassDistance(cell, PassRoad);
        float creek = PassDistance(cell, PassCreek);
        float railGap = PassDistance(cell, PassValleyRail.Value);
        float contour = MathF.Sin(cell.X * .14f + cell.Y * .19f) + .52f * MathF.Sin(cell.X * .31f - cell.Y * .22f);
        float valleyEdge = Math.Min(road - (11 + contour * 1.45f),
            Math.Min(creek - (5.5f + contour * .72f), railGap - (8.5f + contour * .87f)));
        float roadRise = .86f * Smooth((128 - cell.Y) / 28) * Smooth((cell.Y - 82) / 12);
        if (rail) return new Cell { Ground = Surface.Square, Railroad = true, Variation = seed };
        if (road < 2.4f)
            return new Cell { Ground = creek < .9f ? Surface.Bridge : roadRise > .08f ? Surface.Ramp : Surface.Road,
                Height = roadRise, Variation = seed };

        float slopeDistance = PassDistance(cell, PassSlope);
        float hill = 3.05f * Smooth(1 - slopeDistance / 21) * Smooth((cell.X - 305) / 16);
        float spacing = Smooth((road - 2.4f) / 7) * Smooth((railGap - 2.2f) / 8);
        float height = (roadRise + hill * spacing) * Smooth((railGap - 2.15f) / 4.8f);
        height -= .24f * Smooth(1 - creek / 2.8f) * Smooth((road - 2.4f) / 2);

        bool exposed = hill > 1.1f && slopeDistance < 11 + 1.8f * MathF.Sin(cell.Y * .27f) && spacing > .55f;
        float treeLine = (float)Math.Min(Ellipse(x, y, 292, 107, 15, 17), Ellipse(x, y, 321, 107, 15, 14));
        bool grove = treeLine < 1 && road > 3.7f && railGap > 4.5f && creek > 2.1f && !exposed;
        float shoulderWidth = 2.81f + .28f * MathF.Sin(cell.Y * .43f + cell.X * .19f);
        var ground = creek < .9f ? Surface.Water : creek < 1.65f ? Surface.Marsh : exposed ? Surface.Rock :
            railGap < 3.5f || road < shoulderWidth || seed % 41 == 0 ? Surface.Soil : Surface.Meadow;
        var shaped = new Cell { Ground = ground, Height = height, Tree = grove && seed % 13 < (treeLine < .64f ? 4 : 2), Variation = seed };
        return BlendPassShoulder(valleyEdge, contour, shaped, native);
    }

    internal static Point RelayPassCell(int basinX, int basinY) => new(basinX - PassOffsetX, basinY - PassOffsetY);
    private static bool IsRelayPassCell(int x, int y) => PassExtent.Contains(x + PassOffsetX, y + PassOffsetY);
    private static Cell RelayPassGround(int x, int y, Cell native) => BasinPassGround(x + PassOffsetX, y + PassOffsetY, native);
    internal bool UsesSmoothPassSurface(int x, int y) => IsHighland ? true : IsShimen
        ? (!LegacyShimen || x + ShimenOrigin.X >= 281 || y + ShimenOrigin.Y < -9)
        : IsBasin ? IsBasinPassCell(x, y)
        : IsRelay && IsRelayPassCell(x, y) ||
          (IsRelay || IsShimenArrival) && (x - y >= 240 || x - y > 92 && x + y is > 200 and < 320);
}
