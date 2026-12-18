using Greyhaven;
using System.Linq;
using Point = System.Drawing.PointF;

internal sealed class RelaySequence : ChapterSequence
{
    private enum Stage { Opening, Battle, Closing, Result }
    private const float OpeningSeconds = 19;
    private const float GuardEndAt = 13;
    private const float LeaveStationAt = 15;
    private const float RoadShotAt = 20.5f;
    private const float RollAt = 28;
    private const float ValleyAt = 35;
    private const float ParkAt = 45;
    private const float ResultSeconds = 49.5f;
    private const string Guard = "无线电 · 中继站外岗";
    private const string Liang = "无线电 · 梁绍 / 铁轨运输卫队";

    private static string StruckCampLabel(int mask)
    {
        int found = 0, single = 0;
        for (int side = 1; side <= 5; side++)
            if ((mask & (1 << side)) != 0)
            {
                found++;
                single = side;
            }
        return found != 1 ? "地方" : single switch
        {
            1 => "北线",
            2 => "白石",
            3 => "铁轨卫队",
            4 => "南岸防卫队",
            _ => "独立旅"
        };
    }

    private string GuardOpeningLine => world.BasinStrikeReport != 0
        ? $"站住！地方电台刚传来战报，你们在盆地用重火力炸平了{StruckCampLabel(world.BasinStrikeReport)}营地！贺副司令通报你们企图武力夺线，记录已封存，马上退回山下！"
        : "站住！贺副司令刚下过通报，说先遣队切断通信、伪造调度令。站里记录已经封存，没见复令谁也不准进，退回山下！";

    private static readonly (string Speaker, string Text, float Until)[] ClosingLines =
    {
        (Speaker, "底档导完了。贺峻先发了互相打架的调度令，接着掐断长途通信，转头还诬陷我们。", 6.5f),
        (Liang, "喂，石门这边。盆地那笔账我还没忘，不过 043 的时间跟我站里对得上。列车也真到站了。", 13.5f),
        (Liang, "别的说法我先听着，眼下顾不上查。北线和白石刚凑到一块，正逼我把货场交出去。", 20.5f),
        (Liang, "你们肯过来帮我扛住，调车权还归我。货我照卸，上高地的器材、油料和给养，我替你们送。", 28),
        (Speaker, "行，先去石门。这儿只通了几条线，想让各站核对底档，还得修好高地发射台。", 34)
    };

    private readonly Campaign world;
    private readonly Piece commandVehicle;
    private Stage stage;
    private float elapsed;
    private Point closingFrom;

    internal RelaySequence(Campaign world)
    {
        this.world = world;
        commandVehicle = world.Live(0).First(unit => unit.T.Key == "mcv");
        world.RevealSceneGround(world.Home(0), Campaign.Tile * 12);
        world.RevealSceneGround(world.RelayStation.P, Campaign.Tile * 9);
    }

    internal override bool Opening => stage == Stage.Opening;
    internal override bool Departing => stage == Stage.Closing;
    internal override bool Complete => stage == Stage.Result;
    internal override bool CanTakeCommand => Opening && elapsed >= OpeningSeconds;
    internal override Piece CommandVehicle => commandVehicle;
    internal bool ShowingRoad => (Departing || Complete) && elapsed >= RoadShotAt;
    internal bool ShowingShimen => ShowingRoad && elapsed >= ValleyAt;
    internal float ConvoyProgress => (elapsed - RollAt) / (ParkAt - RollAt);
    internal float SceneElapsed => elapsed;
    internal override float Fog => Departing || Complete
        ? HarborOperation.Blend(1, 0, (elapsed - LeaveStationAt) / 4)
        : Opening && elapsed < 5 ? HarborOperation.Blend(0, 1, (elapsed - 3.7f) / 1.3f) : 1;
    internal float EntryZoom
    {
        get
        {
            const float close = 2.08f;
            if (Departing || Complete)
                return elapsed < 32
                    ? HarborOperation.Blend(BattlefieldView.DefaultZoom, close, (elapsed - 23) / 5)
                    : HarborOperation.Blend(close, 1.2f, (elapsed - 32) / 15);
            return Opening && elapsed < 5
                ? HarborOperation.Blend(BasinSequence.PassZoom, BattlefieldView.DefaultZoom, elapsed / 5)
                : BattlefieldView.DefaultZoom;
        }
    }
    internal override string FieldRadio => world.RelaySupportResolved &&
        world.RelayProgress < Campaign.RelayDuration * .75f && world.Time - world.RelaySupportAt < 30
        ? world.RelaySupportNotice : world.RelayRestorationNotice;
    internal override Point OpeningPanTarget => world.RelayStation.P;
    internal override string Failure => world.RelayFailure ?? "先遣队未能带出中继站的原始记录。";
    internal override string[] Debrief => new[]
    {
        "底档证实，五份调度令与停线命令均由贺峻签发。",
        "石门等少数线路恢复。先遣队赶赴货场，与铁轨卫队共守卸车。"
    };

    private (string Speaker, string Text, float Until) OpeningLine =>
        elapsed < 5 ? (Speaker, "指挥官，前面就是雾脊中继站，当晚的收发底档就封在里头。", 5) :
        elapsed < GuardEndAt ? (Guard, GuardOpeningLine, GuardEndAt) :
        (Speaker, "对面真把我们当叛军了。派工兵强行进站，动手注意着点，别把机房设备打坏。", OpeningSeconds);

    private (string Speaker, string Text, float Until) CurrentRadio =>
        Opening ? OpeningLine :
        Departing ? ClosingLines.FirstOrDefault(line => elapsed < line.Until) : default;

    internal override string Caption => CurrentRadio.Text ?? "";
    internal override float CaptionSecondsLeft => CurrentRadio.Until - elapsed;
    internal override string RadioSpeaker => CurrentRadio.Speaker ?? Speaker;
    internal override RadioFace Voice => RadioSpeaker switch
    {
        Guard => RadioFace.Guard, Liang => RadioFace.Liang, _ => RadioFace.Xu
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
        return true;
    }

    internal void PreviewRoad()
    {
        stage = Stage.Closing;
        elapsed = RoadShotAt;
        closingFrom = world.RelayStation.P;
    }

    internal override void Tick(float step)
    {
        if (Opening)
        {
            if (!CanTakeCommand) elapsed += step / MatchTempo.DefaultRate;
            world.TickVisuals(step);
        }
        else if (Departing)
        {
            elapsed += step / MatchTempo.DefaultRate;
            world.TickVisuals(step);
            if (elapsed >= ResultSeconds) stage = Stage.Result;
        }
    }

    internal override Point Camera()
    {
        if (Departing || Complete)
        {
            if (elapsed < LeaveStationAt)
                return HarborOperation.Glide(closingFrom, world.RelayStation.P, elapsed / 2.5f);
            var column = RelayConvoy.Follow(ConvoyProgress);
            if (elapsed < RollAt)
            {
                // Descend the west side of the ridge via the outer guard post.
                var bend = RiverbendMap.RelayWorld(52, 51);
                float t = HarborOperation.Blend(0, 1, (elapsed - LeaveStationAt) / (RollAt - LeaveStationAt));
                float a = 1 - t;
                var station = world.RelayStation.P;
                return new Point(a * a * station.X + 2 * a * t * bend.X + t * t * column.X,
                    a * a * station.Y + 2 * a * t * bend.Y + t * t * column.Y);
            }
            return HarborOperation.Glide(column, RiverbendMap.ShimenRailView, (elapsed - ParkAt) / 3.5f);
        }
        var home = world.Home(0);
        if (elapsed < 5)
        {
            var entry = RiverbendMap.RelayEntryView;
            var bend = RiverbendMap.PortPoint(109, 251);
            float t = HarborOperation.Blend(0, 1, (elapsed - .55f) / 4.45f);
            float lead = 1 - t;
            return new Point(lead * lead * entry.X + 2 * lead * t * bend.X + t * t * home.X,
                lead * lead * entry.Y + 2 * lead * t * bend.Y + t * t * home.Y);
        }
        if (elapsed < GuardEndAt) return HarborOperation.Glide(RiverbendMap.RelayWorld(55, 23), world.RelayStation.P, (elapsed - 5) / (GuardEndAt - 5));
        return home;
    }
}
