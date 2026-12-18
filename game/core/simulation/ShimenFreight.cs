using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Greyhaven;

public sealed partial class RiverbendMap
{
    // Authored once in the continuous coordinates of the chapter-four arrival.
    // The train and machinery are scenery, so no extra faction units enter the save.
    internal readonly record struct YardProp(string Sprite, PointF Anchor, int Span, int? Side = null)
    {
        internal string Shadow { get; } = Sprite + "-shadow.png";
    }
    internal YardProp[] YardProps { get; private set; } = [];
    internal RectangleF[] YardBarriers { get; private set; } = [];
    internal PointF[][] Sidings { get; private set; } = [];

    // Use the very same slab joints, access road and ballasted rail bed in both shots.
    private void PaveShimenApron()
    {
        for (int y = ShimenApron.Top; y < ShimenApron.Bottom; ++y)
        for (int x = ShimenApron.Left; x < ShimenApron.Right; ++x)
        {
            var local = IsShimen ? ShimenCell(x, y) : new Point(x, y);
            var cell = At(local.X, local.Y);
            var center = new PointF(local.X + .5f, local.Y + .5f);
            cell.Tree = cell.Cliff = false;
            cell.Height = 0;
            cell.Variation = Hash(x + 493, y + 631);
            cell.Railroad = y == 0 || Sidings.Any(line => RoadDistance(center, line) < .74f);
            bool truckLane = y is >= -8 and <= -6 || x is >= 299 and <= 301 && y <= -7;
            bool crossing = x is >= 297 and < 301 && y > -6;
            cell.Ground = truckLane || crossing ? Surface.Road : Surface.Square;
        }
    }

    private void InstallFreightTerminal()
    {
        PointF Grid(float x, float y) => IsShimen ? new(x - ShimenOrigin.X, y - ShimenOrigin.Y) : new(x, y);
        PointF WorldPoint(float x, float y)
        {
            var p = new PointF(x * Campaign.Tile, y * Campaign.Tile);
            return IsShimen ? FromShimenArrival(p) : p;
        }

        var props = new List<YardProp>();
        var barriers = new List<RectangleF>();
        void Reserve(float x, float y, float width, float depth)
        {
            var corner = WorldPoint(x - width * .5f, y - depth * .5f);
            barriers.Add(new RectangleF(corner.X, corner.Y, width * Campaign.Tile, depth * Campaign.Tile));
        }
        void Stack(string sprite, float x, float y)
        {
            props.Add(new(sprite, WorldPoint(x, y), 7));
            Reserve(x, y, 5, 2);
        }
        void Portal(float x, float y)
        {
            props.Add(new("shimen-gantry", WorldPoint(x, y), 10, 3));
            Reserve(x, y - 3, 3, .8f);
            Reserve(x, y + 3, 3, .8f);
        }

        Reserve(314.95f, -3.5f, 14.55f, 1.55f);
        Reserve(330.85f, .5f, 7.1f, 1.55f);
        // Gate arms are raised. Only the masonry abutments obstruct traffic.
        props.Add(new("shimen-gate", WorldPoint(293.5f, -16.15f), 8, 3));
        Reserve(293.5f, -18.83f, .87f, 1.62f);
        Reserve(293.5f, -13.47f, .87f, 1.62f);
        Portal(315.5f, -1.5f);
        props.Add(new("shimen-shelter", WorldPoint(321.5f, -7), 7, 3));
        Reserve(321.5f, -7, 5, 2);
        Stack("shimen-containers", 305.5f, 3);
        Stack("shimen-pallets", 311.5f, 3);
        Stack("shimen-outbound", 322.5f, 3);
        YardBarriers = barriers.ToArray();
        YardProps = props.OrderBy(prop => prop.Anchor.X + prop.Anchor.Y).ToArray();

        Sidings = [
            [Grid(296, .5f), Grid(298, .16f), Grid(304, -3.16f), Grid(306, -3.5f),
                Grid(320, -3.5f), Grid(322, -3.16f), Grid(328, .16f), Grid(330, .5f)]
        ];
    }
}
