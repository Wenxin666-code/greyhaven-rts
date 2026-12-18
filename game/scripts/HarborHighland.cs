using Godot;
using Greyhaven;
using System;
using System.Linq;

public partial class HarborGame
{
    private Control hillObjective;
    private Label hillStage, hillStatus;
    private ProgressBar hillProgress;

    private void MakeHighlandObjective()
    {
        hillObjective = Strip(ui, "#202c32f5", "#ac925f");
        Position(hillObjective, 16, 12, 404, 94);
        hillStage = LabelAt(hillObjective, "", 13, 6, 268, 22, 15);
        hillStage.Modulate = Gold;
        hillProgress = new ProgressBar { ShowPercentage = true };
        var track = new StyleBoxFlat { BgColor = new Color(Ink,.95f), BorderColor = new Color(Pale,.42f) };
        track.SetBorderWidthAll(1);
        hillProgress.AddThemeStyleboxOverride("background", track);
        hillProgress.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = Gold });
        hillProgress.AddThemeColorOverride("font_color", Pale);
        hillObjective.AddChild(hillProgress);
        Position(hillProgress, 13, 34, 265, 21);
        AddButton(hillObjective, "定位发射台", 291, 14, 101, 38, () => CenterTower(), 14);
        hillStatus = LabelAt(hillObjective, "", 13, 61, 380, 24, 14);
    }

    private void CenterTower() => view.Center(RiverbendMap.Ridge(0,world.River.MountainPass ? -23 : -16),
        world.River.MountainPass ? Math.Clamp(Math.Min(view.ProjectionArea.Size.X/2470f,view.Area.Size.Y/1575f),.45f,1f) :
        Math.Clamp(Math.Min(view.ProjectionArea.Size.X/1630f, view.Area.Size.Y/1050f), .57f, 1.16f));

    private Control hillEvidence;

    // Lay out the actual orders collected at the crossings. This comparison
    // has no buttons or acknowledgement state and never touches the save.
    private void ShowHighlandEvidence()
    {
        if (!started || paused || ReadingArchive || sequence is not HighlandSequence
            { Departing: true, Elapsed: >= 20 and < 37 } scene)
        {
            if (hillEvidence != null) hillEvidence.Visible = false;
            return;
        }
        if (hillEvidence == null)
        {
            hillEvidence = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            ui.AddChild(hillEvidence);
            var paper = DrawOrderPaper();
            var serif = GD.Load<Font>("res://assets/fonts/GreyhavenOrders.ttf");
            var red = new Color("#843528");
            var ink = new Color("#302c24");
            for (int i=0; i<2; i++)
            {
                var order = BasinRoadOrder.All[i];
                var page = new TextureRect { Texture = paper, MouseFilter = Control.MouseFilterEnum.Ignore };
                hillEvidence.AddChild(page);
                Position(page, i*784, 0, 760, 520);
                void Type(string text, int x, int y, int width, int size, Color color)
                {
                    var label = LabelAt(page, text, x, y, width, size+18, size);
                    label.AddThemeFontOverride("font", serif);
                    label.AddThemeColorOverride("font_color", color);
                }
                Type("行 车 调 度 令", 52, 49, 480, 43, red);
                Type(order.Reference, 498, 74, 212, 22, red);
                Accent(page, 54, 137, 652, 2, red);
                Accent(page, 54, 142, 652, 1, new Color(red,.55f));
                Type(order.Checkpoint, 54, 164, 398, 26, ink);
                Type($"收报  {order.Time}", 535, 166, 175, 23, ink);
                var directive = Paragraph(page, 54, 230, 652, 182, 28);
                directive.AddThemeFontOverride("normal_font", serif);
                directive.AddThemeColorOverride("default_color", ink);
                directive.AddThemeConstantOverride("line_separation", 8);
                WriteCopy(directive, order.Directive);
                Accent(page,54,412,652,1,new Color("#9c7d5e"));
                LabelAt(page, "贺峻", 606, 430, 108, 51, 31).AddThemeColorOverride("font_color", red);
            }
        }
        hillEvidence.Visible = true;
        float t = scene.Elapsed;
        var size = view.Area.Size;
        float scale = Math.Min(size.X/1690, size.Y/890);
        hillEvidence.Scale = Vector2.One * scale;
        hillEvidence.Position = new Vector2(size.X*.5f-772*scale,size.Y*.57f-260*scale);
        hillEvidence.Modulate = new Color(Colors.White, Mathf.SmoothStep(20,21,t)*(1-Mathf.SmoothStep(35.8f,37,t)));
    }

    private ColorRect hillBlack;
    private Control thanks;
    private void ShowFinale()
    {
        if (!started || ReadingArchive || sequence is not HighlandSequence ending ||
            !ending.Complete && (paused || !ending.Departing))
        {
            hillBlack?.Hide();
            return;
        }
        if (hillBlack == null)
        {
            hillBlack = Accent(ui,0,0,100,100,Colors.Black);
            // Keep the curtain over the world, but behind the result and its buttons.
            ui.MoveChild(hillBlack,messagePanel.GetIndex());
            thanks = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            hillBlack.AddChild(thanks);
            Label Credit(string text, float top, int font, int height, Color color)
            {
                var l = LabelAt(thanks,text,0,top,850,height,font);
                l.HorizontalAlignment = HorizontalAlignment.Center;
                l.VerticalAlignment = VerticalAlignment.Center;
                l.Modulate = color;
                return l;
            }
            Credit("断线前沿", 0, 50, 80, Pale).AddThemeFontOverride("font",uiBold);
            Credit("全六章 · 战役终", 90, 20, 42, Gold);
            Accent(thanks, 310, 158, 230, 1, new Color(Gold,.6f));
            Credit("感谢游玩《断线前沿》。\n沿岸全线已恢复通行。",188,22,90,Pale)
                .AddThemeConstantOverride("line_spacing",10);
            var logo = new TextureRect { Texture = GD.Load<Texture2D>("res://assets/wenxin-startup.png"),
                MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
            thanks.AddChild(logo);
            Position(logo,255,309,340,154);
        }
        var size = GetViewport().GetVisibleRect().Size;
        float t = ending.Elapsed;
        hillBlack.Visible = t >= HighlandSequence.FadeOut;
        if (!hillBlack.Visible) return;
        Position(hillBlack,0,0,size.X,size.Y);
        hillBlack.Color = new Color(Colors.Black, Mathf.SmoothStep(HighlandSequence.FadeOut,HighlandSequence.ThanksAt,t));
        thanks.Visible = !ending.Complete;
        float scale = Math.Min(size.X/1120, size.Y/750);
        thanks.Scale = Vector2.One*scale;
        thanks.Position = (size-new Vector2(850,465)*scale)*.5f;
        thanks.Modulate = new Color(Colors.White, Mathf.SmoothStep(HighlandSequence.ThanksAt,HighlandSequence.ThanksAt+2,t)*
            (1-Mathf.SmoothStep(HighlandSequence.ClosingEnd-2.6f,HighlandSequence.ClosingEnd-.4f,t)));
    }

    private void ShowHighlandObjective(bool battle, int radioHeight)
    {
        ShowHighlandEvidence();
        ShowFinale();
        hillObjective.Visible = battle && world.HighlandMission && !WaitingForDeparture && !world.Lost;
        if (!hillObjective.Visible) return;
        hillObjective.Position = new Vector2(16, fieldRadio.Visible ? radioHeight+26 : 12);
        var h = world.Highland;
        float now = h.Seconds;
        string stage = h.Stage switch
        {
            0 => "抢修应急发射台",
            1 => "播发底档与断线指令",
            _ => "五站接入 · 当众核对"
        };
        WriteCopy(hillStage, $"{(int)now/60:00}:{(int)now%60:00}   {stage}");
        int start = h.Stage switch { 0 => 0, 1 => HighlandOperation.Broadcast, _ => HighlandOperation.PublicChannel };
        int end = h.Stage switch { 0 => HighlandOperation.Broadcast, 1 => HighlandOperation.PublicChannel, _ => HighlandOperation.Duration };
        hillProgress.MaxValue = end-start;
        hillProgress.Value = now-start;
        bool critical = h.Tower.Hp < .35f*h.Tower.T.Hp;
        hillStatus.Modulate = critical ? new Color("#ff9b77") : Pale;
        WriteCopy(hillStatus, critical ? "发射台危急 · 立即抢修" : h.Stage switch
        {
            0 => $"发射台   {h.Tower.Hp} / {h.Tower.T.Hp}     旧巨炮   {h.Guns.Count(g => g.Alive)} / 3",
            1 when now < HighlandOperation.Repeat => "底档传送中",
            1 when now < HighlandOperation.TransmissionComplete => "补传受干扰段落",
            1 => "底档发齐 · 等候接入",
            _ when h.Verified < 5 => $"已核对道口：{h.Verified} / 5",
            _ when now < HighlandOperation.SignaturesChecked => "五站已核对 · 核查签发与断线",
            _ => "签发与断线指令已核实"
        });
    }

    // The epilogue shots are read-only. The battle, save and statistics
    // continue to point at the original summit and its actual survivors.
    private void CenterHighland(HighlandSequence scene)
    {
        if (scene.Complete) return;
        float t = scene.Elapsed;
        if (scene.Departing && t >= HighlandSequence.YardAt)
        {
            if (t < HighlandSequence.BridgeAt)
            {
                if (!view.World.ShimenMission)
                {
                    var yard = Campaign.OpenShimen();
                    yard.Units.RemoveAll(p => p.Side >= 0 && !p.T.Building);
                    view.SetWorld(yard, true);
                }
                float run = (t - HighlandSequence.YardAt)*.78f;
                view.World.VisualTime = run*MatchTempo.DefaultRate;
                view.Center(view.DepartureFocus(run), scene.CameraZoom);
            }
            else if (t < HighlandSequence.HarborAt)
            {
                if (view.World.RiverbendOperation == null)
                {
                    var crossing = CampaignChapter.Riverbend.Open();
                    crossing.Units.RemoveAll(p => p.Side >= 0 || !p.T.Building);
                    for (int i=0; i<4; ++i)
                    {
                        var truck = crossing.Spawn("miner",-1,0,0);
                        truck.Mining = false;
                        truck.Cargo = Campaign.LoadValue;
                        truck.Turn = truck.TurretTurn = truck.Dir = 12;
                    }
                    view.SetWorld(crossing, true);
                }
                var river = view.World;
                var bridge = river.RiverbendOperation.Bridge;
                float run = t - HighlandSequence.BridgeAt;
                river.VisualTime = run * MatchTempo.DefaultRate;
                float head = (bridge.Left+bridge.Right)*.5f + 4 - run*2.22f;
                int index = 0;
                foreach (var truck in river.Units.Where(u=>u.T.Key=="miner"))
                {
                    truck.P = RiverbendMap.PortPoint(head + index++ * 5.6f, bridge.Top+2.4f);
                    truck.Travel = run * 2.22f * Campaign.Tile;
                    truck.MovedAt = river.VisualTime;
                }
                view.Center(RiverbendMap.PortPoint(head+7.2f,bridge.Top+2.4f),scene.CameraZoom);
            }
            else
            {
                if (!view.World.FirstChapter)
                {
                    var port = Campaign.OpenGreyhaven();
                    port.Units.RemoveAll(p => p.Side >= 0);
                    view.SetWorld(port, true);
                }
                float run = Math.Min(13.8f,t - HighlandSequence.HarborAt);
                view.World.VisualTime = run*MatchTempo.DefaultRate;
                view.World.HarborOperation.ShowRestoredTraffic(run);
                view.Center(RiverbendMap.PortPoint(69 - 2*run, 30 - 10*Mathf.SmoothStep(5,12,run)), scene.CameraZoom);
            }
            return;
        }
        view.Center(scene.Camera(), scene.CameraZoom);
    }
}
