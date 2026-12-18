using Greyhaven;
using System;
using System.Linq;
using Rect = System.Drawing.RectangleF;
using Point = System.Drawing.PointF;

internal sealed class ShimenSequence : ChapterSequence
{
    private enum Stage { Opening, Battle, Closing, Result }
    private const string Liang = "无线电 · 梁绍 / 铁轨运输卫队";
    private const string Lu = "无线电 · 陆峥 / 北线驻防军";
    private const string Gu = "无线电 · 顾岚 / 白石矿务警卫队";
    private const float OpeningSeconds = 26.5f;
    private const float ClosingSeconds = 21.5f;

    private RiverbendMap Map => world.River;
    private Point Station => Map.FreightYard ? Map.FromShimenArrival(RiverbendMap.ShimenRailView) : Map.ShimenWorld(304, -5);
    internal const int ConvoySize = 8;
    private bool LongColumn => trucks?.Length == ConvoySize;
    internal bool DispatchShot => (Departing || Complete) && trucks != null && elapsed >= .65f;
    internal const float DispatchEnd=24;
    private const float CrossingAt=20.2f;
    internal bool AtCrossing => LongColumn && DispatchShot && elapsed>=CrossingAt;
    internal float ClosingShade => !Departing ? 0 : Math.Clamp(Math.Max(
        Math.Min(elapsed/.52f,(1.36f-elapsed)/.56f),
        LongColumn ? 1-Math.Abs(elapsed-CrossingAt)/.46f : 0),0,1);
    internal ReadOnlySpan<Piece> FreightColumn => trucks;
    internal Point ApproachPoint(RiverbendMap hill,int index) =>
        hill.HillApproach.Sample(RiverbendMap.FreightTravel(Math.Min(DispatchEnd,elapsed),index)/Campaign.Tile);
    internal static Point ApproachCenter(RiverbendMap hill,float seconds) =>
        hill.HillApproach.Sample((RiverbendMap.FreightTravel(seconds,3)+RiverbendMap.FreightTravel(seconds,4))/(2*Campaign.Tile));
    internal const float ApproachZoom=1.13f;
    internal int FreightIndex(Piece unit) => trucks == null ? -1 : Array.IndexOf(trucks,unit);
    internal bool IsTruck(Piece unit) => FreightIndex(unit) >= 0;

    // Resolve the entire swept lane once, at the cut to the loaded yard. Keep
    // the same scenery for the whole shot, even while trucks are off camera.
    internal bool OccupiesLane(Piece unit)
    {
        if (IsTruck(unit)) return false;
        if (unit.Side < 0 && unit.T.Key == "miner") return true;
        var body = unit.T.Building ? Campaign.Footprint(unit.T, unit.P) : new Rect(unit.P, default);
        float margin = UnitGroundMetric.Radius("miner") + .12f * Campaign.Tile + unit.T.TrafficRadius;
        body.Inflate(margin, margin);
        var route = Map.ShimenConvoyRoute;
        for (int i = 1; i < route.Length; i++)
        {
            var a = route[i - 1];
            var b = route[i];
            float enter = 0, exit = 1;
            if (Crosses(a.X, b.X - a.X, body.Left, body.Right, ref enter, ref exit) &&
                Crosses(a.Y, b.Y - a.Y, body.Top, body.Bottom, ref enter, ref exit)) return true;
        }
        return false;

        static bool Crosses(float origin, float delta, float min, float max, ref float enter, ref float exit)
        {
            if (Math.Abs(delta) < .001f) return origin >= min && origin <= max;
            float a = (min - origin) / delta, b = (max - origin) / delta;
            enter = Math.Max(enter, Math.Min(a, b));
            exit = Math.Min(exit, Math.Max(a, b));
            return enter <= exit;
        }
    }

    // Distances follow the centreline, including both turns out of the terminal.
    // Only the clock and the existing truck array are saved. Old two-truck
    // checkpoints resume at their original offset on the shorter loading lane.
    private float ConvoyTravel(float seconds, int index)
    {
        if (LongColumn) return RiverbendMap.FreightTravel(seconds, index);
        float rolling = Math.Max(0, seconds - 2.1f);
        if (!Map.FreightYard) return rolling * 103 + (1 - index) * 78;
        float run = Math.Max(0, seconds - 13);
        return RiverbendMap.LoadingLaneExtension + (1 - index) * 4 * Campaign.Tile + rolling * 126 + 5 * run * run;
    }
    private Point NorthMouth => Map.FreightYard ? Map.ShimenWorld(301, -25) : Map.LegacyShimen ? Map.ShimenWorld(303, -25) : Map.ShimenWorld(314, -42);
    private Point NorthCamp => Map.FreightYard ? Map.ShimenWorld(301, -47) : Map.LegacyShimen ? Map.ShimenWorld(309, -43) : Map.ShimenWorld(336, -60);
    private Point EastCrossing => Map.FreightYard ? Map.ShimenWorld(339, -24) : Map.LegacyShimen ? Map.ShimenWorld(339, -7) : Map.ShimenWorld(344, -12);
    private Point EastCamp => Map.FreightYard ? Map.ShimenWorld(341, -47) : Map.LegacyShimen ? Map.ShimenWorld(360, -4) : Map.ShimenWorld(364, -37);
    private Point HighlandPass => LongColumn ? Map.ShimenWorld(249, -21) :
        Map.FreightYard ? Map.ShimenWorld(260, -21) : Map.LegacyShimen ? Map.ShimenWorld(256, -19) : Map.ShimenWorld(247, -13);

    private static readonly (string Speaker, string Caption)[] ClosingLines =
    [
        (Liang, "行，这回算你们靠谱。北线和白石退回去了，货场保住了，盆地来的补给马上安排卸车。"),
        (Liang, "说好的高地维修器材、油料和给养都在这几辆车上，我派车队替你们押到高地签收。货送到，咱们的账就两清了。"),
        (Speaker, "收到。指挥官，物资已经上路，咱们立刻动身去雾脊高地。修好旧发射台，把原始记录发给沿岸各站，贺峻那套谎话就彻底圆不上了。")
    ];

    private readonly Campaign world;
    private readonly Piece commandVehicle;
    private Stage stage;
    private float elapsed;
    private Point closingFrom;
    private Piece[] trucks;

    internal ShimenSequence(Campaign world)
    {
        this.world = world;
        commandVehicle = world.Live(0).First(unit => unit.T.Key == "mcv");
    }

    internal override bool Opening => stage == Stage.Opening;
    internal override bool Departing => stage == Stage.Closing;
    internal override bool Complete => stage == Stage.Result;
    internal override bool CanTakeCommand => Opening && elapsed >= OpeningSeconds;
    internal override Piece CommandVehicle => commandVehicle;
    internal override Point OpeningPanTarget => NorthCamp;
    internal override float Fog => 0;
    internal float Elapsed => elapsed;
    internal bool Overview => Opening && !Map.LegacyShimen && elapsed >= 23;
    internal float CameraZoom => LongColumn && DispatchShot
        ? AtCrossing ? ApproachZoom : 1.48f - .26f * Ease((elapsed - 2) / 5) + .08f * Ease((elapsed - 12) / 5)
        : Opening && elapsed < 6 ? 1.2f : 1.12f;
    private static float Ease(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    internal float OverviewBlend => Map.FreightYard ? Math.Clamp(elapsed - 23, 0, 1) : 1;
    internal override string FieldRadio => world.Time < world.StoryNoticeUntil ? world.StoryNotice : null;
    internal override string Failure => world.ShimenFailure;
    internal override string[] Debrief =>
    [
        "北线与白石撤出石门，铁轨运输卫队保住货场并完成卸车。",
        "高地维修器材与给养已装车启运，先遣队转赴雾脊高地修复发射台。"
    ];

    private static readonly float[] OpeningEnds = { 6, 12, 18.5f, 23, OpeningSeconds };
    private static readonly float[] ClosingEnds = { 6.5f, 14, ClosingSeconds };
    private float[] LineEnds => Opening ? OpeningEnds : ClosingEnds;
    private int LineIndex
    {
        get
        {
            var ends = LineEnds;
            int i = 0;
            while (i + 1 < ends.Length && elapsed >= ends[i]) i++;
            return i;
        }
    }

    internal override float CaptionSecondsLeft => Math.Max(0, LineEnds[LineIndex] - elapsed);
    private (string Speaker, string Caption) CurrentLine => Opening ? OpeningLine :
        Departing && elapsed < ClosingSeconds ? ClosingLines[LineIndex] : default;

    private (string Speaker, string Caption) OpeningLine => LineIndex switch
    {
        0 => (Liang, (world.BasinStrikeReport & (1 << 3)) != 0
            ? "先说清楚，盆地那发重导弹我没忘。眼下货场快保不住，先借你们顶住陆峥和顾岚，西边空地给你们展开，调车权照旧归我。"
            : "来得正好。列车停在站里还没卸完，北面陆峥、东面顾岚已经把人压过来了。西边空地给你们展开，货场里归我调车。"),
        1 => (Speaker, "陆峥、顾岚，听好了！雾脊底档全导出来了，041 和 042 是贺峻隔三分钟故意发来挑事的，别替他卖命！"),
        2 => (Lu, (world.BasinStrikeReport & ((1 << 1) | (1 << 2))) != 0
            ? "少拿那套废纸糊弄人！盆地营地被你们拿重火力炸成平地，电台早传遍了。贺副司令没说错，今天石门货场，北线和白石拿定了！"
            : "少拿那套废纸糊弄人！贺副司令早通报你们伪造调度令，一路强占港口和铁路。今天石门货场，北线和白石拿定了。"),
        3 => (Gu, "北线出油料，白石换运力，条子都签好了。不管你手里拿的什么底档，今天谁拦石门的道，就跟谁算账！"),
        _ => (Speaker, "说不通了。先在西侧展开，盯紧北口和东桥，别让北线和白石从两头把梁绍的站坪吃掉。")
    };

    internal override string Caption => CurrentLine.Caption ?? "";
    internal override string RadioSpeaker => CurrentLine.Speaker ?? Speaker;
    internal override RadioFace Voice => RadioSpeaker switch
    {
        Liang => RadioFace.Liang, Lu => RadioFace.Lu, Gu => RadioFace.Gu, _ => RadioFace.Xu
    };

    internal override bool TakeCommand()
    {
        if (!CanTakeCommand) return false;
        stage = Stage.Battle;
        return true;
    }

    internal override bool BeginDeparture(Point from)
    {
        if (stage != Stage.Battle || !world.OutcomeReady || !world.Won) return false;
        stage = Stage.Closing;
        closingFrom = from;
        elapsed = 0;

        // Leave the combat snapshot intact. The outgoing shot has its own cast,
        // so the two parked neutral trucks never become wrecks under the convoy.
        trucks = new Piece[Map.FreightYard ? ConvoySize : 2];
        for (int i = 0; i < trucks.Length; i++)
        {
            float at = ConvoyTravel(0, i);
            trucks[i] = world.CreateShimenConvoyTruck(ConvoyPoint(at));
            FaceRoad(trucks[i], at);
        }
        return true;
    }

    internal override void Tick(float step)
    {
        if (!Opening && !Departing) return;
        world.TickVisuals(step);
        if (CanTakeCommand) return;
        elapsed += step / MatchTempo.DefaultRate;
        if (!Departing) return;

        for (int i = 0; i < trucks.Length; i++)
        {
            float at = ConvoyTravel(Math.Min(elapsed,DispatchEnd), i);
            world.PlaceShimenConvoyTruck(trucks[i], ConvoyPoint(at));
            FaceRoad(trucks[i], at);
        }
        if (elapsed >= (LongColumn ? DispatchEnd : ClosingSeconds)) stage = Stage.Result;
    }

    private void FaceRoad(Piece truck, float at)
    {
        const float half = .55f * Campaign.Tile;
        truck.Turn = truck.TurretTurn = Campaign.Bearing(ConvoyPoint(Math.Max(0, at - half)), ConvoyPoint(at + half));
        truck.Dir = (int)MathF.Round(truck.Turn) % 16;
    }

    private Point ConvoyPoint(float remaining)
    {
        var route = Map.ShimenConvoyRoute;
        for (int i = 1; i < route.Length; i++)
        {
            float run = Campaign.Dist(route[i - 1], route[i]);
            if (run <= .001f) continue;
            // Continue beyond the last visible bend instead of stacking at the endpoint.
            if (remaining <= run || i == route.Length - 1)
            {
                float t = remaining / run;
                return new Point(route[i - 1].X + t * (route[i].X - route[i - 1].X),
                    route[i - 1].Y + t * (route[i].Y - route[i - 1].Y));
            }
            remaining -= run;
        }
        return route[^1];
    }

    internal override Point Camera()
    {
        if (Departing)
        {
            if (!DispatchShot) return closingFrom;
            if (!LongColumn)
                return HarborOperation.Glide(trucks[1].P, HighlandPass, (elapsed - 12) / 5);
            var center = ConvoyPoint((ConvoyTravel(elapsed, 3) + ConvoyTravel(elapsed, 4)) * .5f);
            // Leave room above the first group for the portrait and subtitles.
            center.X -= 3 * Campaign.Tile;
            var start = HarborOperation.Glide(Station, center, .35f);
            var follow = HarborOperation.Glide(start, center, (elapsed - 1.6f) / 4.8f);
            return HarborOperation.Glide(follow, HighlandPass, (elapsed - 13) / 3);
        }
        if (Complete) return HighlandPass;
        if (Overview) return Map.FreightYard
            ? HarborOperation.Glide(EastCrossing, Map.ShimenWorld(315, -30), OverviewBlend)
            : Map.ValleyPoint(0, -6);
        return elapsed switch
        {
            < 6 when Map.FreightYard => HarborOperation.Glide(Station, commandVehicle.P, Math.Max(0, elapsed - 1.3f) / 4.7f),
            < 6 => HarborOperation.Glide(Station, commandVehicle.P, elapsed / 6),
            < 12 => elapsed < 8.8f
                ? HarborOperation.Glide(commandVehicle.P, NorthMouth, (elapsed - 6) / 2.8f)
                : HarborOperation.Glide(NorthMouth, NorthCamp, (elapsed - 8.8f) / 3.2f),
            < 18.5f when Map.LegacyShimen => HarborOperation.Glide(NorthCamp, EastCrossing, (elapsed - 14) / 4.5f),
            < 18.5f => HarborOperation.Glide(NorthCamp, EastCamp, (elapsed - 14) / 4.5f),
            < 23 when !Map.LegacyShimen => HarborOperation.Glide(EastCamp, EastCrossing, (elapsed - 20) / 3),
            < 23 => HarborOperation.Glide(EastCrossing, EastCamp, (elapsed - 18.5f) / 3.8f),
            _ => commandVehicle.P
        };
    }
}
