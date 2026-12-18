using Godot;
using Greyhaven;
using System;
using System.IO;
using System.Linq;
using Point = System.Drawing.PointF;

public partial class HarborGame
{
    private void RunSaveVerification()
    {
        chapterSaveDirectory = Path.Combine(Path.GetTempPath(), "greyhaven-save-test-" + Guid.NewGuid().ToString("N"));
        chapterSavesEnabled = true;
        try
        {
            VerifyOpeningProgress();
            VerifyBattleProgress();
            VerifyDispatchProgress();
            VerifyRelayProgress();
            VerifyShimenProgress();
            VerifyHighlandProgress();
            VerifyEndingPreviews();
            GD.Print("PASS: independent chapter saves, opening, battle orders, dispatches, closing, restart and invalid files.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
        finally
        {
            foreach (var chapter in CampaignChapter.Playable) File.Delete(ChapterProgressPath(chapter));
            File.Delete(BasinOutcomePath);
            if (Directory.Exists(chapterSaveDirectory)) Directory.Delete(chapterSaveDirectory);
        }
    }

    private void VerifyEndingPreviews()
    {
        ReturnToMissions();
        byte[] outcome = File.ReadAllBytes(BasinOutcomePath);
        foreach (var chapter in CampaignChapter.Playable)
        {
            ChooseChapter(chapter);
            string path = ChapterProgressPath(chapter);
            byte[] before = File.Exists(path) ? File.ReadAllBytes(path) : null;
            BeginEndingPreview();
            Expect(sequence.Departing && world.Won && !world.Lost && !ReadingRoadOrder &&
                chapterPreview == ChapterPreview.Ending && !CanControl, chapter.SaveId + " starts its ending preview");
            if (world.BasinOperation != null)
                Expect(world.BasinOperation.Orders.ReadCount == 5, "Quick finish settles all five orders");
            if (world.RelayMission)
                Expect(world.RelayStation.Side == 0 && world.RelayProgress == Campaign.RelayDuration,
                    "Relay preview completes the station objective");
            if (world.ShimenMission)
                Expect(world.Remaining(3) > 0 && world.ShimenEnemies == 0, "Shimen preview preserves the ally");
            WaitFor(() => sequence.Complete, chapter == CampaignChapter.Highland ? 340 : 220, chapter.SaveId + " closing reaches the result");
            UpdateInterface();
            Expect(Finished && nextChapter.Visible == (chapter.Next != null) && !message.Text.Contains("用时"),
                "Preview has the correct onward route without artificial stats");
            ReturnToMissions();
            Expect(chosenChapter == chapter && chapterPreview == ChapterPreview.None &&
                (before == null ? !File.Exists(path) : File.ReadAllBytes(path).SequenceEqual(before)) &&
                File.ReadAllBytes(BasinOutcomePath).SequenceEqual(outcome), "Preview preserves " + chapter.SaveId);
        }
        GD.Print("PASS: all ending previews play through and preserve chapter saves and campaign consequences.");
    }

    private void VerifyOpeningProgress()
    {
        LaunchChapter(CampaignChapter.Harbor);
        for (int i = 0; i < 80; i++) Simulate((float)MatchTempo.Step);
        var scene = world.HarborOperation.Scene;
        float elapsed = world.HarborOperation.Elapsed;
        ReturnToMissions();
        Expect(!started && resumeChapterButton.Visible && launchChapterButton.Text == "开始新进度", "Leaving the opening offers both progress choices");
        OpenChosenChapter();
        Expect(started && sequence.Opening && world.HarborOperation.Scene == scene &&
            world.HarborOperation.Elapsed == elapsed, "Continue resumes the opening at the saved scene and time");
        Simulate((float)MatchTempo.Step);
        Expect(world.HarborOperation.Elapsed > elapsed, "The recovered opening advances");
    }

    private void VerifyBattleProgress()
    {
        ReturnToMissions();
        LaunchChapter(CampaignChapter.Riverbend);
        WaitFor(() => sequence.CanTakeCommand, 80, "Riverbend handoff for save test");
        TakeCommand();
        var point = world.Home(0);
        var vehicle = world.Spawn("ifv", 0, point.X, point.Y);
        var passenger = world.Spawn("engineer", 0, point.X, point.Y);
        passenger.Carrier = vehicle;
        var factory = world.Spawn("factory", 0, point.X - 80, point.Y - 80);
        factory.Queue.Enqueue(Campaign.Info("tank"));
        factory.Work = 7.25f;
        factory.WorkPaid = 174;
        vehicle.Waypoints.Add(new Point(point.X + 40, point.Y));
        world.Funds[0] = 4321;
        SetSpeed(3);
        selected.Clear();
        selected.Add(vehicle);
        SaveGroup(3);
        view.Beacons.Add(point);
        view.Center(point, 1.8f);
        battleSeconds = 95;
        float time = world.Time;
        ReturnToMissions();
        Expect(HasChapterProgress(CampaignChapter.Harbor) && HasChapterProgress(CampaignChapter.Riverbend),
            "Harbor and Riverbend use independent slots");
        ResumeChosenChapter();
        var restored = world.Live(0).Single(p => p.Id == vehicle.Id);
        var works = world.Live(0).Single(p => p.Id == factory.Id);
        Expect(CanControl && battleSeconds == 95 && world.Time == time && multiplier == 3 &&
            world.Funds[0] == 4321 && view.Zoom == 1.8f && view.Beacons.Single() == point,
            "Continuing restores control, time, funds, camera and beacon");
        Expect(ReferenceEquals(restored.Passenger.Carrier, restored) && restored.Passenger.Id == passenger.Id &&
            ReferenceEquals(groups[3].Single(), restored) && ReferenceEquals(selected.Single(), restored) &&
            restored.Waypoints.SequenceEqual(vehicle.Waypoints), "Units, orders, passengers and control groups keep their links");
        Expect(ReferenceEquals(works.Queue.Peek(), Campaign.Info("tank")) && works.WorkPaid == 174 && works.Work == 7.25f,
            "The shared production queue and paid progress are restored");

        ReturnToMissions();
        LaunchChapter(CampaignChapter.Riverbend);
        Expect(sequence.Opening && world.Time == 0 && world.Funds[0] != 4321 &&
            ReadChapterProgress(activeChapter, ChapterProgressPath(activeChapter)).Sequence.Opening,
            "Starting new progress replaces the previous checkpoint");
    }

    private void VerifyRelayProgress()
    {
        LaunchChapter(CampaignChapter.Relay);
        Expect(world.BasinStrikeReport == 1 << 3, "The actual target faction is retained between chapters");
        WaitFor(() => sequence.Caption.Contains("铁轨卫队营地") && sequence.Caption.Contains("重火力"), 35,
            "The strike-aware relay guard line names the struck faction");
        WaitFor(() => sequence.CanTakeCommand, 48, "Relay reaches handoff for save test");
        TakeCommand();
        world.RelayStation.Side = 0;
        Simulate((float)MatchTempo.Step);
        float restoredProgress = world.RelayProgress;
        int stationId = world.RelayStation.Id;
        ReturnToMissions();
        Expect(HasChapterProgress(CampaignChapter.Relay), "Relay has an independent checkpoint");
        ResumeChosenChapter();
        Expect(activeChapter == CampaignChapter.Relay && CanControl && world.RelayStation.Id == stationId &&
            world.RelayStation.Side == 0 && world.RelayProgress == restoredProgress && restoredProgress > 0,
            "Relay resumes with the same station ownership and restoration progress");
    }

    private void VerifyShimenProgress()
    {
        ReturnToMissions();
        LaunchChapter(CampaignChapter.Shimen);
        Expect(world.BasinStrikeReport == 1 << 3 && sequence.Caption.Contains("重导弹"), "Shimen reads Basin's saved strike");
        WaitFor(() => sequence.CanTakeCommand, 75, "Shimen handoff for the checkpoint test");
        TakeCommand();
        Simulate((float)MatchTempo.Step);
        world.Funds[3] = 5412;
        var factory = world.Live(3).Single(unit => unit.T.Key == "factory");
        var scout = world.Live(0).Single(unit => unit.T.Key == "ifv");
        Expect(world.Move(scout, world.River.ShimenWorld(296, -8), false), "Record a live Shimen movement order");
        float time = world.Time;
        ReturnToMissions();
        Expect(HasChapterProgress(CampaignChapter.Shimen) && HasChapterProgress(CampaignChapter.Relay),
            "Shimen and Relay retain separate checkpoints");
        ResumeChosenChapter();
        Expect(CanControl && world.Time == time && world.Funds[3] == 5412 && world.BasinStrikeReport == 1 << 3 &&
            world.River.FreightYard && world.AreAllies(0, 3) && world.Explored(0, factory.P) && world.ShimenRadioFlags == 1 &&
            sequence.FieldRadio.Contains("共享视野") && world.Live(0).Single(unit => unit.Id == scout.Id).Path.SequenceEqual(scout.Path),
            "Shimen restores its teams, ally credits, one-shot radio, provenance and movement");
        VerifyShimenSight();

        WaitFor(() => world.Time >= 12, 18, "The yard guard takes station");
        var post = world.Live(3).Where(u => u.T.Key == "post").MaxBy(u => u.P.X);
        var entry = world.River.ShimenWorld(338, -20);
        var raider = world.Spawn("tank", 2, entry.X, entry.Y);
        world.Attack(raider, post);
        WaitFor(() => world.Live(3).Any(u => u.T.Foot && u.Target == raider && u.Path.Count > 0),
            3, "A guard leaves its post to intercept");
        int guardId = world.Live(3).First(u => u.T.Foot && u.Target == raider && u.Path.Count > 0).Id;
        ReturnToMissions();
        ResumeChosenChapter();
        var guard = world.Live(3).Single(u => u.Id == guardId);
        Expect(guard.Target?.Id == raider.Id, "The guard keeps its target across a save");
        var previous = guard.P;
        WaitFor(() => Campaign.Dist(previous, guard.P) >= Campaign.Tile, 6, "The guard resumes moving after load");

        foreach (var unit in world.Units.Where(unit => world.AreHostile(0, unit.Side))) unit.Hp = 0;
        WaitFor(() => sequence.Departing && ((ShimenSequence)sequence).Elapsed >= 8, 30, "Save in the departing convoy");
        var truckPositions = world.Live(3).Where(unit => unit.T.Key == "miner" && !unit.Mining && unit.Cargo > 0)
            .Select(unit => unit.P).ToArray();
        float elapsed = ((ShimenSequence)sequence).Elapsed;
        ReturnToMissions();
        ResumeChosenChapter();
        Expect(sequence.Departing && ((ShimenSequence)sequence).Elapsed == elapsed && truckPositions.Length == ShimenSequence.ConvoySize &&
            world.Live(3).Where(unit => unit.T.Key == "miner" && !unit.Mining && unit.Cargo > 0)
                .Select(unit => unit.P).SequenceEqual(truckPositions), "The loaded convoy resumes exactly where it left off");
        WaitFor(() => sequence.Complete, 36, "The resumed Shimen convoy reaches the debrief");
        GD.Print("PASS: Shimen save / independent slot, Basin report, teams, fog, radio, orders, departing convoy.");
    }

    private void VerifyDispatchProgress()
    {
        ReturnToMissions();
        LaunchChapter(CampaignChapter.Basin);
        WaitFor(() => sequence.CanTakeCommand, 130, "Basin handoff for save test");
        TakeCommand();
        var player = world.Live(0).First(p => world.Armed(p));
        foreach (var enemy in world.Units.Where(p => p.Alive && p.Side == 1).ToArray()) world.CombatKill(enemy, player);
        Simulate((float)MatchTempo.Step);
        UpdateInterface();
        Expect(ReadingRoadOrder, "A recovered order is open");
        var current = world.BasinOperation.Orders.Current;
        ReturnToMissions();
        ResumeChosenChapter();
        Expect(ReadingRoadOrder && world.BasinOperation.Orders.Current == current, "The same unread order reopens");
        Expect(world.Live(4).Count(unit => ReferenceEquals(unit.T, FactionVehicles.FlameType)) == 2 &&
            world.Live(4).Any(world.BasinOperation.IsCheckpointVehicle), "Basin signature units retain their types and guard orders");
        ReadRemainingOrders();
        WaitFor(() => world.HeavySupport.Driving && world.HeavySupport.Seconds > 2, 8, "Save during the heavy launcher entrance");
        float entrance = world.HeavySupport.Seconds;
        ReturnToMissions();
        ResumeChosenChapter();
        Expect(world.HeavySupport.Driving && world.HeavySupport.Seconds == entrance,
            "The launcher resumes the same point of arrival");
        WaitFor(() => world.HeavySupport.Stage == BasinHeavySupport.Phase.Ready, 14, "Restored launcher finishes deploying");
        var strikePoint = HeavyStrikePoint(3);
        Expect(world.HeavySupport.TryFire(strikePoint, view.Zoom), "The restored launcher accepts one target");
        WaitFor(() => world.HeavySupport.Stage == BasinHeavySupport.Phase.InFlight, 10, "Missile reaches flight before saving");
        ReturnToMissions();
        ResumeChosenChapter();
        Expect(world.HeavySupport.Stage == BasinHeavySupport.Phase.InFlight && world.HeavySupport.Target == strikePoint,
            "The in-flight strike keeps its target after restoring");
        WaitFor(() => world.HeavySupport.Stage == BasinHeavySupport.Phase.Spent, 12, "Restored strike lands");
        Expect(world.HeavySupport.HitFactions == 1 << 3 && !world.HeavySupport.TryFire(strikePoint, view.Zoom),
            "Restoring the strike consumes one charge and keeps its recorded target");
        WaitFor(() => !world.HeavySupport.ShowingImpact, 5, "The impact animation yields to the next dossier");
        ReadRemainingOrders();
        player = world.Live(0).First(p => world.Armed(p));
        foreach (var enemy in world.Units.Where(p => p.Alive && p.Side > 0 && !p.T.IsWall).ToArray())
            world.CombatKill(enemy, player);
        Simulate((float)MatchTempo.Step);
        UpdateInterface();
        ReadRemainingOrders();
        WaitFor(() => world.BasinOperation.Freight.Travel > Campaign.Tile, 20, "Train leaves before the closing checkpoint");
        float travel = world.BasinOperation.Freight.Travel;
        ReturnToMissions();
        ResumeChosenChapter();
        Expect(sequence.Departing && world.BasinOperation.Freight.Travel == travel &&
            world.BasinOperation.Orders.ReadCount == 5, "The train and acknowledged documents resume together");
        WaitFor(() => sequence.Complete, 100, "The recovered closing advances to the result");
        ReturnToMissions();
        Expect(!HasChapterProgress(CampaignChapter.Basin), "Finished missions no longer advertise an unfinished checkpoint");

        string path = ChapterProgressPath(CampaignChapter.Basin);
        File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
        bool rejected = false;
        try { ReadChapterProgress(CampaignChapter.Basin, path); }
        catch (Exception error) when (ProgressError(error)) { rejected = true; }
        Expect(rejected && !started && File.Exists(path), "An invalid save is rejected without changing the current session or file");
    }
}
