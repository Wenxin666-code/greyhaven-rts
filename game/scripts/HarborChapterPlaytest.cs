using System.Linq;
using Godot;
using Greyhaven;

public partial class HarborGame
{
    private Control chapterTestPanel;
    private Label chapterTestTitle, chapterTestSection, chapterTestNote;
    private Button chapterTestEntry, sceneTestEntry, chapterTestFinish, chapterTestSkip, chapterTestBack;
    private Button chapterTestReinforce, chapterTestRivalry;
    private readonly Button[] chapterTestDefeat = new Button[Campaign.MaxFactions - 1];
    private readonly Button[] relayTestSteps = new Button[5];
    private bool chapterTestOpen;
    private bool CanOpenChapterTest => started && chapterPreview == ChapterPreview.None &&
        !world.Won && !world.Lost && !Finished && (!SceneRunning || sequence.Opening) &&
        !ReadingRoadOrder && !ReadingArchive && !keyboardOpen && !diplomacyOpen;

    private void MakeChapterTestPanel()
    {
        chapterTestEntry = AddButton(battlePause, "关卡测试  F9", 702, 381, 145, 49, () => SetChapterTest(true));
        sceneTestEntry = AddButton(scenePause, "关卡测试  F9", 117, 165, 125, 30, () => SetChapterTest(true), 14);
        chapterTestPanel = Strip(pauseCurtain, "#202e30", "#9f9271");
        chapterTestTitle = Bold(chapterTestPanel, "", 36, 22, 648, 48, 30);
        Accent(chapterTestPanel, 36, 80, 648, 1, new Color("#65796c"));
        chapterTestFinish = AddButton(chapterTestPanel, "直接通关 · 播放结尾", 36, 102, 310, 46, PlayTestEnding, 18);
        SetLit(chapterTestFinish, true);
        chapterTestSkip = AddButton(chapterTestPanel, "跳过开场 · 接管部队", 374, 102, 310, 46, SkipOpening, 17);
        chapterTestReinforce = AddButton(chapterTestPanel, $"增援 {Campaign.TestReinforcementCount} 辆自行火炮", 374, 102, 310, 46,
            SendTestReinforcements, 17);
        chapterTestSection = Bold(chapterTestPanel, "", 36, 169, 580, 28, 17);
        chapterTestSection.Modulate = Gold;
        for (int i = 0; i < chapterTestDefeat.Length; i++)
        {
            int side = i + 1;
            var button = chapterTestDefeat[i] = AddButton(chapterTestPanel, "", 36 + i % 2 * 338,
                210 + i / 2 * 53, 310, 42, () => TestDefeat(side, 0), 16);
            Accent(button, 295, 11, 4, 20, BattleArt.Faction(side));
        }
        chapterTestRivalry = AddButton(chapterTestPanel, "模拟白石击败北线", 374, 316, 310, 42,
            () => TestDefeat(1, 2), 16);
        for (int i = 0; i < relayTestSteps.Length; i++)
        {
            int percent = i * 25;
            relayTestSteps[i] = AddButton(chapterTestPanel, percent == 0 ? "接管中继站" : $"恢复至 {percent}%",
                36 + i % 2 * 338, 210 + i / 2 * 53, 310, 42, () => TestRelay(percent), 16);
        }
        chapterTestNote = LabelAt(chapterTestPanel, "直接通关只预览结尾，不改动存档。", 36, 0, 445, 30, 16);
        chapterTestNote.Modulate = Dim;
        chapterTestBack = AddButton(chapterTestPanel, "", 503, 0, 181, 40, () => SetChapterTest(false), 16);
    }

    private void SetChapterTest(bool open)
    {
        if (open && !CanOpenChapterTest) return;
        chapterTestOpen = open;
        if (open)
        {
            showObjectives = choosingStrike = false;
            view.HeavyAim = null;
        }
        SetPaused(open);
    }

    private void UpdateChapterTest()
    {
        chapterTestEntry.Visible = sceneTestEntry.Visible = CanOpenChapterTest;
        string testName = BoundAction(Key.F9) == Key.None ? "关卡测试  F9" : "关卡测试";
        WriteCopy(chapterTestEntry, testName);
        WriteCopy(sceneTestEntry, testName);
        chapterTestPanel.Visible = paused && chapterTestOpen;
        if (!chapterTestPanel.Visible) return;
        bool opening = sequence.Opening;
        bool hill = !opening && world.HighlandMission;
        bool relay = !opening && (world.RelayMission || hill);
        bool basin = !opening && world.BasinOperation != null;
        int height = opening ? 236 : basin || hill ? 447 : relay ? 394 : 341;
        Position(chapterTestPanel, 376, (819 - height) / 2f, 720, height);
        WriteCopy(chapterTestTitle, "关卡测试  /  " + activeChapter.Brief.Title);
        chapterTestSkip.Visible = opening;
        chapterTestReinforce.Visible = !opening;
        WriteCopy(chapterTestBack, opening ? "继续演出  Esc" : "返回战场  Esc");
        chapterTestBack.Position = new Vector2(503, height - 66);
        chapterTestNote.Position = new Vector2(36, height - 60);
        chapterTestSection.Visible = !opening;
        WriteCopy(chapterTestSection, hill ? "雾脊高地" : relay ? "中继站恢复进度" : "由我方直接击败");
        chapterTestRivalry.Visible = basin;
        if (basin) chapterTestRivalry.Disabled = world.Remaining(1) == 0 || !world.Live(2).Any();
        for (int i = 0; i < chapterTestDefeat.Length; i++)
        {
            int side = i + 1;
            var button = chapterTestDefeat[i];
            button.Visible = !opening && !relay && side < world.FactionCount && world.AreHostile(0, side);
            if (!button.Visible) continue;
            button.Disabled = world.Remaining(side) == 0;
            WriteCopy(button, world.StoryFactionName(side) + (button.Disabled ? " · 已出局" : ""));
        }
        for (int i = 0; i < relayTestSteps.Length; i++)
        {
            relayTestSteps[i].Visible = relay && (hill || i<4);
            if (!relayTestSteps[i].Visible) continue;
            if (hill)
            {
                int t = HighlandSteps[i];
                WriteCopy(relayTestSteps[i], $"{t/60:00}:{t%60:00}    " + HighlandStages[i]);
                relayTestSteps[i].Disabled = world.Highland.Seconds >= t;
                continue;
            }
            WriteCopy(relayTestSteps[i], i == 0 ? "接管中继站" : $"恢复至 {i*25}%");
            if (relay) relayTestSteps[i].Disabled = i == 0 ? world.RelayStation.Side == 0 :
                world.RelayProgress >= Campaign.RelayDuration * i / 4;
        }
    }

    private void SkipOpening()
    {
        sceneAudio?.Reset();
        battleAudio?.Reset();
        SetChapterTest(false);
        // Run the original landing, convoy and unloading up to the normal handoff.
        // Bound the loop in case a future opening cannot reach its handoff.
        for (int i = 0; sequence.Opening && !sequence.CanTakeCommand && i < 180 / MatchTempo.Step; i++)
            sequence.Tick((float)MatchTempo.Step);
        TakeCommand();
    }

    private void BeginEndingPreview()
    {
        // Do not use BeginChapter: starting a new game can replace an existing checkpoint.
        ResetChapter(true, chosenChapter);
        PlayTestEnding();
    }

    private void PlayTestEnding()
    {
        if (!CanOpenChapterTest) return;
        if (sequence.Opening) SkipOpening();
        else SetChapterTest(false);
        if (!CanControl) return;
        chapterPreview = ChapterPreview.Ending;
        world.CompleteTestObjectives();
        world.TickVisuals(Campaign.BuildingDestructionSeconds + .3f);
        Simulate((float)MatchTempo.Step);
        view.Cinematic = true;
        Layout();
        CenterSequence();
        UpdateInterface();
        view.QueueRedraw();
    }

    private static readonly int[] HighlandSteps = [75, HighlandOperation.StrikeAt - 5, HighlandOperation.Broadcast, HighlandOperation.PublicChannel, HighlandOperation.LastReport - 40];
    private static readonly string[] HighlandStages = ["五家首批进山", "中场导弹前夕", "发射台开播", "公频开放核对", "北坡最终对证"];

    private void TestRelay(int percent)
    {
        if (world.HighlandMission)
        {
            SetChapterTest(false);
            int to = HighlandSteps[percent/25];
            // The late radio previews must also be reachable from an undefended opening.
            if (to >= HighlandOperation.StrikeAt - 5)
            {
                world.JumpHighland(to);
                ((HighlandSequence)sequence).BattleRadio();
            }
            else
                while (!world.Lost && !world.Won && world.Highland.Seconds < to)
                    Simulate((float)MatchTempo.Step);
            CenterTower();
            view.QueueRedraw();
            return;
        }
        world.AdvanceTestRelay(percent);
        SetChapterTest(false);
        view.Center(world.RelayStation.P);
        view.QueueRedraw();
    }

    private void SendTestReinforcements()
    {
        var reinforcements = world.SendTestReinforcements();
        SetChapterTest(false);
        if (reinforcements.Count == 0)
        {
            world.Radio = "我方附近没有可用的增援位置。";
            return;
        }
        CancelMapMode();
        selected.Clear();
        selected.AddRange(reinforcements);
        view.Center(reinforcements[reinforcements.Count / 2].P);
        world.Radio = $"{reinforcements.Count} 辆自行火炮已到位。";
        view.QueueRedraw();
    }

    private void TestDefeat(int defeated, int victor)
    {
        if (!world.DefeatTestFaction(defeated, victor)) return;
        SetChapterTest(false);
        Simulate((float)MatchTempo.Step);
        if (victor > 0) world.Radio = $"{world.StoryFactionName(victor)}已击败{world.StoryFactionName(defeated)}。";
        UpdateInterface();
        view.QueueRedraw();
    }
}
