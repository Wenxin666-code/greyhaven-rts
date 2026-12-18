using Greyhaven;
using System;
using Point = System.Drawing.PointF;

internal sealed record CampaignChapter(string SaveId, MissionBriefing Brief, string SceneTitle, Func<Campaign> Open,
    Func<Campaign, ChapterSequence> CreateSequence)
{
    internal static readonly CampaignChapter Harbor = new("harbor", MissionBriefing.Prologue, "重连灰港  /  第一章",
        Campaign.OpenGreyhaven, world => new HarborSequence(world));
    internal static readonly CampaignChapter Riverbend = new("riverbend", MissionBriefing.Riverbend, "河湾镇  /  第二章",
        () => new Campaign(riverbend: true), world => new RiverbendSequence(world));

    internal static readonly CampaignChapter Basin = new("basin", MissionBriefing.Basin, "盆地岔口  /  第三章",
        () => new Campaign(basin: true), world => new BasinSequence(world));

    internal static readonly CampaignChapter Relay = new("relay", MissionBriefing.Relay, "雾脊中继站  /  第四章",
        () => new Campaign(relay: true), world => new RelaySequence(world));

    internal static readonly CampaignChapter Shimen = new("shimen", MissionBriefing.Shimen, "石门货场  /  第五章",
        Campaign.OpenShimen, world => new ShimenSequence(world));

    internal static readonly CampaignChapter Highland = new("highland", MissionBriefing.Highland, "雾脊高地  /  第六章",
        Campaign.OpenHighland, world => new HighlandSequence(world));

    internal static readonly CampaignChapter[] Playable = { Harbor, Riverbend, Basin, Relay, Shimen, Highland };
    internal CampaignChapter Next => this == Harbor ? Riverbend : this == Riverbend ? Basin : this == Basin ? Relay : this == Relay ? Shimen : this == Shimen ? Highland : null;
}

internal abstract class ChapterSequence
{
    internal const string Speaker = "无线电 · 许岑 / 作战参谋";
    internal abstract bool Opening { get; }
    internal abstract bool Departing { get; }
    internal abstract bool Complete { get; }
    internal virtual bool ResultReady => Complete;
    internal abstract bool CanTakeCommand { get; }
    internal abstract Piece CommandVehicle { get; }
    internal abstract float Fog { get; }
    internal abstract string Caption { get; }
    internal virtual float CaptionSecondsLeft => float.PositiveInfinity;
    internal abstract string[] Debrief { get; }
    internal abstract Point OpeningPanTarget { get; }
    internal virtual string FieldRadio => null;
    internal virtual string RadioSpeaker => Speaker;
    internal virtual RadioFace Voice => RadioFace.Xu;
    internal virtual string Failure => "先遣队未能完成任务。";
    internal abstract bool TakeCommand();
    internal abstract bool BeginDeparture(Point from);
    internal abstract void Tick(float step);
    internal abstract Point Camera();
}
