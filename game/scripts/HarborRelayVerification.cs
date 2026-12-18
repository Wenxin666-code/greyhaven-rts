using Godot;
using Greyhaven;
using System;
using System.IO;
using System.Linq;
using Point = System.Drawing.PointF;

public partial class HarborGame
{
    // Isolate the holdout from the long climb. Enemy production, navigation,
    // weapons and engineer recapture remain the real campaign simulation.
    private static void PrepareRelayHoldout(Campaign battle, int tanks)
    {
        battle.PrepareBattleNavigation();
        var center = battle.RelayStation.P;
        foreach (var unit in battle.Units.Where(u => u.Side == 1 && !u.T.Building && Campaign.Dist(u.P, center) < 32 * Campaign.Tile))
            unit.Hp = 0;
        foreach (var key in Enumerable.Repeat("tank", tanks).Concat(Enumerable.Repeat("squad", 6)).Concat(Enumerable.Repeat("at", 4)))
        {
            bool placed = false;
            for (int ring = 3; ring < 19 && !placed; ring++)
                for (int i = 0; i < 24 && !placed; i++)
                {
                    double angle = i * Math.PI / 12;
                    var p = new Point(center.X + (float)Math.Cos(angle) * ring * Campaign.Tile,
                        center.Y + (float)Math.Sin(angle) * ring * Campaign.Tile);
                    var probe = new Piece { T = Campaign.Info(key), Side = 0, Hp = 100, P = p };
                    if (!battle.Terrain.Walkable((int)(p.X / Campaign.Tile), (int)(p.Y / Campaign.Tile)) ||
                        battle.Units.Any(u => u.Deployed && Campaign.Dist(u.P, p) < 2 * Campaign.Tile) ||
                        !battle.CanMoveTo(probe, p)) continue;
                    battle.Guard(battle.Spawn(key, 0, p.X, p.Y));
                    placed = true;
                }
            Expect(placed, "Place holdout defender " + key);
        }
        battle.RelayStation.Side = 0;
    }

    private static Campaign RoundTripRelay(Campaign battle)
    {
        using var data = new MemoryStream();
        BattleStateArchive.Save(data, battle, new RelaySequence(battle));
        data.Position = 0;
        var restored = new Campaign(relay: true);
        BattleStateArchive.Restore(data, restored, new RelaySequence(restored));
        return restored;
    }

    private static void VerifyRelayCounterattack()
    {
        var battle = new Campaign(relay: true);
        PrepareRelayHoldout(battle, 10);
        // An unfinished defense must be canceled and its paid work refunded.
        Expect(battle.StartConstruction(Campaign.Info("post"), 1), "Enemy defense starts before mobilization");
        battle.Construction(1, 1).Paid = 100;
        battle.Construction(1, 1).Work = 1;
        var factory = battle.Live(1).Single(u => u.T.Key == "factory");
        factory.Queue.Enqueue(Campaign.Info("miner"));
        factory.Work = 3;
        factory.WorkPaid = 50;
        for (int i = 0; i < 30 / MatchTempo.Step; i++) battle.Tick((float)MatchTempo.Step);
        Expect(battle.Construction(1, 1) == null &&
            !battle.Live(1).Any(u => !u.T.Building && u.GuardHome.HasValue) &&
            battle.Live(1).Count(u => u.T.Key == "post") == 1 && battle.RelayCounterattacks >= 2 &&
            !factory.Queue.Any(t => t.Key == "miner" || t.Key == "mcv"),
            "A lost station releases the mobile garrison and cancels new defenses");
        while (battle.RelayProgress < 179 && battle.Time < 190 && !battle.Won && !battle.Lost) battle.Tick((float)MatchTempo.Step);
        Expect(battle.RelayProgress >= 179 && !battle.RelaySupportResolved, "No support before half restoration");
        battle = RoundTripRelay(battle);
        int lastId = battle.Units.Max(u => u.Id);
        while (!battle.RelaySupportResolved && battle.Time < 185 && !battle.Won && !battle.Lost) battle.Tick((float)MatchTempo.Step);
        var support = battle.Live(1).Where(u => u.Id > lastId && u.T.Key == "tank").ToArray();
        Expect(battle.RelaySupportGranted && support.Length == Campaign.RelaySupportTanks &&
            support.All(u => new[] { new Point(5, 2), new Point(0, 5), new Point(-5, 0), new Point(0, -5) }
                .Any(offset => battle.CanMoveTo(u, new Point(battle.RelayStation.P.X + offset.X * Campaign.Tile,
                    battle.RelayStation.P.Y + offset.Y * Campaign.Tile)))),
            "Half restoration immediately delivers ten tanks on a reachable road after resuming a save");
        int[] supportIds = support.Select(u => u.Id).ToArray();
        float supportAt = battle.RelaySupportAt;
        battle = RoundTripRelay(battle);
        Expect(battle.RelaySupportAt == supportAt && battle.RelaySupportGranted &&
            supportIds.All(id => battle.Units.Any(u => u.Id == id)), "Support survives a checkpoint with the same units");
        battle.RelayStation.Side = 1;
        battle.Tick((float)MatchTempo.Step);
        battle.RelayStation.Side = 0;
        float firstFire = -1;
        for (int i = 0; i < 70 / MatchTempo.Step && !battle.Won && !battle.Lost; i++)
        {
            battle.Tick((float)MatchTempo.Step);
            if (firstFire < 0 && battle.Live(1).Any(u => supportIds.Contains(u.Id) && u.FiredAt >= supportAt &&
                Campaign.Dist(u.P, battle.RelayStation.P) < 24 * Campaign.Tile)) firstFire = battle.Time;
        }
        Expect(firstFire > supportAt && firstFire - supportAt < 60 &&
            battle.RelaySupportAt == supportAt && battle.Units.Count(u => supportIds.Contains(u.Id)) == supportIds.Length,
            "The same one-off convoy fires within sixty game seconds and recapture does not duplicate it");
        var defeated = new Campaign(relay: true);
        foreach (var unit in defeated.Units.Where(u => u.Side == 1 && u != defeated.RelayStation)) unit.Hp = 0;
        defeated.RelayStation.Side = 0;
        defeated.Tick(181);
        Expect(defeated.RelaySupportResolved && !defeated.RelaySupportGranted &&
            !defeated.Live(1).Any(), "A defeated enemy receives no new convoy");
        GD.Print($"PASS: Relay counterattack / mobile mobilization, military spending, one-off ten-tank support, checkpoint before/after half, no revival. Support fire after {firstFire - supportAt:F1} game seconds.");
    }

    private static void VerifyDepartureRoute(RelayConvoy convoy)
    {
        var last = convoy.Lead.P;
        bool bridge = false;
        int crossings = 0;
        bool onTrack = false;
        for (int i = 0; i <= 1020; i++)
        {
            convoy.Position(i / 1020f, 0);
            Expect(i == 0 || Campaign.Dist(last, convoy.Lead.P) < .2f * Campaign.Tile, "The convoy advances continuously");
            last = convoy.Lead.P;
            foreach (var unit in new[] { convoy.Lead, convoy.Escort })
            {
                var x = (int)MathF.Floor(unit.P.X / Campaign.Tile);
                var y = (int)MathF.Floor(unit.P.Y / Campaign.Tile);
                var cell = convoy.Arrival.River.At(x, y);
                Expect(cell is { Tree: false, Cliff: false, Ground: RiverbendMap.Surface.Road or
                    RiverbendMap.Surface.Ramp or RiverbendMap.Surface.Bridge }, $"Convoy leaves pavement at {x},{y}");
                if (unit != convoy.Lead) continue;
                bridge |= cell.Ground == RiverbendMap.Surface.Bridge;
                if (cell.Railroad && !onTrack) crossings++;
                onTrack = cell.Railroad;
            }
        }
        Expect(bridge && crossings == 1 && convoy.Lead.P == new Point(289 * Campaign.Tile, -10 * Campaign.Tile) &&
            convoy.Escort.P == new Point(285 * Campaign.Tile, -9 * Campaign.Tile), "Bridge, one crossing and both parking bays");
    }

    private static void VerifyFreightTrack(RiverbendMap arrival, RiverbendMap battle)
    {
        var line = RiverbendMap.MainTrack;
        for (int i = 1; i < line.Length; i++)
        {
            int steps = (int)Math.Ceiling(Campaign.Dist(line[i - 1], line[i]) * 8);
            for (int j = 0; j <= steps; j++)
            {
                var p = HarborOperation.Glide(line[i - 1], line[i], (float)j / steps);
                int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y);
                var local = battle.ShimenCell(x, y);
                if (battle.WithinRadar(local.X, local.Y))
                    Check(battle.At(local.X, local.Y));
                if (arrival.WithinRadar(x, y))
                    Check(arrival.At(x, y));
                void Check(RiverbendMap.Cell cell) =>
                    Expect(cell is { Railroad: true, Tree: false, Cliff: false, Height: 0 } &&
                        cell.Ground != RiverbendMap.Surface.Water, $"Track unsupported at {x},{y}");
            }
        }
        for (int y = -19; y <= 36; y++)
        for (int x = 240; x <= 342; x++)
        {
            var local = battle.ShimenCell(x, y);
            if (!battle.WithinRadar(local.X, local.Y) || !arrival.WithinRadar(x, y)) continue;
            var a = arrival.At(x, y);
            var b = battle.At(local.X, local.Y);
            Expect(a.Ground == b.Ground && a.Height == b.Height && a.Tree == b.Tree && a.Cliff == b.Cliff &&
                a.Railroad == b.Railroad && a.Variation == b.Variation, $"Arrival terrain changed at {x},{y}");
        }
        GD.Print("PASS: Full descent, creek bridge, grade crossing, track bed and shared Shimen terrain.");
    }

    private async void CaptureRelayRoute()
    {
        try
        {
            GetWindow().Size = new Vector2I(1472, 819);
            focused = false;
            OpenFront(FrontPage.Missions);
            ChooseChapter(CampaignChapter.Basin);
            OpenMapViewer();
            await SaveFrame("00-basin-map-preview");
            CloseMapViewer();
            ChooseChapter(CampaignChapter.Relay);
            OpenMapViewer();
            await SaveFrame("00-relay-map-preview");
            ResetChapter(true, CampaignChapter.Basin);
            WaitFor(() => sequence.CanTakeCommand, 180, "Basin handoff for the transition capture");
            TakeCommand();
            foreach (var enemy in world.Units.Where(unit => unit.Side > 0)) enemy.Hp = 0;
            Simulate((float)MatchTempo.Step);
            UpdateInterface();
            ReadRemainingOrders();
            await CaptureAt(() => world.BasinOperation.Freight.Engine.Position.X >= 320 * Campaign.Tile,
                "00-basin-rail-and-mountain-road");
            ResetChapter(true, CampaignChapter.Relay);
            await SaveFrame("00-relay-mountain-entry");
            ReturnToMissions();
            ChooseChapter(CampaignChapter.Relay);
            Expect(relayRoutePreviewButton.IsVisibleInTree(), "The chapter four menu offers the transition preview");
            BeginRelayRoutePreview();
            var relay = (RelaySequence)sequence;
            await CaptureAt(() => relay.SceneElapsed >= 27.8f, "01-relay-muster");
            await CaptureAt(() => relay.SceneElapsed >= 31, "01-relay-downhill");
            await CaptureAt(() => relay.SceneElapsed >= 34.98f, "02-relay-seam");
            await CaptureAt(() => relay.ShowingShimen, "03-shimen-seam");
            await CaptureAt(() => relay.SceneElapsed >= 37.8f, "03-shimen-bridge");
            await CaptureAt(() => relay.SceneElapsed >= 40, "03-shimen-grade");
            await CaptureAt(() => relay.SceneElapsed >= 41.5f, "03-shimen-crossing");
            await CaptureAt(() => relay.SceneElapsed >= 45, "04-shimen-parking");
            await CaptureAt(() => relay.SceneElapsed >= 48.8f, "04-shimen-arrival");
            Expect(view.World.River.IsShimenArrival && !CanControl && chapterPreview == ChapterPreview.RelayRoad,
                "The preview shows the freight scene without starting a fifth battle");
            ReturnToMissions();
            Expect(!started && chosenChapter == CampaignChapter.Relay && relayRoutePreviewButton.IsVisibleInTree(),
                "The preview returns to the chapter four menu");
            ResetChapter(true, CampaignChapter.Shimen);
            await SaveFrame("05-shimen-opening");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async void CaptureRelayPressure()
    {
        try
        {
            ResetChapter(true, CampaignChapter.Relay);
            GetWindow().Size = new Vector2I(1472, 819);
            focused = false;
            WaitFor(() => sequence.CanTakeCommand, 42, "Relay demo handoff");
            TakeCommand();
            PrepareRelayHoldout(world, 6);
            foreach (float time in new[] { 179f, 181f, 220f, 245f, 290f })
            {
                WaitFor(() => world.Time >= time, 190, "Relay demo stage");
                view.Center(world.RelayStation.P);
                UpdateInterface();
                await SaveFrame("relay-pressure-" + (int)time);
                GD.Print($"DEMO t={world.Time:F1} progress={world.RelayProgress:F1} station={world.RelayStation.Side} enemyNear={world.Live(1).Count(u => !u.T.Building && u.T.Hit > 0 && Campaign.Dist(u.P, world.RelayStation.P) < 15 * Campaign.Tile)} funds={world.Funds[1]}");
            }
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }
}
