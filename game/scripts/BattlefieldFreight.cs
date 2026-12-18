using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Greyhaven;
using Point = System.Drawing.PointF;

public partial class BattlefieldView
{
    private FreightSprites freightSprites;
    private ShimenSequence dispatchShot;
    private RiverbendMap.Grade departureTrack;

    internal Point DepartureFocus(float seconds) => OutboundWagon(seconds, 1).Position;
    private BasinFreight.Car OutboundWagon(float seconds, int index)
    {
        // Follow the actual turnout into the main line. Measure the arc length for
        // each car separately so the rear of the train stays on the loading track.
        var siding = World.River.Sidings[0];
        departureTrack ??= new RiverbendMap.Grade(siding.Reverse().Skip(3)
            .Concat(World.River.ShimenBattleRail.Reverse().Where(p => p.X < siding[0].X))
            .Select(cell => new Point(cell.X * Campaign.Tile, cell.Y * Campaign.Tile)));
        float run = Math.Max(0, seconds - 1);
        float distance = 14 + (run < 2 ? .78f * run * run : 3.12f * (run-1)) - index * 3.7f;
        Point front = departureTrack.Sample(distance+1.32f), rear = departureTrack.Sample(distance-1.32f);
        float body = Campaign.Dist(front, rear);
        return new(new Point((front.X+rear.X)*.5f, (front.Y+rear.Y)*.5f),
            new Point((front.X-rear.X)/body, (front.Y-rear.Y)/body));
    }
    private readonly HashSet<Piece> dispatchHidden = new();

    internal void SetDispatchShot(ShimenSequence scene)
    {
        if (!scene.DispatchShot)
        {
            if (scene.Departing && dispatchHidden.Count == 0)
                foreach (var unit in World.Units.Where(scene.IsTruck)) dispatchHidden.Add(unit);
            return;
        }
        if (dispatchShot == scene) return;
        dispatchShot = scene;
        dispatchHidden.Clear();
        if (!scene.AtCrossing)
            foreach (var unit in World.Units.Where(scene.OccupiesLane)) dispatchHidden.Add(unit);
    }

    private void DrawBasinFreight(BasinFreight train) =>
        DrawFreight(new[] { train.Engine, train.Wagon(0), train.Wagon(1) }, train.Loads, train.Speed);

    // The road and creek meet at (96, 67.6) on both sides of the chapter boundary.
    private void DrawDescentBridge()
    {
        Vector2 At(float along, float side)
        {
            var p = RiverbendMap.RelayGrid(96 + along, 67.6f + .4f * along + side);
            return Screen(new Point(p.X * Campaign.Tile, p.Y * Campaign.Tile));
        }
        if (!Area.Grow(200 * Zoom).HasPoint(At(0, 0))) return;
        const float reach = 1.3f, half = 1.42f;
        DrawLine(At(-reach, half), At(reach, half), new Color("#252a28"), 12 * Zoom, true);
        DrawColoredPolygon([At(-reach, -half), At(reach, -half), At(reach, half), At(-reach, half)], new Color("#77746b99"));
        for (int i = -6; i <= 6; i++)
            DrawLine(At(i * .2f, -half), At(i * .2f, half), new Color("#423e3755"), Zoom, true);
        for (int i = -2; i <= 2; i++)
            DrawLine(At(i * .53f - .14f, 0), At(i * .53f + .14f, 0), new Color("#c7b88a"), 1.4f * Zoom, true);
        var lift = Vector2.Up * 6 * Zoom;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float edge = half * sign;
            var a = At(-reach, edge);
            var b = At(reach, edge);
            DrawLine(a, b, new Color("#353b37"), 6 * Zoom, true);
            DrawLine(a + .23f * lift, b + .23f * lift, new Color("#aaa48d"), 2 * Zoom, true);
            for (int i = -3; i <= 3; i++)
            {
                var post = At(reach * i / 3, edge);
                DrawLine(post, post + lift, new Color("#393b34"), 3 * Zoom);
                if (Math.Abs(i) == 3)
                    DrawLine(post + lift * .5f, post + lift * 1.3f, new Color("#ceb165"), 4 * Zoom);
            }
            DrawLine(a + lift, b + lift, new Color("#c2bda4"), 1.65f * Zoom, true);
        }
    }

    private void DrawWestCrossing()
    {
        var offset = World.River.YardOffset;
        Vector2 At(float x, float y) =>
            Screen(new Point((273 + x) * Campaign.Tile - offset.X, (.5f + y) * Campaign.Tile - offset.Y));
        if (!Area.Grow(140 * Zoom).HasPoint(At(0, 0))) return;
        // Timber infill flush with the pavement. Keep both rails visible right through it.
        for (int i = -3; i <= 3; i++)
        {
            float y = i * .25f;
            DrawLine(At(-2, y), At(2, y), new Color(i % 2 == 0 ? "#776c59" : "#675c4c"), 4.6f * Zoom, true);
        }
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float y = sign * .45f;
            DrawLine(At(-2, y), At(2, y), new Color("#352f2a"), 4 * Zoom, true);
            DrawLine(At(-2, y), At(2, y), new Color("#d7cbb4"), 1.45f * Zoom, true);
            DrawLine(At(-1.68f, sign * 1.32f), At(1.68f, sign * 1.32f), new Color("#cdc5a6"), 2 * Zoom, true);
        }
    }

    private void DrawApronMarkings()
    {
        if (Zoom < .48f) return;
        Vector2 At(float x, float y)
        {
            var p = new Point(x * Campaign.Tile, y * Campaign.Tile);
            return Screen(World.ShimenMission ? World.River.FromShimenArrival(p) : p);
        }
        if (!Area.Grow(750 * Zoom).HasPoint(At(305, -4))) return;
        var worn = new Color("#d8cfaa97");
        var ochre = new Color("#dcb45bb8");
        void Line(float x, float y, float u, float v, Color color, float width = 1.2f)
            => DrawLine(At(x, y), At(u, v), color, width * Zoom, true);
        Line(303, -4.57f, 322, -4.57f, new Color("#393b34"), 6);
        Line(303, -4.76f, 322, -4.76f, new Color("#c9c5b2"), 2.6f);
        for (float x = 303; x < 322; x += 1.25f)
            Line(x, -4.95f, x + .78f, -4.95f, ochre, 1.7f);
        foreach (int x in new[] { 306, 310, 317, 326 })
        {
            Line(x-1, -5.5f, x+1, -5.5f, ochre);
            for (int edge = -1; edge <= 1; edge += 2)
                Line(x+edge, -5.5f, x+edge, -8, ochre);
        }
        foreach (float lane in new[] { -4.5f, 1.5f })
        {
            Line(311, lane, 319, lane, new Color("#3b3935bd"), 3.8f);
            Line(311, lane, 319, lane, worn);
        }
    }

    private Rect2 YardBox(RiverbendMap.YardProp prop)
    {
        float k = prop.Span * Campaign.Tile * Axis * Zoom / 224;
        return new Rect2(Screen(prop.Anchor) - new Vector2(160, 220) * k, Vector2.One * (320 * k));
    }

    private void DrawYardShadows()
    {
        // The ground receives shadows before rolling stock, units or elevated trusses.
        foreach (var prop in World.River.YardProps)
        {
            if (InShot(prop.Anchor)) DrawTextureRect(art.Static(prop.Shadow), YardBox(prop), false);
            if (dispatchShot != null && prop.Sprite == "shimen-gate") DrawGateHalf(prop, near: false);
        }
        foreach (var (unit, at) in visibleUnits)
            if (unit.Alive && unit.T.Key == "warehouse")
                DrawTextureRect(art.Static("warehouse-shadow.png"), BuildingBox(unit, at), false);
    }

    private void DrawYardProp(RiverbendMap.YardProp prop)
    {
        if (dispatchShot != null && prop.Sprite == "shimen-gate") return;
        if (InShot(prop.Anchor))
            DrawTextureRect(art.YardTexture(prop.Sprite, prop.Side), YardBox(prop), false);
    }

    private void DrawGateHalf(RiverbendMap.YardProp prop, bool near)
    {
        if (!InShot(prop.Anchor)) return;
        // Raised posts are separate silhouettes on either side of the texture.
        // In this projection the left post stands in front of the traffic.
        var tex = art.YardTexture(prop.Sprite, prop.Side);
        var box = YardBox(prop);
        var half = new Vector2(.5f, 1);
        var offset = near ? Vector2.Zero : new Vector2(.5f, 0);
        DrawTextureRectRegion(tex, new Rect2(box.Position + box.Size * offset, box.Size * half),
            new Rect2(tex.GetSize() * offset, tex.GetSize() * half));
    }

    private void DrawShimenFreight()
    {
        bool terminal = World.River.YardProps.Length > 0;
        Point Local(Point p) => World.ShimenMission ? World.River.FromShimenArrival(p) : p;
        var engine = Local(terminal ? RiverbendMap.PortPoint(320, -4) : RiverbendMap.ShimenEngine);
        bool outbound = terminal && HighlandScene is { Departing: true } && World.ShimenMission;
        if (outbound)
        {
            float seconds = (HighlandScene.Elapsed - HighlandSequence.YardAt)*.78f;
            var train = Enumerable.Range(0,4).Select(i => OutboundWagon(seconds, i)).ToArray();
            DrawFreight(train, 3, Math.Clamp(seconds-1,0,2) * 1.56f * Campaign.Tile);
            return; // The main line has been cleared for the departing train.
        }
        var cars = Enumerable.Range(0, terminal ? 4 : 3).Select(index => new BasinFreight.Car(
            new Point(engine.X - index * 3.7f * Campaign.Tile, engine.Y), new Point(1, 0))).ToArray();
        DrawFreight(cars, dispatchShot == null ? 2 : 0, 0);
        if (terminal)
            DrawFreight([new(Local(RiverbendMap.PortPoint(332.2f, 0)), new(1, 0)),
                         new(Local(RiverbendMap.PortPoint(328.5f, 0)), new(1, 0))], 0, 0, siding: true);
    }

    private void DrawFreight(BasinFreight.Car[] cars, int loads, float speed, bool siding = false)
    {
        bool Visible(BasinFreight.Car car) => speed > 0
            ? Area.Grow(105).HasPoint(Screen(car.Position))
            : InShot(car.Position);
        var onCamera = cars.Select(Visible).ToArray();
        if (!onCamera.Any(value => value)) return;
        for (int i = 0; i < cars.Length; i++)
            if (onCamera[i]) DrawFreightShadow(cars[i]);
        for (int i = 0; i < cars.Length - 1; i++)
            if (onCamera[i] || onCamera[i + 1])
                DrawLine(Screen(FreightPoint(cars[i], -1.48f, 0), .20f),
                    Screen(FreightPoint(cars[i + 1], 1.48f, 0), .20f), new Color("#302e28"), 2.2f * Zoom);
        foreach (int i in Enumerable.Range(0, cars.Length).OrderBy(i => cars[i].Position.X + cars[i].Position.Y))
        {
            if (!onCamera[i]) continue;
            var car = cars[i];
            var at = Screen(car.Position);
            var heading = Screen(FreightPoint(car, 1, 0)) - at;
            int cargo = siding ? 0 : i == 0 ? -1 : loads >= i ? i : 0;
            var frame = freightSprites.At(heading, Zoom, cargo);
            DrawSetTransform(at, frame.Turn, Vector2.One);
            DrawTextureRectRegion(frame.Body, frame.Destination, frame.Source);
            if (frame.Paint != null) DrawTextureRectRegion(frame.Paint, frame.Destination, frame.Source, BattleArt.Faction(0));
            DrawSetTransform(Vector2.Zero);
        }
        if (speed < 4 || !onCamera[0]) return;
        var engine = cars[0];
        var exhaust = Screen(FreightPoint(engine, -.64f, 0), 1.3f);
        var forward = (Screen(FreightPoint(engine, 1, 0)) - Screen(engine.Position)).Normalized();
        for (int i = 0; i < 8; i++)
        {
            float age = (World.VisualTime * .72f + i / 8f) % 1;
            var position = exhaust - forward * (14 + speed * .25f) * age * Zoom - Vector2.Down * age * 18 * Zoom;
            DrawCircle(position, (1.4f + age * 4.7f) * Zoom, new Color("#a49f91", .23f * (1 - age)));
        }
    }

    private void DrawFreightShadow(BasinFreight.Car car)
    {
        Vector2 At(float along, float across) => Screen(FreightPoint(car, along, across));
        var shadow = new[] { At(-1.67f, -.61f), At(1.67f, -.61f), At(1.67f, .61f), At(-1.67f, .61f) };
        DrawColoredPolygon(shadow.Select(point => point + new Vector2(4, 3) * Zoom).ToArray(), new Color("#11191432"));
        DrawColoredPolygon(shadow, new Color("#15191457"));
    }

    private static Point FreightPoint(BasinFreight.Car car, float along, float across) =>
        new(car.Position.X + Campaign.Tile * (car.Direction.X * along - car.Direction.Y * across),
            car.Position.Y + Campaign.Tile * (car.Direction.Y * along + car.Direction.X * across));

}
