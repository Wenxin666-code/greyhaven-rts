using Godot;
using Greyhaven;
using System;
using System.Linq;
using Point = System.Drawing.PointF;

public partial class HarborGame
{
    private static void Expect(bool result, string description)
    {
        if (!result) throw new InvalidOperationException(description);
    }

    private void WaitFor(Func<bool> condition, float gameSeconds, string description)
    {
        for (int i = 0; i < gameSeconds / MatchTempo.Step && !condition(); i++)
            Simulate((float)MatchTempo.Step);
        Expect(condition(), description + " · " + world.Radio);
    }

    private async void RunVerification()
    {
        try
        {
            if (OS.GetCmdlineUserArgs().Contains("--audio-only"))
            {
                await VerifyBattleAudio();
                await VerifyCommandAudio();
                await VerifySceneAudio();
                await VerifyMusic();
                GetTree().Quit();
                return;
            }
            OpenFront(FrontPage.Missions);
            Expect(missionPanel.Visible && !startPanel.Visible, "Mission selection opens before the prologue");
            ResetChapter(true);
            var operation = world.HarborOperation;
            var vehicle = operation.CommandVehicle;
            Expect(!sequence.TakeCommand(), "No early handoff");
            WaitFor(() => sequence.CanTakeCommand, 180, "Opening reached handoff");
            Expect(operation.TruckDetained && operation.GateBlocked && operation.CargoOutside && operation.RampOpen == 1, "Opening state survives");
            var neutral = operation.RoadVehicle;
            Expect(neutral.Side < 0 && world.Units.Contains(neutral) && !world.CanMoveTo(vehicle, neutral.P), "Neutral truck blocks its occupied cell");
            TakeCommand();
            Expect(CanControl && selected.Single() == vehicle && vehicle.Carrier == null, "Play reuses the actual squad from the landing");
            Expect(world.Explored(0, RiverbendMap.PortPoint(34, 37)) && !world.Explored(0, world.Harbor.P), "Starting vision");
            var origin = view.Screen(vehicle.P);
            Expect(Campaign.Dist(view.Ground(origin), vehicle.P) < .01f && view.Pick(origin) == vehicle, "Projected actor can be clicked");
            Expect(!radar.Visible, "Radar hidden before commissioning");
            HandleKey(new InputEventKey { PhysicalKeycode = Key.Key1, CtrlPressed = true });
            selected.Clear();
            HandleKey(new InputEventKey { PhysicalKeycode = Key.Key1 });
            Expect(selected.Single() == vehicle && multiplier == 1, "Control group keeps the existing number keys");
            var blocked = view.Screen(RiverbendMap.PortPoint(12, 46));
            Expect(DescribePointer(blocked, false, false, false).Kind == PointerKind.Blocked, "Water has a blocked cursor");
            MapClick(blocked, false, false, false);
            Expect(selected.Single() == vehicle && vehicle.Path.Count == 0, "A rejected order preserves the selection and route");

            Deploy(vehicle);
            WaitFor(() => world.Lesson == 1, 14, "Deploy");
            BuildForVerification("power", 20, 38);
            BuildForVerification("refinery", 29, 37);
            WaitFor(() => world.OreReceipts[0] >= Campaign.LoadValue, 175, "First real delivery");
            BuildForVerification("barracks", 23, 43);
            var rifle = Campaign.Info("squad");
            ProductionClick(rifle, false, 5);
            var barracks = world.Live(0).Single(p => p.T.Key == "barracks");
            Expect(barracks.Queue.Count == 5, "Shift batch fills the actual barracks queue");
            OpenQueue();
            Expect(queueOpen && queueCounter.Text.StartsWith("1/2", StringComparison.Ordinal), "Queue pages follow the actual orders");
            ChangeQueuePage(1);
            CancelQueueOrder(queueRows[0]);
            Expect(barracks.Queue.Count == 4, "Queue cancel deletes the selected order");
            ProductionClick(rifle, true, 5);
            Expect(barracks.Queue.Count == 1 && barracks.ProductionPaused, "Right-click batch pauses the last order");
            ProductionClick(rifle, false);
            Expect(!barracks.ProductionPaused, "Click resumes production");
            SetTab(2);
            var rally = RiverbendMap.PortPoint(25, 42);
            Expect(world.CanRallyTo(barracks, rally), "Tutorial barracks has a reachable rally");
            selected.Clear();
            selected.Add(barracks);
            MapClick(view.Screen(rally), false, false, false);
            Expect(barracks.Rally is Point rallyPoint && Campaign.Dist(rallyPoint, rally) < .1f, "Rally is set from a battlefield click");
            WaitFor(() => world.InfantryDelivered > 0, 30, "Rifleman production");
            BuildForVerification("factory", 28, 43);
            ProductionClick(Campaign.Info("ifv"), false);
            WaitFor(() => world.VehiclesDelivered > 0, 65, "IFV production");

            selected.Clear();
            selected.AddRange(world.Live(0).Where(u => world.Armed(u) && !u.T.Building));
            view.Center(RiverbendMap.PortPoint(56.3f, 30.3f));
            MapClick(view.Screen(RiverbendMap.PortPoint(56.3f, 30.3f)), true, true, false);
            Expect(selected.Any(p => p.Path.Count > 0), "Attack-move issued from a screen point");
            WaitFor(() => world.Won, 250, "Clear port defenders");
            WaitFor(() => operation.Scene == HarborScene.Complete, 210, "Departure reaches results");
            Expect(operation.GateLift == 1 && !operation.GateBlocked, "Victory reopened the gate");
            UpdateInterface();
            GD.Print("PASS: Godot chapter one / opening, in-world handoff and picking, construction, mine delivery, infantry and vehicle production, attack-move, victory, departure.");
            Expect(nextChapter.IsVisibleInTree(), "Chapter one offers the next mission");
            VerifyRiverbend();
            VerifyRiverbendGuardOrders();
            VerifyInfantryOrders();
            VerifyAutomaticTargeting();
            VerifyCrushing();
            VerifyWalls();
            VerifyBasin();
            VerifyRelay();
            VerifyRelayDefenseBonus();
            VerifyRelayCounterattack();
            VerifyShimen();
            VerifyHighlandDefense();
            if (AudioServer.GetDriverName() == "Dummy")
            {
                await VerifyBattleAudio();
                await VerifyCommandAudio();
                await VerifySceneAudio();
                await VerifyMusic();
            }
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async System.Threading.Tasks.Task VerifyMusic()
    {
        using var score = new CampaignMusic(view);
        using var capture = new AudioEffectCapture { BufferLength = 2 };
        AudioServer.AddBusEffect(score.BusIndex,capture);
        async System.Threading.Tasks.Task<float> Peak()
        {
            capture.ClearBuffer();
            await ToSignal(GetTree().CreateTimer(.39), SceneTreeTimer.SignalName.Timeout);
            int count = capture.GetFramesAvailable();
            Expect(count > 0, "Music bus mixed");
            return capture.GetBuffer(count).Max(v => Math.Max(Math.Abs(v.X),Math.Abs(v.Y)));
        }
        void Listen(int n=1)
        {
            for (int i=0;i<n;i++) score.Update(world,sequence,.1f,false);
        }
        Expect(score.ClipCount == 11,"All score cues are embedded");
        score.SetVolume(0);
        score.Signature();
        Expect(score.Starts == 0 && AudioServer.IsBusMute(score.BusIndex),"Music disabled at startup");
        score.SetVolume(50);
        score.Signature();
        float signature = await Peak();
        Expect(signature > .002f && signature < 1, "Studio signature mixed");
        for (int i=0;i<18;i++) score.Front(false,.1f);
        Expect(score.Current == CampaignMusic.Cue.Menu && score.Starts == 2, "Menu keeps its place");
        for (int i=0;i<18;i++) score.Front(true,.1f);
        Expect(score.Current == CampaignMusic.Cue.Briefing && score.Starts == 3, "Briefing music");
        ResetChapter(true,CampaignChapter.Highland);
        SkipOpening();
        var hill = world.Highland;
        var hidden = world.Units.First(u=>u.Side>0 && !world.Visible(u));
        hidden.Target = hill.Tower;
        hidden.FiredAt = world.VisualTime;
        Listen(24);
        Expect(score.Current == CampaignMusic.Cue.Field && score.Layer(1)==0, "Hidden fire does not change score");
        float quiet = await Peak();
        Expect(quiet > .001f && quiet < 1, "Audible field bed");
        int starts = score.Starts;
        float position = score.Position;
        score.Suspend(true);
        Expect(AudioServer.IsBusMute(score.BusIndex), "Suspend music on pause or focus loss");
        score.Suspend(false);
        hill.Guns[0].FiredAt = world.VisualTime;
        Listen(22);
        Expect(score.Layer(1)>.8f && score.Layer(2)==0, "Skirmish, no full assault");
        foreach (var p in world.Live(0).Where(p=>p.T.Building).Take(4)) p.HitAt=world.VisualTime;
        Listen(22);
        float storm = await Peak();
        Expect(storm > .002f && storm < 1 && score.Starts == starts && score.Layer(2)>.8f && score.Layer(3)>.7f,
            "Assault and summit counterpoint on one transport");
        world.TickVisuals(10);
        Listen(135);
        Expect(score.Layer(1)==0 && score.Layer(2)==0 && score.Layer(3)==0 && score.Starts==starts,
            "Quiet recovery without restarting score");
        hill.Frames = HighlandOperation.Broadcast*60;
        Listen(22);
        Expect(score.Layer(3)>.7f, "Final broadcast cue");
        world.CompleteTestObjectives();
        world.TickVisuals(Campaign.BuildingDestructionSeconds+.3f);
        Expect(sequence.BeginDeparture(view.CameraPosition), "Score epilogue");
        sequence.Tick(106*MatchTempo.DefaultRate);
        Listen(18);
        Expect(score.Current == CampaignMusic.Cue.Epilogue,"Epilogue cue");
        float outro = await Peak();
        Expect(outro > .001f && outro < 1 && score.Position >= 105,"Score follows skipped narration");
        sequence.Tick(43*MatchTempo.DefaultRate);
        Listen(20);
        Expect(score.Current == CampaignMusic.Cue.Credits, "Credits cue");
        sequence.Tick(14*MatchTempo.DefaultRate);
        Listen(18);
        Expect(score.Current == CampaignMusic.Cue.Silence, "No second ending after credits");
        ResetChapter(true,CampaignChapter.Relay);
        SkipOpening();
        world.CompleteTestObjectives();
        world.TickVisuals(Campaign.BuildingDestructionSeconds+.3f);
        Expect(sequence.BeginDeparture(view.CameraPosition), "Victory score after relay convoy");
        sequence.Tick(50*MatchTempo.DefaultRate);
        Listen(18);
        starts = score.Starts;
        Listen(12);
        Expect(score.Current == CampaignMusic.Cue.Victory && score.Starts == starts, "Victory plays once");
        ResetChapter(true,CampaignChapter.Harbor);
        SkipOpening();
        world.Lost = true;
        world.TickVisuals(Campaign.BuildingDestructionSeconds+.3f);
        Listen(18);
        Expect(score.Current == CampaignMusic.Cue.Defeat,"Defeat cue");
        GD.Print($"PASS: Music / 11 stereo clips, peaks {signature:F3}/{quiet:F3}/{storm:F3}/{outro:F3}, field position {position:F2}, fog, transition, recovery and credits.");
    }

    private async System.Threading.Tasks.Task VerifySceneAudio()
    {
        using var audio = new SceneAudio(view);
        using var capture = new AudioEffectCapture { BufferLength = 2 };
        AudioServer.AddBusEffect(audio.BusIndex, capture);
        void Listen() => audio.Update(world, sequence, .1f);
        void Begin(CampaignChapter chapter)
        {
            ResetChapter(true, chapter);
            Listen();
        }
        void AdvanceOpening(float seconds)
        {
            for (int i = 0; i < Math.Round(seconds * 10); i++)
            {
                sequence.Tick(.1f * MatchTempo.DefaultRate);
                Listen();
            }
        }
        Expect(audio.ClipCount == 37, "Complete scenery bank");
        audio.SetVolume(0);
        Begin(CampaignChapter.Harbor);
        Expect(!audio.Active("surf") && AudioServer.IsBusMute(audio.BusIndex), "Silent scenery");
        audio.SetVolume(75);
        Listen();
        var op = world.HarborOperation;
        WaitFor(() => op.Scene == HarborScene.QuayWork && op.Elapsed > 1.5f, 60, "Quay camera");
        Listen();
        Expect(audio.Active("surf") && audio.Active("hoist") && audio.HasPlayed("foggy"), "Port sounds");
        await ToSignal(GetTree().CreateTimer(.36), SceneTreeTimer.SignalName.Timeout);
        int frames = capture.GetFramesAvailable();
        Expect(frames > 0, "Scenery bus mixed");
        float peak = capture.GetBuffer(frames).Max(v => Math.Max(Math.Abs(v.X), Math.Abs(v.Y)));
        Expect(peak > .002f && peak < 1, "Scenery bus has headroom");
        WaitFor(() => op.Scene == HarborScene.Blackout && !op.PortOnline, 90, "Port blackout");
        Listen();
        Expect(audio.HasPlayed("cargo") && audio.HasPlayed("cutout"), "Cargo transfer and outage");
        int count = audio.PlayCount;
        audio.Reset();
        Listen();
        Expect(audio.PlayCount == count, "No replay when resuming after blackout");
        WaitFor(() => op.Scene == HarborScene.ApproachShore && op.Elapsed > 7.1f, 120, "Berthing");
        Listen();
        WaitFor(() => op.Scene == HarborScene.LowerRamp && op.Elapsed > 1.55f, 20, "Landing ramp");
        Listen();
        Expect(audio.HasPlayed("berth") && audio.HasPlayed("ramp"), "Landing cues");

        Begin(CampaignChapter.Riverbend);
        Expect(audio.Active("river") && !audio.Active("surf"), "River replaces surf");
        SkipOpening();
        var span = world.RiverbendOperation.Bridge;
        var point = RiverbendMap.PortPoint(span.Left + 1, span.Top + 1);
        var tank = world.Spawn("tank", 0, point.X, point.Y);
        view.Focus(point);
        Listen();
        tank.P = new Point(point.X + 2*Campaign.Tile, point.Y);
        Listen();
        Expect(audio.HasPlayed("deck"), "Bridge expansion joints");
        count = audio.PlayCount;
        tank.P = point;
        Listen();
        Expect(audio.PlayCount == count, "Bridge cues throttled");

        Begin(CampaignChapter.Basin);
        AdvanceOpening(5);
        Expect(audio.HasPlayed("crossing"), "Rail crossing bell");
        audio.Update(world, sequence, .1f, true);
        audio.Update(world, sequence, .1f, true);
        Expect(audio.HasPlayed("papers"), "Captured order");
        Begin(CampaignChapter.Relay);
        SkipOpening();
        Listen();
        world.RelayStation.Side = 0;
        Listen();
        world.RelayStation.Side = 1;
        Listen();
        Expect(audio.HasPlayed("unlock") && audio.HasPlayed("broken"), "Station takeover and recapture");
        Begin(CampaignChapter.Shimen);
        AdvanceOpening(3);
        Expect(audio.HasPlayed("braking") && audio.HasPlayed("points"), "Yard braking and points");
        Begin(CampaignChapter.Highland);
        count = audio.PlayCount;
        AdvanceOpening(21);
        Expect(audio.Active("hoist") && audio.HasPlayed("cargo"), "Highland delivery");
        AdvanceOpening(7);
        Expect(audio.PlayCount-count == ShimenSequence.ConvoySize, "Exactly one landing per load");
        // Simulated time advances faster than the audio driver. Release the eight
        // unloading voices as a pause would, then resume before construction.
        audio.Reset();
        Listen();
        AdvanceOpening(23);
        Expect(audio.Active("construction") && audio.HasPlayed("bolts"), "Highland assembly");
        SkipOpening();
        audio.Reset();
        Listen();
        world.Highland.Frames = HighlandOperation.PublicChannel * 60;
        Listen();
        world.Highland.Frames = HighlandOperation.StandDownTimes[3].Listen * 60;
        Listen();
        count = audio.PlayCount;
        world.Highland.Frames += 24 * 60;
        Listen();
        Expect(audio.PlayCount == count, "One patch per station, not per sentence");
        world.Highland.Frames = HighlandOperation.StandDownTimes[1].Listen * 60;
        Listen();
        Expect(audio.HasPlayed("unlock") && audio.HasPlayed("patch") && audio.HasPlayed("standdown"),
            "Public channel, station reports and ceasefire");
        audio.Reset();
        count = audio.PlayCount;
        Listen();
        Expect(count == audio.PlayCount, "No channel replay on load");
        audio.Update(world,sequence,.1f,false,RadioFace.Xu);
        Expect(audio.HasPlayed("radioon"), "Open the receiver at the start of a call");
        count = audio.PlayCount;
        audio.Update(world,sequence,.15f);
        audio.Update(world,sequence,.2f,false,RadioFace.Xu);
        audio.Update(world,sequence,.2f,false,RadioFace.Xu);
        Expect(count == audio.PlayCount, "Brief breaks within a call do not cycle the receiver");
        audio.Update(world,sequence,.1f,false,RadioFace.Liang);
        Expect(audio.HasPlayed("radioswitch"), "A second speaker takes the channel");
        await ToSignal(GetTree().CreateTimer(.34),SceneTreeTimer.SignalName.Timeout);
        audio.Update(world,sequence,.4f);
        Expect(audio.HasPlayed("radiooff"), "Close the receiver after the last speaker");
        audio.Reset();
        count = audio.PlayCount;
        audio.Update(world,sequence,.1f,false,RadioFace.Liang);
        Expect(count == audio.PlayCount, "Resume in the middle of a sentence without switching the radio");
        GD.Print($"PASS: {audio.ClipCount} campaign sounds, six chapters, skip, resume, mix and mute. Peak {peak:F3}.");
    }

    private async System.Threading.Tasks.Task VerifyBattleAudio()
    {
        Expect(AudioServer.GetDriverName() == "Dummy", "Audio verification requires silent output");
        SetProcess(false);
        ResetChapter(true, CampaignChapter.Highland);
        SkipOpening();
        using var audio = new BattleAudio(view);
        Expect(audio.ClipCount == 71, "All battle clips embedded");
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        using var capture = new AudioEffectCapture { BufferLength = 2 };
        AudioServer.AddBusEffect(audio.BusIndex, capture);
        audio.SetVolume(0);
        Expect(AudioServer.IsBusMute(audio.BusIndex), "Combat volume off");
        audio.SetVolume(.75f);
        var center = world.Highland.Tower.P;
        view.Center(BattlefieldView.ElevatedCenter(center, world.River.SummitLevel), .8f);
        audio.Update(true, .1f);
        var hidden = world.Units.First(u => u.Side > 0 && !world.Explored(0, u.P)).P;
        view.Focus(hidden);
        world.Shots.Add(new Shot { A = hidden, B = hidden, Weapon = "tank", Side = 1, Id = 1 });
        audio.Update(true, .1f);
        Expect(audio.PlayCount == 0, "No sound from a concealed tank under the camera");
        view.Focus(center);
        for (int i = 2; i < 102; ++i)
            world.Shots.Add(new Shot { A = center, B = center, Weapon = "tank", Id = i });
        audio.Update(true, .1f);
        Expect(audio.PlayCount == 2 && audio.HasPlayed("tank") && audio.HasPlayed("direct"), "One muzzle and impact for simultaneous fire");
        await ToSignal(GetTree().CreateTimer(.46), SceneTreeTimer.SignalName.Timeout);
        int frames = capture.GetFramesAvailable();
        Expect(frames > 0, "Audio driver has mixed the game bus");
        float peak = capture.GetBuffer(frames).Max(v => Math.Max(Math.Abs(v.X), Math.Abs(v.Y)));
        Expect(peak > .005f && peak < 1, "Audible, unclipped stereo output");
        audio.Update(false, .1f);
        audio.Update(true, .2f);
        Expect(audio.PlayCount == 2, "Do not replay an old burst after pause or load");
        world.Shots.Clear();
        var tank = world.Spawn("tank", 0, center.X, center.Y);
        audio.Update(true, .1f);
        tank.P = new Point(center.X + 4, center.Y);
        audio.Update(true, .1f);
        Expect(audio.HasPlayed("start"), "Moving nearby tank starts a track loop");
        audio.Update(true, .25f);
        Expect(audio.HasPlayed("brake"), "Stationary column brakes once");

        // Follow the actual highland camera cut and damage event, including
        // the switch from the launcher to the target during flight.
        var scene = (HighlandSequence)sequence;
        world.JumpHighland(HighlandOperation.StrikeAt-1);
        foreach (var (time, cue) in new[] { (3f,"erect"), (11.7f,"ignition"), (14.5f,"incoming"), (15.1f,"blast") })
        {
            WaitFor(() => scene.Striking && scene.Elapsed >= time, 20, "Missile sound timeline");
            CenterSequence();
            audio.Update(true, .15f);
            Expect(audio.HasPlayed(cue), $"Expected missile {cue} at {time}s");
        }
        audio.Update(true, .15f);
        Expect(audio.HasPlayed("gunfall"), "Emplacement destruction uses the heavy wreck");
        VerifyFieldAudio(audio);
        VerifySpatialMix(audio);
        if (OS.GetCmdlineUserArgs().Contains("--mix-preview")) await RecordMix(audio);
        GD.Print($"PASS: Combat audio / {audio.ClipCount} clips, {frames} silent-driver frames, peak={peak:F3}, fog, volley, pause, traffic and strike.");
    }

    private Point SoundPosition(float offset)
    {
        var at = world.Highland.Tower.P;
        float shift = offset * view.Area.Size.X / (4*BattlefieldView.Axis*view.Zoom);
        return new(at.X+shift,at.Y-shift);
    }

    private void VerifySpatialMix(BattleAudio audio)
    {
        audio.Reset();
        ResetChapter(true,CampaignChapter.Highland);
        SkipOpening();
        view.Center(BattlefieldView.ElevatedCenter(world.Highland.Tower.P,world.River.SummitLevel),1.4f);
        void Tick(bool talking=false) => audio.Update(true,.12f,talking);
        int reports = AudioServer.GetBusIndex("Gunfire");
        Tick();
        Expect(AudioServer.GetBusEffectCount(reports)==2 && AudioServer.GetBusSend(reports)=="Battle",
            "Highland reflections return to the battle mixer");
        int before = audio.PlayCount;
        foreach (float x in new[] {1.84f, .1f})
            world.Shots.Add(new Shot { Id=3000+world.Shots.Count, A=SoundPosition(x), B=SoundPosition(x), Weapon="tank" });
        Tick();
        Expect(audio.PlayCount >= before+3,"Distant fire does not suppress a simultaneous foreground shot");
        var convoy = Enumerable.Range(0,12).Select(i => world.Spawn(i%2==0?"tank":"arty",0,
            world.Highland.Tower.P.X,world.Highland.Tower.P.Y)).ToArray();
        void Drive(float x,int count)
        {
            for(int i=0; i<count; i++) convoy[i].P = SoundPosition(x+.009f*i);
            Tick();
        }
        Drive(2.2f,12);
        Drive(2.16f,3);
        Expect(!audio.Active("convoybass"),"Three moving vehicles cannot trigger a large formation");
        for(int i=0;i<9;i++) Drive(2.12f-i*.022f,12);
        float far = audio.Level("convoybass");
        Expect(far>0 && !audio.Active("convoyclank"),"Distant column has rumble without link detail");
        for(int i=0;i<41;i++) Drive(1.90f-i*.044f,12);
        Expect(audio.Level("convoybass")>far*1.5f && audio.Level("convoyclank")>.055f,
            "Approaching column gets louder and gains tread detail");
        Tick(true); Tick(true);
        float duck = Mathf.DbToLinear(AudioServer.GetBusVolumeDb(audio.BusIndex));
        Expect(duck is > .40f and < .45f,"Radio attenuates the selected battle level");
        for(int i=0;i<15;i++) Tick();
        Expect(!audio.Active("convoybass") && Math.Abs(Mathf.DbToLinear(AudioServer.GetBusVolumeDb(audio.BusIndex))-.75f)<.001f,
            "After a call ends and the formation stops, recover the user setting and fade both motors");
        audio.Reset();
        Expect(AudioServer.GetBusEffectCount(reports)==0, "No stored delay on resume");
        ResetChapter(true,CampaignChapter.Riverbend);
        Tick();
        Expect(AudioServer.GetBusEffectCount(reports)==0, "No valley reflections on the river plain");
        GD.Print($"PASS: Spatial mix / distant and local fire, mountain echo, closing armor {far:F3}, radio and recovery.");
    }

    // Optional listening test. Record the real engine output on the silent driver,
    // using scripted sources and an isolated directory, without opening a window.
    private async System.Threading.Tasks.Task RecordMix(BattleAudio audio)
    {
        string folder = System.Environment.GetEnvironmentVariable("GREYHAVEN_CAPTURE_DIR");
        Expect(AudioServer.GetDriverName()=="Dummy" && !string.IsNullOrEmpty(folder),"Isolated mix capture");
        audio.Reset();
        ResetChapter(true,CampaignChapter.Highland);
        SkipOpening();
        view.Center(BattlefieldView.ElevatedCenter(world.Highland.Tower.P,world.River.SummitLevel),1.4f);
        using var scene = new SceneAudio(view);
        scene.SetVolume(75);
        // Stage the listening test between two repair cycles at the transmitter.
        world.Highland.Frames = 6*60;
        var at = SoundPosition(2.7f);
        var column = Enumerable.Range(0,15).Select(i=>world.Spawn(i%3==0?"arty":"tank",0,at.X,at.Y)).ToArray();
        audio.Update(true,.1f);
        scene.Update(world,sequence,.1f);
        using var recorder = new AudioEffectRecord { Format=AudioStreamWav.FormatEnum.Format16Bits };
        int effect = AudioServer.GetBusEffectCount(0);
        AudioServer.AddBusEffect(0,recorder);
        recorder.SetRecordingActive(true);
        var start = Time.GetTicksMsec();
        float previous=0;
        int serial=7000;
        while (previous<24)
        {
            await ToSignal(GetTree().CreateTimer(.035),SceneTreeTimer.SignalName.Timeout);
            float t=(Time.GetTicksMsec()-start)/1000f;
            float dt=t-previous;
            world.Highland.Frames = (int)((6+t)*60);
            world.TickVisuals(dt*MatchTempo.DefaultRate);
            void Fire(float when,float x,string key="tank")
            {
                if (previous>=when || t<when) return;
                world.Shots.Add(new Shot { Id=serial++, A=SoundPosition(x), B=SoundPosition(key=="grand"?-.56f:x),
                    Weapon=key, Born=world.VisualTime, Life=1 });
            }
            Fire(.6f,-1.85f); Fire(2.15f,-.99f); Fire(3.7f,-.17f); Fire(5.5f,.32f,"grand");
            Fire(11.4f,.56f); Fire(14f,.56f); Fire(16.8f,.56f); Fire(21,.43f,"grand");
            if (t>7.5f && t<20.5f)
                for(int i=0;i<column.Length;i++) column[i].P=SoundPosition(2.55f-(t-7.5f)*.39f+.008f*i);
            RadioFace? call = t is >=12.28f and <13.63f ? RadioFace.Xu : t is >=13.63f and <15.21f ? RadioFace.Liang : null;
            scene.Update(world,sequence,dt,false,call);
            audio.Update(true,dt,call.HasValue);
            previous=t;
        }
        recorder.SetRecordingActive(false);
        using var mix = recorder.GetRecording();
        AudioServer.RemoveBusEffect(0,effect);
        Expect(mix.Stereo && mix.GetLength()>22 &&
            mix.SaveToWav(System.IO.Path.Combine(folder,"spatial-audio.wav"))==Error.Ok,"Write stereo listening test");
    }

    private void VerifyFieldAudio(BattleAudio audio)
    {
        audio.Reset();
        ResetChapter(true,CampaignChapter.Highland);
        SkipOpening();
        var tower = world.Highland.Tower;
        var point = tower.P;
        view.Center(BattlefieldView.ElevatedCenter(point,world.River.SummitLevel),1);
        var squad = Enumerable.Range(0,6).Select(i => world.Spawn("squad",0,point.X+i,point.Y)).ToArray();
        var tank = world.Spawn("tank",0,point.X,point.Y);
        var gun = world.Highland.Guns[0];
        gun.P = point;
        void Tick(float dt = .1f) => audio.Update(true,dt);
        Tick();
        Tick();
        Expect(audio.Active("idle") && !audio.Active("march"), "Stationary infantry silent; nearby engines idle");
        foreach (var p in squad) p.P = new Point(p.P.X+3,p.P.Y);
        tank.P = new Point(point.X+2,point.Y);
        tank.Turn += .8f;
        gun.TurretTurn += .8f;
        Tick();
        Expect(audio.Active("march") && audio.HasPlayed("webbing"),"Group movement and kit");
        Expect(audio.HasPlayed("pivot") && audio.Active("slew"),"Hull and heavy mount have distinct motors");
        Expect(audio.Active("rollsoil") || audio.Active("rollgrass") || audio.Active("rollroad"),"Wheel contact follows terrain");
        tower.Hp = tower.T.Hp*.2f;
        Tick();
        Expect(audio.HasPlayed("short") && audio.HasPlayed("fracture") && audio.Active("blaze"),"Damaged beacon sparks and burns");
        tower.Hp = tower.T.Hp;
        Tick(.4f);
        Expect(!audio.Active("blaze"),"Repaired structure stops burning");
        world.Shots.Clear();
        gun.FiredAt = world.VisualTime;
        world.Shots.Add(new Shot { Id=10001, Weapon="grand", A=new Point(point.X-3*Campaign.Tile,point.Y),
            B=point, SourceId=gun.Id, Side=0, Born=world.VisualTime, Life=1.15f });
        Tick();
        Expect(audio.HasPlayed("heavyfly") && !audio.HasPlayed("grandhit"), "Shell precedes impact");
        world.TickVisuals(.15f);
        Tick();
        Expect(audio.HasPlayed("grandhit") && !audio.HasPlayed("breech"),"Hit follows visible arc");
        world.TickVisuals(1.2f);
        Tick();
        Expect(audio.HasPlayed("breech"),"Heavy breech returns after recoil");
        tank.Hp = 0;
        world.CombatDeath?.Invoke(tank,false);
        Tick();
        Expect(audio.HasPlayed("debris") && !audio.HasPlayed("cookoff"),"Debris precedes secondary blast");
        world.TickVisuals(.6f);
        Tick();
        Expect(audio.HasPlayed("cookoff"),"Secondary tank blast");
        audio.Update(false,.1f);
        int played = audio.PlayCount;
        Tick();
        Expect(played == audio.PlayCount && !audio.Active("march"),"No queued impacts after resume");
    }

    private async System.Threading.Tasks.Task VerifyCommandAudio()
    {
        ResetChapter(true, CampaignChapter.Harbor);
        SkipOpening();
        using var audio = new CommandAudio(view);
        using var capture = new AudioEffectCapture { BufferLength = 2 };
        AudioServer.AddBusEffect(audio.BusIndex, capture);
        commandAudio = audio;
        void Listen() => audio.Update(world, .1f, true, false, false, false);
        try
        {
            Expect(audio.ClipCount == 57, "Complete command sound bank");
            audio.SetVolume(0);
            Feedback("click");
            Expect(audio.PlayCount == 0 && AudioServer.IsBusMute(audio.BusIndex), "Silent interface");
            audio.SetVolume(75);
            Listen();
            Expect(audio.PlayCount == 0, "No repeated alerts at handoff");
            SaveGroup(1);
            RecallGroup(1, false, false);
            MapClick(view.Screen(RiverbendMap.PortPoint(12,46)),false,false,false);
            Expect(audio.HasPlayed("reject") && audio.HasPlayed("select") && audio.HasPlayed("group"),
                "Real selection, group and impassable destination feedback");
            await ToSignal(GetTree().CreateTimer(.32), SceneTreeTimer.SignalName.Timeout);
            int frames = capture.GetFramesAvailable();
            Expect(frames > 0, "Command bus mixed");
            float peak = capture.GetBuffer(frames).Max(v => Math.Max(Math.Abs(v.X),Math.Abs(v.Y)));
            Expect(peak > .004f && peak < 1, "Command bus has headroom");

            DeploySelection();
            WaitFor(() => world.Lesson == 1, 14, "Audio test deploy");
            Listen();
            Expect(audio.HasPlayed("deploy") && audio.HasPlayed("objective"), "Base and objective");
            var power = Campaign.Info("power");
            ProductionClick(power,false);
            ProductionClick(power,true);
            ProductionClick(power,true);
            Expect(audio.HasPlayed("enqueue") && audio.HasPlayed("hold") && audio.HasPlayed("cancel"),
                "Pause and cancel have distinct cues");
            ProductionClick(power,false);
            WaitFor(() => world.Construction(power)?.Ready == true, power.Seconds*2+8, "Audio preparation");
            Listen();
            var site = SuggestedSite(power,RiverbendMap.PortPoint(20,38));
            view.Focus(site);
            ProductionClick(power,false);
            MapClick(view.Screen(site),false,false,false);
            Listen();
            Expect(audio.HasPlayed("ready") && audio.HasPlayed("place") && audio.HasPlayed("construct"),
                "Ready, placed and assembling");
            WaitFor(() => world.Live(0).Any(p => p.T == power), 8, "Audio power station");
            Listen();
            Expect(audio.HasPlayed("built"), "Building complete");
            BuildForVerification("refinery",29,37);
            WaitFor(() => world.OreReceipts[0] >= Campaign.LoadValue,175,"Audio ore shipment");
            Listen();
            Expect(audio.HasPlayed("funds"), "Real ore deposit");
            BuildForVerification("barracks",23,43);
            Listen();
            int before = audio.PlayCount;
            ProductionClick(Campaign.Info("squad"),false,5);
            Expect(audio.PlayCount <= before + 1, "One receipt per batch");
            WaitFor(() => world.InfantryDelivered > 0,30,"Audio training");
            Listen();
            Expect(audio.HasPlayed("trained"), "Real infantry production");
            BuildForVerification("factory",28,43);
            Listen();
            ProductionClick(Campaign.Info("ifv"),false);
            WaitFor(() => world.VehiclesDelivered > 0,65,"Audio vehicle exit");
            Listen();
            Expect(audio.HasPlayed("rollout"), "Factory rollout");

            var hq = world.Live(0).First(p => p.T.Key == "hq");
            var miner = world.Live(0).First(p => p.T.Key == "miner");
            world.Spawn("radar",0,hq.P.X,hq.P.Y);
            world.Spawn("power",0,hq.P.X,hq.P.Y);
            Listen();
            Expect(audio.HasPlayed("online"), "Powered radar");
            foreach (var plant in world.Live(0).Where(p => p.T.Key == "power")) plant.Hp = 1;
            ProductionClick(Campaign.Info("squad"), false);
            world.Funds[0] = 0;
            Listen();
            Expect(audio.HasPlayed("poor") && audio.HasPlayed("lowpower"), "Production stopped for funds and power loss");
            view.Focus(world.Harbor.P);
            var hidden = world.Harbor.P;
            var enemy = world.Spawn("tank",1,hidden.X,hidden.Y);
            audio.Reset();
            Listen();
            Listen();
            Expect(!audio.HasPlayed("contact"), "Concealed enemies do not generate alerts");
            enemy.P = hq.P;
            Listen();
            Expect(audio.HasPlayed("contact"), "Contact only after discovery");
            world.TickVisuals(.1f);
            hq.HitAt = miner.HitAt = world.VisualTime;
            Listen();
            Expect(audio.HasPlayed("miner") && audio.HasPlayed("base"), "Distinct off-camera warnings");
            before = audio.PlayCount;
            world.TickVisuals(.1f);
            hq.HitAt = miner.HitAt = world.VisualTime;
            Listen();
            Expect(audio.PlayCount == before,"Continuous hits are throttled");
            audio.StopField();
            Listen();
            Expect(audio.PlayCount == before,"No alert replay on resume");
            var carrier = world.Spawn(FactionVehicles.RocketCarrier,1,hidden.X,hidden.Y);
            carrier.BurstRemaining = 3;
            carrier.BurstWeapon = ReferenceBalance.WRocketSalvo;
            carrier.BurstPoint = hidden;
            Listen();
            Expect(!audio.HasPlayed("salvo"), "No invisible target warning");
            carrier.BurstPoint = hq.P;
            Listen();
            Expect(audio.HasPlayed("salvo"), "Visible rocket footprint threatens a player asset");
            view.Center(hq.P,1.1f);
            var crew = world.Spawn("squad",0,hq.P.X,hq.P.Y);
            var car = world.Spawn("ifv",0,hq.P.X,hq.P.Y);
            var room = world.Spawn("bunker",0,hq.P.X,hq.P.Y);
            var mcv = world.Spawn("mcv",0,hq.P.X,hq.P.Y);
            Listen();
            crew.Entrenched=true;
            mcv.T=Campaign.Info("hq"); mcv.BaseTransition=true; mcv.Ready=.01f;
            Listen();
            crew.Entrenched=false;
            mcv.BaseTransition=false; mcv.Ready=1;
            Listen();
            mcv.BaseTransition=true; mcv.Packing=1;
            crew.Carrier=car;
            Listen();
            crew.Carrier=null;
            Listen();
            crew.Carrier=room;
            Listen();
            crew.Carrier=null;
            world.TickVisuals(.1f);
            room.RepairAt=world.VisualTime;
            mcv.RepairAt=world.VisualTime; mcv.Repairing=true;
            Listen();
            foreach (string cue in new[] {"sandbag","stow","board","disembark","enter","leave","extend","retract","tools","weld"})
                Expect(audio.HasPlayed(cue),"Missing operation sound: "+cue);
            audio.Update(world,.1f,false,true,false,false);
            Expect(audio.HasPlayed("warning"), "Incoming heavy missile");
            world.Won = true;
            audio.Update(world,.1f,false,false,true,true);
            before = audio.PlayCount;
            audio.Update(world,.1f,false,false,true,true);
            Expect(audio.HasPlayed("victory") && before == audio.PlayCount, "Single result cue");
            GD.Print($"PASS: Command audio / {audio.ClipCount} clips, peak={peak:F3}, production, orders, fog, warnings and results.");
        }
        finally { commandAudio = null; }
    }

    private void VerifyRiverbend()
    {
        LaunchChapter(CampaignChapter.Riverbend);
        var operation = world.RiverbendOperation;
        Expect(operation != null && world.FactionCount == 3 && world.River.Bridges.Count == 1, "Riverbend terrain and factions");
        Expect(world.SignatureVehicle(1) == FactionVehicles.RocketType &&
            world.Require(FactionVehicles.RocketType, 1) == null && world.Require(FactionVehicles.RocketType, 2) != null &&
            !world.Live(1).Any(unit => unit.T == FactionVehicles.RocketType),
            "North Line can build its signature vehicle without changing Riverbend's opening force");
        var commandVehicle = operation.CommandVehicle;
        var initialVehiclePosition = commandVehicle.P;
        var initialNorth = world.Units.Where(p => p.Side == 1).Sum(p => p.Hp);
        Expect(!sequence.TakeCommand(), "Riverbend cannot skip opening");
        WaitFor(() => sequence.CanTakeCommand, 65, "Riverbend convoy and opening reach handoff");
        Expect(world.Time >= 17 && Campaign.Dist(initialVehiclePosition, commandVehicle.P) > Campaign.Tile * 3, "Convoy actually entered");
        Expect(world.Units.Where(p => p.Side == 1).Sum(p => p.Hp) < initialNorth ||
            world.Units.Any(p => p.Side == 1 && p.Target?.Side == 2), "Opening fighting used real simulation");
        TakeCommand();
        Expect(CanControl && selected.Single() == commandVehicle && fieldRadio.Visible && !coach.Visible, "Riverbend handed off and radio appears");
        Expect(!world.Explored(0, world.Home(2)), "Far enemy base is outside starting vision");

        var lot = RiverbendMap.RiverBridgeHouse;
        var house = world.Units.Single(p => p.T.Garrison && Campaign.Footprint(p.T, p.P).Contains(new Point(lot.X * Campaign.Tile + 1, lot.Y * Campaign.Tile + 1)));
        var engineer = world.Live(0).Single(p => p.T.Key == "engineer");
        var rifleman = world.Live(0).First(p => p.T.Key == "squad");
        Expect(house.Side < 0 && !world.CanEnterHouse(rifleman, house), "Bridge watch room starts neutral");
        Expect(world.CanEngineer(engineer, house) && world.EngineerOrder(engineer, house), "Engineer can approach the watch room");
        WaitFor(() => house.Side == 0, 140, "Engineer captures watch room");
        Expect(world.EnterHouse(rifleman, house), "Rifleman receives garrison order");
        WaitFor(() => world.HouseCount(house) > 0, 140, "Rifleman garrisons captured building");
        world.EvacuateHouse(house);
        Expect(rifleman.Carrier == null, "Garrison evacuates");

        // Force an outcome only after exercising capture and garrison, to isolate the transition from AI match duration.
        foreach (var enemy in world.Units.Where(p => p.Side > 0)) enemy.Hp = 0;
        WaitFor(() => operation.Departing, 30, "Riverbend enters departure on victory");
        var origin = commandVehicle.P;
        WaitFor(() => Campaign.Dist(origin, commandVehicle.P) > 6 * Campaign.Tile, 24, "The same command vehicle leads the withdrawal");
        WaitFor(() => operation.Result, 80, "Riverbend departure reaches results");
        UpdateInterface();
        Expect(Finished && nextChapter.Visible && nextChapter.Text.Contains("盆地岔口") && resultMission.Text == "河湾镇", "Chapter two result leads to the basin");
        Expect(archiveResult.IsVisibleInTree(), "Victory offers campaign archive");
        archiveResult.EmitSignal(Button.SignalName.Pressed);
        Expect(archivePanel.IsVisibleInTree() && !messagePanel.IsVisibleInTree(), "Archive opens over victory");
        archiveBack.EmitSignal(Button.SignalName.Pressed);
        Expect(Finished && messagePanel.IsVisibleInTree() && !archivePanel.IsVisibleInTree(), "Closing archive restores the same result");
        nextChapter.EmitSignal(Button.SignalName.Pressed);
        Expect(activeChapter == CampaignChapter.Basin && sequence.Opening, "Riverbend result opens the basin directly");
        chosenChapter = CampaignChapter.Riverbend;
        ReturnToMissions();
        Expect(missionPanel.IsVisibleInTree() && chosenChapter == CampaignChapter.Riverbend, "Riverbend restarts from its mission card");
        GD.Print("PASS: Godot chapter two / river, live opening, same units, intelligence, engineer capture, garrison, departure, result.");
    }

    private void VerifyRiverbendGuardOrders()
    {
        LaunchChapter(CampaignChapter.Riverbend);
        WaitFor(() => sequence.CanTakeCommand, 65, "Riverbend reaches defensive test");
        TakeCommand();
        var operation = world.RiverbendOperation;
        var baseFacility = world.Live(1).Single(unit => unit.T.Key == "hq");
        var attacker = world.Live(2).First(world.Armed);
        var guards = world.Live(1).Where(operation.IsImpoundGuard).ToArray();
        Expect(guards.Length >= 2, "Impound is still staffed before the attack");
        var posts = guards.ToDictionary(guard => guard, guard => guard.GuardHome);
        operation.ReportFacilityHit(baseFacility, attacker);
        WaitFor(() => guards.Where(guard => guard.Deployed).Count(guard => guard.GuardHome != posts[guard] &&
            guard.GuardHome.HasValue && Campaign.Dist(guard.GuardHome.Value, baseFacility.P) < 4 * Campaign.Tile) >= 2,
            10, "Hit on North Line HQ recalls posted guards");

        var survivors = guards.Where(guard => guard.Deployed).Take(2).ToArray();
        var remote = Enumerable.Range(4, 22)
            .SelectMany(x => Enumerable.Range(8, 45).Select(y => RiverbendMap.PortPoint(x, y)))
            .Where(p => !world.Explored(2, p) && world.CanMoveTo(survivors[0], p))
            .OrderByDescending(p => Campaign.Dist(p, world.Home(2))).Take(2).ToArray();
        Expect(remote.Length == survivors.Length, "Place the survivors outside White Stone vision");
        foreach (var unit in world.Units.Where(unit => unit.Alive && unit.Side == 1 && !survivors.Contains(unit)))
            unit.Hp = 0;
        for (int i = 0; i < survivors.Length; i++)
        {
            survivors[i].P = remote[i];
            world.Guard(survivors[i]);
        }
        WaitFor(() => world.AiSummary(2).EndsWith("target=0", StringComparison.Ordinal), 18,
            "White Stone abandons the destroyed northern base");
        Expect(world.Remaining(1) == 2 && !world.HasSurrendered(1),
            "The unseen survivors remain active without blocking strategic retargeting");
        GD.Print("PASS: Riverbend AI / impound guards recall on HQ attack; two survivors no longer keep White Stone attacking an empty base.");
    }

    private void VerifyInfantryOrders()
    {
        LaunchChapter(CampaignChapter.Riverbend);
        WaitFor(() => sequence.CanTakeCommand, 65, "Riverbend opens for infantry checks");
        TakeCommand();
        Piece At(string key, float x, float y) {
            var point = RiverbendMap.PortPoint(x, y);
            return world.Spawn(key, 0, point.X, point.Y);
        }

        var squad = Campaign.Info("squad");
        var original = At("barracks", 14, 29);
        var primary = At("barracks", 29, 34);
        At("power", 14, 36);
        Expect(world.Train(squad, 0, original) && world.Train(squad, 0, primary), "Both orders enter the shared infantry queue");
        Expect(original.Queue.Count == 2 && primary.Queue.Count == 0 && world.ProductionRate(original) == 1.25f,
            "Two barracks work on one serial order at 1.25 times speed");
        Expect(world.SetPrimary(primary) && world.InfantryQueue(0) == original, "Changing the outlet retains the shared paid queue");
        WaitFor(() => world.InfantryDelivered == 1, squad.Seconds + 1, "The first serial infantry order finishes");
        Expect(world.InfantryDelivered == 1 && Campaign.Dist(world.LastReady.P, primary.P) < Campaign.Dist(world.LastReady.P, original.P),
            "The first soldier exits the selected barracks");
        Simulate((float)MatchTempo.Step);
        float work = original.Work;
        Expect(work > 0 && world.Sell(original) && primary.Queue.Count == 1 && primary.Work == work, "The remaining barracks keeps paid work");

        var bunker = At("bunker", 23, 46);
        var apron = Campaign.Middle(Campaign.ExitApron(bunker.T, Campaign.Footprint(bunker.T, bunker.P)));
        world.Spawn("miner", -1, apron.X, apron.Y).Mining = false;
        var first = At("squad", 18, 46);
        var second = At("squad", 20, 46);
        Expect(world.EnterHouse(first, bunker) && world.EnterHouse(second, bunker) && first.Goal != second.Goal,
            "Two soldiers choose distinct free entrances even when the main door is blocked");
        WaitFor(() => world.HouseCount(bunker) == 2, 45, "Both soldiers garrison the bunker");
        world.EvacuateHouse(bunker);
        Expect(first.Deployed && second.Deployed, "Both soldiers can leave the bunker");
        world.Halt(first);
        world.Halt(second);
        selected.Clear();
        selected.AddRange(new[] { first, second });
        HandleKey(new InputEventKey { PhysicalKeycode = Key.X });
        Expect(first.Path.Count > 0 && second.Path.Count > 0 && first.Goal != second.Goal,
            "X assigns distinct nearby scatter destinations to the selected infantry");
        GD.Print("PASS: shared infantry queue, primary exit, paid transfer, and blocked-door garrison.");
    }

    private static void VerifyCrushing()
    {
        const float step = (float)MatchTempo.Step;
        const float tile = Campaign.Tile;
        var start = new Point(420, 612);
        var crossing = new Point(start.X + 2 * tile, start.Y);
        var destination = new Point(start.X + 4 * tile, start.Y);
        foreach (var chassis in new[] { "tank", "arty", "mcv", "miner", "ifv" })
        {
            var battle = new Campaign(tutorial: true);
            var vehicle = battle.Spawn(chassis, 0, start.X, start.Y);
            var enemy = battle.Spawn("engineer", 1, crossing.X, crossing.Y);
            var adjacent = battle.Spawn("engineer", 1, crossing.X, crossing.Y + tile);
            Expect(battle.Move(vehicle, destination, false), $"Issue an ordinary move to {chassis}");
            for (int i = 0; i < 240 && vehicle.Path.Count > 0; i++)
                battle.MoveHarborVehicle(vehicle, step, followTraffic: false);
            Expect(adjacent.Alive && enemy.Alive == (chassis == "ifv"),
                $"{chassis} only crushes eligible infantry on its track");
            if (chassis != "ifv")
                Expect(Campaign.Dist(vehicle.P, destination) < .1f, $"{chassis} continues to its destination");
        }

        var defense = new Campaign(tutorial: true);
        var tank = defense.Spawn("tank", 0, start.X, start.Y);
        var defender = defense.Spawn("at", 1, crossing.X, crossing.Y);
        defender.Entrenched = true;
        defender.Stance = 1;
        var friendly = defense.Spawn("squad", 0, crossing.X, crossing.Y + tile);
        var neutral = defense.Spawn("miner", -1, crossing.X, crossing.Y - tile);
        Expect(!defense.CanCrush(tank, friendly) && !defense.CanCrush(tank, neutral) &&
            !defense.CanCrush(tank, defender), "Friendly infantry, neutral vehicles and deployed Guardian GIs are protected");
        Expect(defense.Move(tank, destination, false), "Issue move near the deployed Guardian GI");
        for (int i = 0; i < 120 && tank.Path.Count > 0; i++)
            defense.MoveHarborVehicle(tank, step, followTraffic: false);
        Expect(defender.Alive, "A real movement step does not crush the deployed defender");
        defense.Scatter(new[] { defender });
        Expect(defender.Entrenched && defender.Path.Count == 0, "Scatter leaves deployed infantry in place");

        var dodge = new Campaign(tutorial: true);
        var movingTank = dodge.Spawn("tank", 1, start.X, start.Y);
        var escaping = dodge.Spawn("engineer", 0, crossing.X, crossing.Y);
        Expect(dodge.Move(movingTank, destination, false), "Set up a tank approaching the infantry");
        dodge.Scatter(new[] { escaping });
        Expect(escaping.Path.Count > 0 && Campaign.Dist(escaping.Goal, crossing) <= tile * 1.42f,
            "Scatter picks an open adjacent cell");
        for (int i = 0; i < 240 && movingTank.Path.Count > 0; i++)
        {
            dodge.MoveHarborVehicle(escaping, step, followTraffic: false);
            dodge.MoveHarborVehicle(movingTank, step, followTraffic: false);
        }
        Expect(escaping.Alive && Campaign.Dist(movingTank.P, destination) < .1f,
            "An infantry unit that scatters in time can clear the tank's track");

        var ai = new Campaign(tutorial: true);
        var attacker = ai.Spawn("tank", 1, start.X, start.Y);
        var target = ai.Spawn("engineer", 0, start.X + 1.5f * tile, start.Y);
        ai.Attack(attacker, target);
        ai.Tick(step);
        Expect(attacker.Path.Count > 0 && attacker.Path.Last() == target.P && ai.Shots.Count == 0,
            "An AI tank closes on a nearby crushable target");
        for (int i = 0; i < 120 && target.Alive; i++) ai.Tick(step);
        Expect(!target.Alive && attacker.FiredAt < 0, "The AI finishes the close overrun by contact");
        GD.Print("PASS: ordinary movement crush, vehicle profiles, flank clearance, deployment immunity, scatter, and AI close overrun.");
    }

    private static void VerifyAutomaticTargeting()
    {
        var battle = new Campaign(tutorial: true);
        const float tile = Campaign.Tile;
        var tank = battle.Spawn("tank", 0, 360, 480);
        var power = battle.Spawn("power", 1, tank.P.X + 3 * tile, tank.P.Y);
        var bunker = battle.Spawn("bunker", 1, tank.P.X - 3 * tile, tank.P.Y);
        void Advance(float seconds)
        {
            for (int step = 0; step < seconds / MatchTempo.Step; step++)
                battle.Tick((float)MatchTempo.Step);
        }

        Advance(1);
        Expect(tank.Target == null && battle.Explored(0, power.P), "An idle tank ignores a revealed, unarmed building");
        battle.Guard(tank);
        Advance(1);
        Expect(tank.Target == null, "Guard ignores an unarmed building and an empty bunker");
        foreach (bool attackMove in new[] { false, true })
        {
            var destination = new Point(tank.P.X, tank.P.Y - tile * 3);
            Expect(battle.Move(tank, destination, attackMove), "The test route passes the unarmed building");
            float travel = tank.Travel;
            Advance(.9f);
            Expect(tank.Travel > travel && tank.Target == null && tank.MovingFireTarget == null && power.Hp == power.T.Hp,
                "Moving and attack-moving tanks ignore unarmed buildings");
        }

        battle.Attack(tank, power);
        Advance(6);
        Expect(power.Hp < power.T.Hp, "Direct orders still attack an unarmed building");
        battle.Guard(tank);
        var turret = battle.Spawn("post", 1, tank.P.X + 2 * tile, tank.P.Y);
        turret.Cool = 30;
        Advance(.5f);
        Expect(tank.Target == turret && tank.Contact == ContactOrder.Automatic, "Guard acquires a hostile defense without waiting for it to fire");

        turret.Hp = 0;
        bunker.P = new Point(tank.P.X - 3 * tile, tank.P.Y);
        var occupant = battle.Spawn("squad", 1, bunker.P.X, bunker.P.Y);
        occupant.Carrier = bunker;
        occupant.Cool = 30;
        Advance(.5f);
        Expect(tank.Target == bunker && tank.Contact == ContactOrder.Automatic, "An armed garrison makes its bunker an automatic target");
        occupant.Hp = 0;
        Advance(.5f);
        Expect(tank.Target == null, "An empty bunker stops being an automatic target");

        var nearby = battle.Spawn("tank", 1, tank.P.X, tank.P.Y - 2.5f * tile);
        nearby.Hp = nearby.T.Hp * .25f;
        var farther = battle.Spawn("tank", 1, tank.P.X, tank.P.Y - 4 * tile);
        nearby.Cool = farther.Cool = tank.Cool = 30;
        Advance(.5f);
        Expect(tank.Target == farther, "Threat scoring prefers the stronger of two identical tanks in range");
        battle.Attack(nearby, tank);
        nearby.Cool = 0;
        float health = tank.Hp;
        Advance(3);
        Expect(tank.Hp < health && tank.Target == farther, "Incoming fire does not replace the player's existing target");
        GD.Print("PASS: passive targeting / movement, directed fire, defenses, garrisons, threat scores and target retention.");
    }

    private static void VerifyBasinWeapons()
    {
        var battle = new Campaign(tutorial: true);
        const int tile = Campaign.Tile;
        Piece At(string key, int side, float x, float y) => battle.Spawn(key, side, x * tile, y * tile);
        void Advance(float seconds)
        {
            for (int frame = 0; frame < seconds / MatchTempo.Step; frame++)
                battle.Tick((float)MatchTempo.Step);
        }

        var rocket = At(FactionVehicles.RocketCarrier, 1, 28, 22);
        var movingTank = At("tank", 0, 37, 22);
        var screeningVehicle = At("mcv", 1, 37, 23);
        Advance(1);
        Expect(rocket.BurstRemaining == 0, "A rocket vehicle avoids aiming a salvo at its own nearby forces");
        screeningVehicle.P = new System.Drawing.PointF(40 * tile, 25 * tile);
        Advance(.7f);
        Expect(rocket.BurstRemaining == 4 && rocket.BurstAt > 0 && battle.Shots.All(shot => shot.SourceId != rocket.Id),
            "A rocket vehicle acquires contact and warns before the salvo");
        var fixedAim = rocket.BurstPoint;
        Expect(fixedAim == movingTank.P, "The warning marks the original target's position");
        var nearby = At("squad", 0, 37, 23);
        var distant = At("squad", 0, 37, 26);
        var retreat = new System.Drawing.PointF(movingTank.P.X + 6 * tile, movingTank.P.Y);
        Expect(battle.Move(movingTank, retreat, false), "The player can move during the warning");
        Advance(FactionVehicles.RocketWarningSeconds - .9f);
        Expect(rocket.BurstPoint == fixedAim && nearby.Hp == nearby.T.Hp &&
            Campaign.Dist(movingTank.P, fixedAim) > rocket.T.Weapon.Spread,
            "The rocket aim stays fixed while its target has time to leave");
        Advance(1.4f);
        Expect(distant.Hp == distant.T.Hp && movingTank.Hp == movingTank.T.Hp && nearby.Hp < nearby.T.Hp,
            $"Rocket damage falls on units inside the marked area and misses those that spread out (tank {movingTank.Hp}, near {nearby.Hp}, far {distant.Hp})");

        var bunker = At("bunker", 0, 21, 30);
        var garrison = At("squad", 0, 21, 30);
        garrison.Carrier = bunker;
        var flame = At(FactionVehicles.FlameCarrier, 1, 24, 30);
        Advance(.35f);
        Expect(flame.FiredAt >= 0 && garrison.Hp < garrison.T.Hp && garrison.Alive && bunker.Hp > bunker.T.Hp * .9f,
            "Flame strikes hit the garrison while the structure remains largely intact");
        Advance(3);
        Expect(!garrison.Alive && bunker.Alive,
            "A second close-range strike can clear infantry without destroying the fortification");
        GD.Print("PASS: Basin rocket warning, escape and splash; flame vehicle clears active garrisons.");
    }

    private static void VerifyBasinHeavyBlast()
    {
        var battle = new Campaign(basin: true);
        var center = RiverbendMap.PortPoint(129, 70);
        Piece SpawnAt(string key, int side, float x, float y) =>
            battle.Spawn(key, side, center.X + x * Campaign.Tile, center.Y + y * Campaign.Tile);
        var core = SpawnAt("tank", 1, 5, 0);
        var rim = SpawnAt("tank", 1, 8, 0);
        var rimHq = SpawnAt("hq", 1, -7, 0);
        var outside = SpawnAt("tank", 1, 9, 0);
        var own = SpawnAt("tank", 0, 2, 0);
        var civilian = SpawnAt("shop", 1, 0, 2);
        var crateTruck = SpawnAt("miner", -1, 0, 3);
        var house = SpawnAt("bunker", 1, -2, 0);
        var garrison = SpawnAt("squad", 1, -2, 0);
        garrison.Carrier = house;

        int hit = battle.ResolveBasinStrike(center);
        Expect(hit == 1 << 1 && !core.Alive && !house.Alive && !garrison.Alive &&
            !rim.Alive && !rimHq.Alive && outside.Hp == outside.T.Hp,
            "The strike destroys full-health tanks, bases and garrisons through the outer rim and respects its range");
        Expect(own.Hp == own.T.Hp && civilian.Hp == civilian.T.Hp && crateTruck.Hp == crateTruck.T.Hp,
            "Friendly units, civilian buildings and cargo vehicles are protected");
    }

    private void VerifyBasin()
    {
        VerifyBasinWeapons();
        VerifyBasinHeavyBlast();
        LaunchChapter(CampaignChapter.Basin);
        var operation = world.BasinOperation;
        var oil = operation.OilDerrick;
        var oilSite = oil.P;
        int startingFunds = world.Funds[0];
        var startingEnemies = world.Units.Where(unit => unit.Side > 0).ToArray();
        var startingHealth = startingEnemies.Sum(unit => unit.Hp);
        Expect(world.FactionCount == 6 && !sequence.TakeCommand(), "Basin opening has five opponents and a live handoff");
        foreach (int side in new[] { 1, 4 })
        {
            var signature = world.SignatureVehicle(side);
            var units = startingEnemies.Where(unit => unit.T == signature).ToArray();
            Expect(units.Length == 2 && units.All(unit => unit.Side == side &&
                world.River.At((int)(unit.P.X / Campaign.Tile), (int)(unit.P.Y / Campaign.Tile)) is
                    { Cliff: false, Tree: false, Ground: not RiverbendMap.Surface.Water }) &&
                world.Require(signature, side) == null && world.Require(signature, 0) != null,
                "Each signature vehicle is on usable ground and restricted to the correct faction");
        }
        Expect(Enumerable.Range(1, 5).All(side => world.Live(side).Any(unit =>
            unit.T.Key == "bunker" && Campaign.Dist(unit.P, RiverbendMap.PortPoint(
                world.River.BasinPost(side).X, world.River.BasinPost(side).Y)) <= 2 * Campaign.Tile)),
            "All five checkpoints begin with their own faction's bunker");
        var wallCells = new System.Collections.Generic.HashSet<System.Drawing.Point>();
        foreach (var wall in startingEnemies.Where(unit => unit.T.IsWall))
        {
            var cell = new System.Drawing.Point((int)(wall.P.X / Campaign.Tile), (int)(wall.P.Y / Campaign.Tile));
            var ground = world.River.At(cell.X, cell.Y);
            Expect(ground is { Cliff: false, Tree: false } &&
                ground.Railroad == operation.RailBarricades.Contains(wall) &&
                ground.Ground is not (RiverbendMap.Surface.Water or RiverbendMap.Surface.Bridge) &&
                wallCells.Add(cell) && world.WallConnections(wall) != 0 &&
                !world.Units.Any(unit => unit != wall && unit.T.Building && Campaign.Footprint(unit.T, unit.P).Contains(wall.P)),
                "Only the designated wall runs cross the rails; all walls are linked and clear of buildings");
        }
        Expect(Enumerable.Range(1, 5).All(side => startingEnemies.Count(unit => unit.Side == side && unit.T.IsWall) >= 6),
            "All five checkpoints have walls in their own faction colors");
        var basinSequence = (BasinSequence)sequence;
        for (int side = 1; side < world.FactionCount; side++)
        {
            Expect(!world.Explored(0, basinSequence.CheckpointGate(side)), "Surveillance reveals each gate in order");
            WaitFor(() => basinSequence.ReconSide == side && basinSequence.OpeningShade == 0, 65, "Show the next checkpoint");
            Expect(operation.Freight.Loads == 2 && world.Explored(0, basinSequence.CheckpointGate(side)) &&
                world.Explored(0, world.Home(side)) && operation.RailBarricades.Any(wall => wall.Side == side && wall.Alive),
                "Each shot reveals its garrison and a live barrier on the railroad after loading");
            UpdateInterface();
            Expect(fieldRadioSpeaker.Text == ChapterSequence.Speaker && sequence.Caption == BasinOperation.ReconRadio(side) &&
                fieldRadioText.Text.Contains($"[color=#{FactionInk(side).ToHtml(false)}]"),
                "Scouting reports identify the correct speaker and consistently color all five factions");
        }
        WaitFor(() => sequence.CanTakeCommand, 20, "Basin opening reaches handoff");
        Expect(startingEnemies.All(unit => unit.FiredAt < 0) &&
            startingEnemies.Sum(unit => Math.Max(0, unit.Hp)) == startingHealth, "The opening does not stage enemy combat");
        var trucks = world.Units.Where(unit => operation.IsStoryTruck(unit)).ToArray();
        Expect(trucks.Select((unit, index) => unit.Travel > 12 * Campaign.Tile &&
            Campaign.Dist(unit.P, operation.Freight.LoadingBay(index)) <= Campaign.Tile * .5f && unit.Cargo == 0)
            .All(docked => docked) &&
            operation.ConvoyParked && operation.Freight.Loads == 2,
            "Both delivery trucks park and their crates move onto the train before handoff");
        float parked = trucks.Sum(unit => unit.Travel);
        TakeCommand();
        Expect(basinObjective.Visible && basinRemaining.Text.Contains("5 / 5"), "Five factions remain after the opening");
        Expect(world.Live(0).Count(unit => !unit.T.Building) == 4 &&
            RiverbendMap.BasinWidth == RiverbendMap.IslandColumns && RiverbendMap.BasinHeight == RiverbendMap.IslandRows,
            "Basin starts with an economy-building force on the larger map");
        Expect(oil is { Side: 0, Deployed: true } && oil.P == oilSite && world.OreReceipts[0] == 0 &&
            world.Funds[0] == startingFunds && !world.CanSell(oil), "The oil derrick is active at the yard without pre-handoff cash");
        WaitFor(() => world.Funds[0] > startingFunds, BasinOperation.OilPayoutSeconds + 1, "The oil derrick provides the first payout without a power plant");
        Expect(world.Funds[0] == startingFunds + BasinOperation.OilPayout &&
            oil.LastReceipt == BasinOperation.OilPayout && world.OreReceipts[0] == 0,
            "Oil is credited and displayed separately from ore deliveries");
        Expect(world.CanDeploy(operation.CommandVehicle), "The player can deploy at the upper-left entrance");
        SetDiplomacy(true);
        Expect(factionLabels[5].Visible && factionLabels[5].Text == "边境独立旅", "All six factions appear in the roster");
        SetDiplomacy(false);
        var starts = world.River.Starts;
        for (int i = 0; i < starts.Length; i++)
            for (int j = i + 1; j < starts.Length; j++)
                Expect(Campaign.Dist(starts[i], starts[j]) > 72, "Basin headquarters have separate territories");
        Expect(starts.All(start => world.River.Connected(starts[0], start)), "All camps are reachable on land");
        var easternRail = new System.Drawing.Point(282, 139);
        Expect(world.River.Connected(starts[0], easternRail, wallCells.Contains),
            "The rail valley is traversable from the terminus to the east pass with all checkpoint walls in place");
        foreach (var pass in RiverbendMap.BasinChokes)
            Expect(!world.River.Connected(starts[0], easternRail, tile => Campaign.Dist(tile, pass) <= 13),
                $"The cliffs prevent a bypass around the pass at {pass}");
        Expect(world.River.Cells.Any(cell => cell.Railroad && cell.Ground == RiverbendMap.Surface.Bridge) &&
            world.River.Cells.Any(cell => cell.Ground == RiverbendMap.Surface.Marsh) &&
            world.River.Cells.Any(cell => cell.Height > 2), "The line crosses real river and elevated terrain tiles");
        Expect(world.River.Houses.All(house => Enumerable.Range(house.Lot.Left, house.Lot.Width).All(x =>
            Enumerable.Range(house.Lot.Top, house.Lot.Height).All(y => !world.River.At(x, y).Railroad))), "Neutral houses leave the tracks clear");
        Expect(world.Live(1).Any(unit => unit.T.Key == "factory") && world.Live(5).Any(unit => unit.T.Key == "refinery"),
            "Opponents open with independent production and mining");

        WaitFor(() => Enumerable.Range(1, world.FactionCount - 1).All(side => world.OreReceipts[side] > 0),
            125, "Each opposing camp mines and delivers ore under normal simulation");
        foreach (int side in new[] { 1, 4 })
            Expect(world.Live(side).Any(operation.IsCheckpointVehicle), "Signature vehicles keep their checkpoint assignments");
        Expect(trucks.All(unit => unit.Alive) && trucks.Sum(unit => unit.Travel) == parked, "Parked trucks are scenery during battle");
        var whiteStone = world.Live(2).First(unit => world.Armed(unit));
        world.CombatKill(oil, whiteStone);
        int fundsAfterOilLoss = world.Funds[0];
        Simulate(BasinOperation.OilPayoutSeconds + 1);
        Expect(world.Funds[0] == fundsAfterOilLoss, "Destroying the oil derrick stops the payouts");
        foreach (var enemy in world.Units.Where(unit => unit.Side == 1 && unit.Alive).ToArray())
            world.CombatKill(enemy, whiteStone);
        Simulate((float)MatchTempo.Step);
        Expect(world.Remaining(1) == 0 && operation.Orders.UnreadCount == 0,
            "AI receives its defeated opponent's order without interrupting the player");
        Expect(operation.Orders.Defeats.Last().Winner == 2 && operation.Orders.Defeats.Last().Defeated == 1,
            "The faction defeat records the actual opposing victor");
        var player = world.Live(0).First(unit => world.Armed(unit));
        foreach (var enemy in world.Units.Where(unit => unit.Side == 2 && unit.Alive).ToArray())
            world.CombatKill(enemy, player);
        Simulate((float)MatchTempo.Step);
        UpdateInterface();
        Expect(roadOrderOverlay.Visible && operation.Orders.UnreadCount == 2 && operation.Orders.Current == (2, 2),
            "Defeating the holder presents both orders, one sheet at a time");
        Expect(roadOrderRadio.Visible && roadOrderRadioText.Text.Contains("九点半断线之前") &&
            roadOrderRadioText.Text.Contains($"[color=#{FactionInk(2).ToHtml(false)}]") &&
            roadOrderCheckpoint.Text.Contains($"[color=#{FactionInk(2, true).ToHtml(false)}]"),
            "The first recovered order gets Xu's reaction and the holder uses the correct radio and paper colors");
        float slowingAt = world.Time;
        FinishOrderAnimation();
        Expect(world.Time > slowingAt && world.Time - slowingAt < .55f, "The battle decelerates before the paper is ready");
        float frozenAt = world.Time;
        AdvanceRoadOrder(.5f);
        Expect(world.Time == frozenAt && !world.Won && trucks.Sum(unit => unit.Travel) == parked,
            "The battle and convoy stay paused while reading an order");
        AcknowledgeRoadOrder();
        Expect(operation.Orders.Current == (2, 2), "The old sheet remains until it slides out");
        FinishOrderAnimation();
        Expect(operation.Orders.Current == (1, 2), "Inherited road order credits the faction that held it");
        Expect(roadOrderRadio.Visible && roadOrderRadioText.Text.Contains("隔了三分钟") &&
            roadOrderOrigin.Text.Contains($"[color=#{FactionInk(1, true).ToHtml(false)}]") &&
            roadOrderOrigin.Text.Contains($"[color=#{FactionInk(2, true).ToHtml(false)}]"),
            "Completing the 041+042 pair triggers Xu's conflict observation, and inherited orders color the holder and recipient separately");
        AcknowledgeRoadOrder();
        Expect(!CanControl, "The battle stays still while the last page leaves");
        FinishOrderAnimation();
        Expect(CanControl, "Reading all seized orders returns to the battle");
        var blockers = Enumerable.Range(0, 5).Select(index =>
        {
            var point = RiverbendMap.PortPoint(27, 75 + index * 2);
            return world.Spawn(index % 2 == 0 ? "tank" : "ifv", 0, point.X, point.Y);
        }).ToArray();
        Expect(blockers.All(unit => operation.Freight.IsOnTrack(unit.P)), "The stationary vehicles start inside the train corridor");
        foreach (var enemy in world.Units.Where(unit => unit.Side > 0 && unit.Alive && !unit.T.IsWall).ToArray())
            world.CombatKill(enemy, player);
        Simulate((float)MatchTempo.Step);
        Expect(world.Won && trucks.Sum(unit => unit.Travel) == parked, "The last enemy is the victory trigger");
        Simulate(.5f);
        Expect(!sequence.Departing && operation.Orders.UnreadCount == 3, "Final documents must be read before departure");
        ReadRemainingOrders();
        Expect(operation.Orders.ReadCount == 5, "All five unique road orders reach the player");
        WaitFor(() => operation.Freight.Travel > 0, 20, "Victory clears standing vehicles before release");
        UpdateInterface();
        Expect(fieldRadio.Visible && fieldRadioSpeaker.Text == ChapterSequence.Speaker && sequence.Caption == BasinOperation.ClearRailRadio, "Xu announces train clearance");
        Expect(blockers.All(unit => !operation.Freight.IsOnTrack(unit.P)) && operation.Freight.RouteClear && basinSequence.Elapsed < 3.2f,
            "The vehicles move onto the shoulder quickly before the train begins to move");
        Expect(operation.RailBarricades.All(wall => !wall.Alive), "Captured barricades are opened before release");
        WaitFor(() => sequence.Caption == BasinOperation.LeadRadio, 20, "Xu compares the received orders in the departure");
        UpdateInterface();
        Expect(fieldRadio.Visible && fieldRadioSpeaker.Text == ChapterSequence.Speaker, "Xu explains the significance of the received orders");
        WaitFor(() => operation.Freight.DepartureProgress >= .49f, 75, "The train approaches the midpoint");
        Expect(!Finished && sequence.Departing, "Results stay hidden before the midpoint");
        WaitFor(() => Finished, 3, "Basin results appear at the midpoint");
        Expect(operation.Freight.DepartureProgress is >= .5f and < .51f && !sequence.Complete,
            "Results appear while the departure is still in progress");
        var resultCamera = sequence.Camera();
        UpdateInterface();
        Expect(messagePanel.Visible && resultTitle.Visible && takeCommand.Visible && !messageSpeaker.Visible &&
            nextChapter.Visible && nextChapter.Text == "下一关 · 雾脊中继站" && resultMission.Text == "盆地岔口", "Basin result shows usable controls alongside the departure");
        Expect(sequence.Caption == BasinOperation.GoToRelayRadio || sequence.Caption == BasinOperation.LeadRadio,
            "Xu is still speaking as the train reaches the result");
        WaitFor(() => sequence.Caption == BasinOperation.GoToRelayRadio, 40, "Xu's last radio line plays during the result");
        UpdateInterface();
        Expect(fieldRadio.Visible && messagePanel.Visible && fieldRadio.Position.Y + fieldRadio.Size.Y < messagePanel.Position.Y,
            "The closing radio and result have separate space on screen");
        WaitFor(() => sequence.Complete, 120, "The closing scene finishes behind the result");
        Expect(Finished && operation.Freight.AtEnd && !world.Battlefield.Contains(operation.Freight.Wagon(1).Position) &&
            Campaign.Dist(resultCamera, basinSequence.Camera()) > 70 * Campaign.Tile,
            "The camera and train continue moving after the result, until the last wagon leaves");
        UpdateInterface();
        Expect(trucks.Sum(unit => unit.Travel) == parked && trucks.All(unit => unit.Cargo == 0) &&
            operation.Freight?.Travel > 24 * Campaign.Tile,
            "The trucks stay at the terminal while the loaded train departs along the track");
        var basinMap = world.River;
        Expect(Campaign.Dist(basinSequence.Camera(), RiverbendMap.BasinExitView) < .01f,
            "Basin's closing settles on the fork between the railway and uphill road");
        GD.Print("PASS: Basin chapter / checkpoints, oil supply, rail clearing, and moving train behind the midpoint results.");
        nextChapter.EmitSignal(Button.SignalName.Pressed);
        Expect(activeChapter == CampaignChapter.Relay && sequence.Opening, "Basin success leads into Relay");
        Expect(sequence.Camera() == RiverbendMap.RelayEntryView && ((RelaySequence)sequence).EntryZoom == BasinSequence.PassZoom,
            "Relay reopens on the same fork at the same camera scale");
        for (int x = 293; x <= 313; x++)
            for (int y = 101; y <= 121; y++)
            {
                var counterpart = RiverbendMap.RelayPassCell(x, y);
                var a = basinMap.At(x, y);
                var b = world.River.At(counterpart.X, counterpart.Y);
                Expect(a.Ground == b.Ground && a.Height == b.Height && a.Tree == b.Tree && a.Variation == b.Variation,
                    "The Basin to Relay cut shares its road, creek, rock and trees");
            }
    }

    private void VerifyRelay()
    {
        Expect(world.RelayMission && world.RelayStation is { Side: 1 } &&
            world.StoryFactionName(1) == "雾脊驻站守军", "Relay opens on its mountain map with station guards");
        Expect(view.Art.Frame("b08/relay/background") != null &&
            view.Art.Frame("b08/relay/idle/0") != null, "The objective has its station model and animated equipment");
        WaitFor(() => ((RelaySequence)sequence).RadioSpeaker.Contains("中继站外岗"), 22, "The station guard answers by radio");
        UpdateInterface();
        Expect(fieldRadio.Visible && sequence.Caption.Contains("伪造调度令"), "The opening presents the charge against the vanguard");
        WaitFor(() => sequence.CanTakeCommand, 48, "Relay intro reaches handoff");
        TakeCommand();
        Expect(CanControl && relayObjective.Visible && relayProgress.Value == 0, "Relay enters playable battle with an objective meter");
        Expect(world.CanMoveTo(sequence.CommandVehicle, RiverbendMap.ShimenSeam),
            "The existing approach connects to the new east-valley exit for vehicles");
        Expect(world.CanMoveTo(sequence.CommandVehicle, RiverbendMap.RelayEntryView),
            "Vehicles can take the new road between the Basin approach and the Relay deployment area");
        var station = world.RelayStation;
        var engineer = world.Live(0).First(unit => unit.T.Key == "engineer");
        Expect(world.Move(engineer, RiverbendMap.RelayWorld(47, 30), false), "An engineer can route up to the station approach");

        // Isolate the objective's capture and scoring flow from the length of the battle.
        foreach (var guard in world.Units.Where(unit => unit.Side == 1 && unit != station)) guard.Hp = 0;
        world.Halt(engineer);
        engineer.P = new Point(station.P.X - 4 * Campaign.Tile, station.P.Y);
        Expect(world.EngineerOrder(engineer, station), "Engineer can take over the relay station");
        WaitFor(() => station.Side == 0 && world.RelayProgress > 0, 35, "Capture starts restoring the line");
        UpdateInterface();
        Expect(fieldRadio.Visible && fieldRadioText.Text.Contains("翻当晚的底档"), "Initial capture explains the reason to hold the station");
        float progress = world.RelayProgress;
        station.Side = 1;
        Simulate((float)MatchTempo.Step);
        Expect(world.RelayProgress == progress, "Losing control pauses restoration");
        station.Side = 0;
        Simulate((float)MatchTempo.Step);
        Expect(world.RelayProgress > progress, "Retaking the station resumes the previous progress");
        Expect(sequence.FieldRadio == null, "Retaking does not replay the first capture radio");
        WaitFor(() => world.RelayProgress >= 90, 95, "Relay reaches one quarter");
        UpdateInterface();
        Expect(fieldRadio.Visible && fieldRadioText.Text.Contains("手上五份令"), "The quarter progress report appears in the full radio panel");
        WaitFor(() => world.RelaySupportResolved, 95, "Relay reaches half restoration");
        UpdateInterface();
        Expect(fieldRadio.Visible && fieldRadioText.Text.Contains("东麓公路没动静"), "The half progress support notice has its own radio slot");
        WaitFor(() => world.RelayProgress >= 270, 95, "Relay reaches three quarters");
        UpdateInterface();
        Expect(fieldRadio.Visible && fieldRadioText.Text.Contains("全是贺峻签的") && fieldRadioText.Text.Contains("完整底档导出来"), "The three-quarter report reveals He Jun and appears in the full radio panel");
        WaitFor(() => sequence.Departing, Campaign.RelayDuration + 8, "Completing the relay objective enters the closing scene");
        Expect(sequence.Caption.Contains("互相打架的调度令") && sequence.Caption.Contains("贺峻"),
            "The closing scene summarizes the fabricated orders and cut line");
        WaitFor(() => ((RelaySequence)sequence).RadioSpeaker.Contains("梁绍"), 36, "Liang makes contact from Shimen");
        Expect(sequence.Caption.Contains("043 的时间") && sequence.Caption.Contains("盆地那笔账") && sequence.Caption.Contains("真到站了"),
            "Liang acknowledges Basin, verifies only 043 and confirms the train is already at Shimen");
        WaitFor(() => sequence.Caption.Contains("我替你们送"), 36, "Liang offers to deliver supplies in exchange for holding the yard");
        var relay = (RelaySequence)sequence;
        WaitFor(() => relay.ShowingRoad, 20, "Relay's closing follows the downhill road");
        CenterSequence();
        Expect(view.World == world, "The road shot begins on the playable relay map");
        var outbound = view.Outbound;
        Expect(outbound != null && !world.Units.Contains(outbound.Lead), "The column does not modify the saved battle");
        var start = outbound.Lead.P;
        WaitFor(() => relay.ShowingShimen, 34, "The camera crosses into the Shimen valley");
        CenterSequence();
        Expect(view.World.River.IsShimenArrival && view.World != world && world.Won,
            "The Shimen arrival renders separately from the completed Relay battle");
        Expect(view.World == outbound.Arrival && view.Outbound == null && Campaign.Dist(start, outbound.Lead.P) > 30 * Campaign.Tile,
            "The same vehicles carry through the camera handoff");
        VerifyDepartureRoute(outbound);
        var seam = RiverbendMap.ShimenSeam;
        int seamX = (int)(seam.X / Campaign.Tile), seamY = (int)(seam.Y / Campaign.Tile);
        for (int x = seamX - 8; x <= seamX + 8; x++)
            for (int y = seamY - 8; y <= seamY + 8; y++)
            {
                var a = world.River.At(x, y);
                var b = view.World.River.At(x, y);
                Expect(a.Ground == b.Ground && a.Height == b.Height && a.Tree == b.Tree && a.Variation == b.Variation,
                    "The cut reuses the same terrain around the road bend");
            }
        WaitFor(() => Finished, 80, "Relay closing reaches the result");
        UpdateInterface();
        Expect(messagePanel.Visible && resultMission.Text == "雾脊中继站" && nextChapter.Visible && nextChapter.Text.Contains("石门货场") &&
            sequence.Debrief.Last().Contains("共守卸车"), "Relay closes with the lead to Shimen");
        GD.Print("PASS: Relay chapter / map, station art, approach, engineer capture, restoration, opening and closing radio.");
    }

    private void VerifyShimenSight()
    {
        var deployed = world.Units.Where(u => u.Deployed && world.Battlefield.Contains(u.P)).ToArray();
        Expect(world.GlobalVision && deployed.All(world.Visible) &&
            deployed.Any(u => u.Side == 1 && u.T.Foot) && deployed.Any(u => u.Side == 2 && u.T.Building),
            "Unscouted enemy soldiers and buildings are visible to the player");
        for (int side = 0; side < world.FactionCount; side++)
        {
            Expect(deployed.All(u => world.VisibleTo(side, u)) && world.Ore.All(p => world.Explored(side, p.P)) &&
                world.Seen(side, 0, 0) && world.Seen(side, world.MapFogCols - 1, world.MapFogRows - 1) &&
                !world.Seen(side, -1, 0), $"Shimen side {side} sees the entire battlefield, including new contacts");
        }
    }

    private static void VerifyShimenAlliedTraffic()
    {
        const float step = (float)MatchTempo.Step;
        var yard = Campaign.OpenShimen();
        yard.PrepareBattleNavigation();
        Piece At(string type, int side, int x, int y)
        {
            var p = yard.River.ShimenWorld(x, y);
            return yard.Spawn(type, side, p.X, p.Y);
        }

        var end = yard.River.ShimenWorld(325, -15);
        foreach (var (driver, walker) in new[] { (3, 0), (0, 3), (1, 2), (2, 1) })
        {
            var tank = At("tank", driver, 317, -15);
            var foot = At("squad", walker, 321, -15);
            var position = foot.P;
            yard.Attack(tank, foot, force: true);
            yard.CombatKill(foot, tank);
            Expect(tank.Target == null && !yard.CanCrush(tank, foot) && foot.Hp == foot.T.Hp &&
                tank.Experience == 0, "An allied soldier cannot be attacked or killed");
            Expect(yard.CanMoveTo(tank, position) && yard.Move(tank, position, false) &&
                Campaign.Dist(tank.Goal, position) is >= Campaign.Tile * .9f and <= Campaign.Tile * 1.5f &&
                tank.Path.Last() == tank.Goal, "A click on an ally parks the vehicle in an adjacent cell");
            Expect(yard.Move(tank, end, false), "An allied soldier does not close the road");
            for (int i = 0; i < 480 && tank.Path.Count > 0; i++)
            {
                yard.MoveHarborVehicle(tank, step, followTraffic: false);
                Expect(Campaign.Dist(tank.P, position) >= Campaign.Tile * .9f,
                    "The driver detours before reaching allied infantry");
            }
            Expect(Campaign.Dist(tank.P, end) < .1f && foot.P == position && foot.Hp == foot.T.Hp &&
                foot.Path.Count == 0, "Allied traffic leaves the other commander's orders intact");
            yard.Units.Remove(tank);
            yard.Units.Remove(foot);
        }

        var car = At("tank", 3, 298, 18);
        var crossing = At("squad", 0, 302, 15);
        var roadEnd = yard.River.ShimenWorld(306, 18);
        var farSide = yard.River.ShimenWorld(302, 21);
        Expect(yard.Move(car, roadEnd, false) && yard.Move(crossing, farSide, false), "Set up crossing paths");
        bool yielded = false;
        for (int i = 0; i < 480; ++i)
        {
            yard.MoveHarborVehicle(car, step);
            yard.MoveHarborVehicle(crossing, step);
            yielded |= car.TrafficBlocked > 0;
            Expect(Math.Abs(car.P.Y - roadEnd.Y) < .1f && Campaign.Dist(car.P, crossing.P) > Campaign.Tile * .9f,
                "The driver waits for the crossing instead of turning to follow the soldier");
        }
        Expect(yielded && Campaign.Dist(car.P, roadEnd) < .1f && Campaign.Dist(crossing.P, farSide) < .1f &&
            crossing.Hp == crossing.T.Hp, "Both units finish their original moves");
        yard.Units.Remove(car);
        yard.Units.Remove(crossing);

        // A guard route may predate the infantry's arrival (including a restored order).
        var returning = At("tank", 3, 298, 18);
        Expect(yard.GuardAt(returning, roadEnd), "Issue the original unoccupied guard order");
        var late = At("engineer", 0, 306, 18);
        // The real west guard used to keep driving into the player's occupied post.
        var guard = yard.Live(3).Single(u => u.T.Key == "tank" && u != returning);
        var sentry = At("squad", 0, 304, -18);
        var post = sentry.P;
        for (int i = 0; i < 450; i++)
        {
            yard.Tick(step);
            Expect(guard.Target != sentry && guard.MovingFireTarget != sentry && guard.TrafficBlocked == 0,
                "The Shimen guard never pursues or pushes the player's sentry");
        }
        Expect(late.Hp == late.T.Hp && late.P == roadEnd && !returning.GuardTravelling &&
            returning.TrafficBlocked == 0 && Campaign.Dist(returning.P, roadEnd) is >= Campaign.Tile * .9f and <= Campaign.Tile * 1.5f,
            "A guard route adapts to a later arrival without pushing the engineer");
        Expect(sentry.Hp == sentry.T.Hp && sentry.P == post && !guard.GuardTravelling &&
            guard.GuardHome is Point home && Campaign.Dist(guard.P, home) < .1f &&
            Campaign.Dist(post, home) is >= Campaign.Tile * .9f and <= Campaign.Tile * 3,
            "Guard finishes at a nearby unoccupied post");
        GD.Print("PASS: Shimen allied traffic, crossing priority, guard assignment and kill protection.");
    }

    private static void VerifyShimenBalance()
    {
        var yard = Campaign.OpenShimen();
        Expect(yard.Funds.Take(4).SequenceEqual(new[] { 9000, 5800, 5800, 6500 }),
            "Shimen opening budgets for player, North Line, Baishi and Liang");
        var remote = yard.Live(0).First(u => u.T.Foot);
        foreach (int side in new[] { 1, 2 })
        {
            var post = yard.Live(side).Single(u => u.T.Key == "post");
            var close = yard.Spawn("squad", 0, post.P.X, post.P.Y + 3 * Campaign.Tile);
            Piece[] contacts = [remote, close];
            Expect(yard.VisibleTo(side, remote) && yard.VisibleTo(side, close),
                "Both local and distant infantry remain on the live map");
            for (int orders = 0; orders < 6; ++orders)
            {
                var sample = yard.RecruitmentContacts(side, orders, contacts);
                Expect(orders % 3 == 2 ? sample.Length == 1 && sample[0] == close : sample.Length == 0,
                    "Only every third enemy order can react, using its own observers");
            }
            Expect(yard.RecruitmentContacts(3 - side, 2, contacts).Length == 0,
                "Enemy camps do not share local recruitment sightings");
            Expect(yard.RecruitmentContacts(3, 0, contacts) == contacts,
                "Liang's recruitment retains the full view");

            var edge = Campaign.Footprint(post.T, post.P).Bottom;
            var gun = yard.Spawn("arty", 3, post.P.X, edge + 15.7f * Campaign.Tile);
            Expect(!yard.ThreatensAsset(gun, post), "Distant units across the river do not lock a camp in defense");
            gun.P = new Point(post.P.X, edge + yard.CombatRange(gun));
            Expect(yard.ThreatensAsset(gun, post), "A unit in range still triggers the defensive response");
            var sniper = yard.Spawn("sniper", 3, post.P.X, edge + 4 * Campaign.Tile);
            Expect(!yard.ThreatensAsset(sniper, post), "An ineffective attack does not immobilize the camp");
        }
        yard.Time = 610;
        Expect(yard.DesiredDefenses(1, urgent: true) == 3 && yard.DesiredDefenses(2, urgent: true) == 3 &&
            yard.DesiredDefenses(3, urgent: true) == 7 && new Campaign(basin: true) { Time = 610 }.DesiredDefenses(1, urgent: true) == 7,
            "Only the two Shimen enemies limit emergency fortification");

        var crossing = Campaign.OpenShimen();
        var west = crossing.River.ShimenWorld(301, -34);
        var east = crossing.River.ShimenWorld(339, -34);
        var squad = Enumerable.Range(0, 6).Select(i => crossing.Spawn("squad", 0,
            west.X + (i - 3) * Campaign.Tile, west.Y)).ToArray();
        squad[5].P = east;
        Expect(crossing.ShimenPushOpponent() == -1, "Scouts split across two crossings do not call the reserve");
        squad[5].P = crossing.River.ShimenWorld(301, -14);
        squad[5].Advancing = true;
        squad[5].Goal = west;
        Expect(crossing.ShimenPushOpponent() == 1, "A westbound advance joins the troops on the far bank");
        foreach (var unit in squad) { unit.Advancing = true; unit.Goal = east; }
        Expect(crossing.ShimenPushOpponent() == 2, "Changing the main push changes the relief column's destination");
        GD.Print("PASS: Shimen credits, recruitment, sight, fortification and joint advance.");
    }

    private static void VerifyShimenDefense()
    {
        var battle = Campaign.OpenShimen();
        battle.PrepareBattleNavigation();
        void Advance(int seconds)
        {
            for (int i = 0; i < seconds / MatchTempo.Step; i++) battle.Tick((float)MatchTempo.Step);
        }
        Advance(12);
        var posts = battle.Live(3).Where(u => u.T.Key == "post").OrderBy(u => u.P.X).ToArray();
        var troops = battle.Live(3).Where(u => !u.T.Building && battle.Armed(u)).ToArray();
        var reserve = troops.Single(u => u.T.Key == "ifv" && u.P.Y > battle.River.ShimenWorld(320, 0).Y);
        var start = reserve.P;
        Piece[] Raid(int side, int x)
        {
            var group = new Piece[3];
            for (int i = 0; i < group.Length; i++)
            {
                var p = battle.River.ShimenWorld(x + i % 2, -20 - i / 2);
                group[i] = battle.Spawn("tank", side, p.X, p.Y);
                battle.Attack(group[i], posts[side - 1]);
            }
            return group;
        }

        var east = Raid(2, 338);
        Advance(1);
        Expect(east.Contains(reserve.Target) && reserve.Path.Count > 0 &&
            troops.Any(u => u.T.Foot && east.Contains(u.Target)) &&
            troops.Any(u => u.T.Key == "tank" && u.Target == null && u.GuardHome.HasValue),
            "The east alarm mobilizes infantry and the inner reserve without emptying the west post");
        var west = Raid(1, 300);
        Advance(2);
        Expect(Campaign.Dist(start, reserve.P) > Campaign.Tile &&
            troops.Any(u => u.T.Foot && west.Contains(u.Target)) &&
            troops.Any(u => u.T.Foot && east.Contains(u.Target)),
            "The reserve actually moves and infantry respond on both fronts");
        Advance(23);
        Expect(troops.Any(u => u.T.Foot && u.FiredAt > 12 && u.P.X < start.X) &&
            troops.Any(u => u.T.Foot && u.FiredAt > 12 && u.P.X > start.X),
            "Infantry reach firing positions on both approaches");
        foreach (var enemy in east.Concat(west)) enemy.Hp = 0;
        Advance(2);
        Expect(reserve.Target == null && reserve.GuardHome is Point home && Campaign.Dist(home, start) < 2 * Campaign.Tile,
            "The reserve resumes its home assignment when the yard clears");
        GD.Print("PASS: Shimen mobile defense, simultaneous bridge alerts, infantry contact and stand-down.");
    }

    private static void VerifyShimenReinforcements()
    {
        var yard = Campaign.OpenShimen();
        yard.PrepareBattleNavigation();
        Piece At(string type, int side, int x, int y)
        {
            var p = yard.River.ShimenWorld(x, y);
            return yard.Spawn(type, side, p.X, p.Y);
        }
        void Advance(int seconds)
        {
            for (int i = 0; i < seconds / MatchTempo.Step; i++) yard.Tick((float)MatchTempo.Step);
        }

        // Exercise the expanded guard AND excess recruits. The opening six
        // looked correct even when the entire second line stayed behind HQ.
        At("refinery", 3, 337, 10);
        var reinforcements = Enumerable.Range(0, 18).Select(i =>
            At(i % 3 == 0 ? "ifv" : "squad", 3, 317 + i % 6 * 2, 17 + i / 6 * 2)).ToArray();
        Advance(65);
        var front = yard.River.ShimenWorld(320, -5);
        Expect(reinforcements.Count(u => u.Deployed && u.P.Y <= front.Y) >= 12 &&
            reinforcements.Any(u => u.P.Y <= front.Y && u.P.X < front.X - 8 * Campaign.Tile) &&
            reinforcements.Any(u => u.P.Y <= front.Y && u.P.X > front.X + 8 * Campaign.Tile),
            "Reinforcements physically cover both approaches instead of waiting at HQ");

        var westernBase = yard.River.ShimenWorld(289, -10);
        var asset = yard.Live(0).MinBy(u => Campaign.Dist(u.P, westernBase));
        var raid = Enumerable.Range(0, 6).Select(i => At("tank", 1, 289 + i % 3, -11 - i / 3)).ToArray();
        foreach (var unit in raid) yard.Attack(unit, asset);
        float alarm = yard.VisualTime;
        Advance(2);
        Expect(reinforcements.Count(u => raid.Contains(u.Target)) >= 3 &&
            yard.Live(3).Any(u => !u.T.Building && yard.Armed(u) && u.GuardHome.HasValue &&
                Campaign.Dist(u.P, yard.River.ShimenWorld(339, -17)) < 5 * Campaign.Tile),
            "A raid on the player's western base gets help without abandoning the east bridge");
        Advance(16);
        Expect(reinforcements.Any(u => u.FiredAt > alarm && u.P.X < front.X - 8 * Campaign.Tile),
            "Reinforcements reach the player and engage before the raid is over");
        GD.Print("PASS: Shimen rear reserves, shared defense and western reinforcement.");
    }

    private void VerifyShimen()
    {
        VerifyShimenBalance();
        VerifyShimenAlliedTraffic();
        VerifyShimenDefense();
        VerifyShimenReinforcements();
        ResetChapter(true, CampaignChapter.Shimen);
        var shimen = (ShimenSequence)sequence;
        Expect(world.FactionCount == 4 && world.TeamOf(3) == 0 && world.TeamOf(2) == 1 &&
            world.AreAllies(0, 3) && world.AreAllies(1, 2) && world.AreHostile(3, 1) &&
            !world.AreHostile(3, 0), "Shimen uses the authored 2v2 teams");
        Expect(Campaign.OpenGreyhaven().TeamOf(1) == 1 && new Campaign(basin: true).TeamOf(3) == 3,
            "Older chapters keep individual factions");

        VerifyShimenSight();
        Expect(shimen.Voice == RadioFace.Liang && shimen.Caption.Contains("来得正好"), "Shimen default Liang line");
        world.BasinStrikeReport = (1 << 3) | (1 << 2);
        Expect(shimen.Caption.Contains("那发重导弹"), "Liang remembers a strike against his camp");
        WaitFor(() => shimen.RadioSpeaker.Contains("陆峥"), 40, "Shimen reaches Lu's opening line");
        Expect(shimen.Voice == RadioFace.Lu && shimen.Caption.Contains("重火力"), "Lu reacts to a strike against the northern coalition");
        world.BasinStrikeReport = 1 << 3;
        Expect(shimen.Caption.Contains("伪造调度令"), "A strike against Liang does not change Lu's line");
        WaitFor(() => sequence.CanTakeCommand, 50, "Shimen reaches handoff");
        TakeCommand();

        var arrival = Campaign.OpenShimenArrival();
        VerifyFreightTrack(arrival.River, world.River);
        foreach (var anchor in arrival.Units)
            Expect(world.Units.Any(u => u.T == anchor.T && u.Side == anchor.Side &&
                u.P == world.River.FromShimenArrival(anchor.P)), "Shimen preserves arrival anchor " + anchor.Id);

        Expect(world.River.Bridges.Count == 2 && world.River.Bridges.All(b => !b.IsEmpty),
            "Both Shimen lanes cross the river");
        foreach (var house in world.River.Houses)
            for (int row = house.Lot.Top; row < house.Lot.Bottom; row++)
                for (int col = house.Lot.Left; col < house.Lot.Right; col++)
                    Expect(!world.River.At(col, row).Railroad, "Shimen buildings clear the freight track");
        var homes = Enumerable.Range(0, 4).Select(world.Home).ToArray();
        var map = world.River;
        Expect(map.FreightYard && map.Labels.Count == 0 && map.Sidings.Length == 1 &&
            map.Houses.Count == 1 && map.Houses[0].Kind == "warehouse" && map.Houses[0].Lot.Width == 7 &&
            world.Units.Count(u => u.Alive && u.T.Civilian) == 1 &&
            arrival.Units.Count(u => u.Alive && u.T.Civilian) == 1 &&
            map.YardProps.SequenceEqual(arrival.River.YardProps.Select(prop =>
                prop with { Anchor = map.FromShimenArrival(prop.Anchor) })),
            "Shimen shares an unlabelled rail terminal with the previous chapter");
        var hall = world.Units.Single(u => u.Alive && u.T.Civilian);
        Expect(hall.Side < 0 && world.HouseCapacity(hall) == 6 &&
            world.CanEnterHouse(world.Live(0).First(u => u.T.Key == "engineer"), hall),
            "Only the neutral freight hall can be claimed and garrisoned");
        var oldYard = Campaign.OpenShimen();
        Piece OldLot(string key, int side, int x, int y)
        {
            var p = oldYard.River.ShimenWorld(x, y);
            return oldYard.Spawn(key, side, p.X, p.Y);
        }
        var spare = OldLot("warehouse", 3, 321, -10);
        var vacant = OldLot("residence", -1, 345, -38);
        var playerLot = OldLot("municipal", -1, 297, -10);
        var defended = OldLot("warehouse", 3, 313, -10);
        var occupant = oldYard.Live(3).First(u => u.T.Key == "squad");
        var worker = OldLot("engineer", 1, 341, -38);
        occupant.Carrier = defended;
        worker.Entering = vacant;
        var playerWorker = oldYard.Live(0).First(u => u.T.Key == "engineer");
        playerWorker.Entering = playerLot;
        oldYard.RetireUnusedShimenHouses();
        Expect(!vacant.Alive && !spare.Alive && worker.Alive && worker.Entering == null &&
            defended.Alive && occupant.Carrier == defended && playerLot.Alive && playerWorker.Entering == playerLot,
            "Old yard checkpoints release unused lots without losing troops or player orders");

        var line = map.ShimenWorld(320, -25);
        Expect(homes[0].Y > line.Y && homes[3].Y > line.Y && homes[1].Y < line.Y && homes[2].Y < line.Y &&
            homes[1].Y == homes[2].Y && homes[1].X < line.X && homes[2].X > line.X &&
            homes[0].X < homes[3].X && Campaign.Dist(homes[0], homes[3]) < Campaign.Dist(homes[0], homes[1]),
            "Allies share a bank, enemy camps follow the native rail axis across the river");
        foreach (var bridge in map.Bridges)
        {
            Expect(bridge.Width == 6 && bridge.Height == 10, "Bridge uses the oblique six-cell road alignment");
            for (int row = bridge.Top; row < bridge.Bottom; row++)
                for (int col = bridge.Left; col < bridge.Right; col++)
                    Expect(map.At(col, row).Ground == RiverbendMap.Surface.Bridge, "Continuous bridge deck");
            Expect(map.At(bridge.Left - 1, bridge.Top + 5).Ground == RiverbendMap.Surface.Water &&
                map.At(bridge.Right, bridge.Top + 5).Ground == RiverbendMap.Surface.Water,
                "Each bridge crosses the actual channel");
        }
        foreach (var obstacle in map.YardBarriers)
            Expect(!world.CanMoveTo(shimen.CommandVehicle, Campaign.Middle(obstacle)),
                "The train, crane feet and stacks block movement");
        foreach (var building in world.Units.Where(u => u.T.Building))
        {
            var lot = Campaign.Footprint(building.T, building.P);
            Expect(!map.YardBarriers.Any(r => lot.IntersectsWith(r)) &&
                !world.Units.Any(u => u != building && u.T.Building && lot.IntersectsWith(Campaign.Footprint(u.T, u.P))),
                $"No overlap between buildings, rolling stock and machinery at {building.P}");
        }
        var route = map.ShimenConvoyRoute;
        for (int i = 1; i < route.Length; ++i)
        {
            int samples = (int)Math.Ceiling(Campaign.Dist(route[i - 1], route[i]) / (Campaign.Tile * .25f));
            for (int j = 0; j < samples; ++j)
            {
                var p = HarborOperation.Glide(route[i - 1], route[i], (float)j / samples);
                if (!world.Battlefield.Contains(p)) continue;
                var cell = map.At((int)Math.Floor(p.X / Campaign.Tile), (int)Math.Floor(p.Y / Campaign.Tile));
                Expect(cell is { Ground: RiverbendMap.Surface.Road or RiverbendMap.Surface.Ramp } &&
                    !map.YardBarriers.Any(r => r.Contains(p)) &&
                    !world.Units.Any(u => u.T.Building && Campaign.Footprint(u.T, u.P).Contains(p)),
                    $"Dispatch lane is clear from the platform to the highland at {p}");
            }
        }
        var apron = RiverbendMap.ShimenApron;
        for (int y = apron.Top; y < apron.Bottom; y++)
            for (int x = apron.Left; x < apron.Right; x++)
            {
                var place = world.River.ShimenCell(x, y);
                var old = arrival.River.At(x, y);
                var ground = world.River.At(place.X, place.Y);
                Expect(old.Ground == ground.Ground && old.Height == ground.Height &&
                    old.Tree == ground.Tree && old.Railroad == ground.Railroad && old.Variation == ground.Variation,
                    $"The chapter transition preserves the apron at {x}, {y}");
            }

        var alliedFactory = world.Live(3).Single(unit => unit.T.Key == "factory");
        var engineer = world.Live(0).Single(unit => unit.T.Key == "engineer");
        var vehicle = world.Live(0).Single(unit => unit.T.Key == "ifv");
        Expect(world.CanDeploy(shimen.CommandVehicle), "The arrival MCV can deploy at the west entrance");
        VerifyShimenSight();
        Expect(!arrival.GlobalVision && !Campaign.OpenGreyhaven().GlobalVision && !new Campaign(relay: true).GlobalVision &&
            !new Campaign(basin: true).GlobalVision, "The arrival shot and previous missions keep normal exploration");
        Expect(!world.CanEngineer(engineer, alliedFactory) && !world.CanAttackTarget(vehicle, alliedFactory),
            "Engineers and armed units cannot target allied buildings");
        world.Attack(vehicle, alliedFactory, true);
        Expect(vehicle.Target == null, "Forced direct attack also respects allies");
        Expect(!world.CanCrush(shimen.CommandVehicle, world.Live(3).First(u => u.T.Foot)),
            "Vehicles cannot crush allied infantry");

        var cursor = world.Live(3).First(unit => unit.T.Key == "ifv");
        view.Center(cursor.P);
        selected.Clear();
        selected.Add(vehicle);
        Expect(DescribePointer(view.Screen(cursor.P), false, false, false).Kind != PointerKind.Attack,
            "Hovering Liang's unit never shows an attack reticle");
        IssueMapCommand(view.Screen(cursor.P), cursor.P, cursor, false, false, false);
        Expect(vehicle.Target == null, "Right-clicking Liang's unit cannot attack it");

        foreach (var (name, target) in new[]
        {
            ("west road", world.River.ShimenWorld(280, -2)),
            ("west crossing", world.River.ShimenWorld(299, 1)),
            ("east crossing", world.River.ShimenWorld(336, 1)),
            ("north road", world.River.ShimenWorld(301, -25)),
            ("east bridge", world.River.ShimenWorld(339, -25)),
            ("enemy bank", world.River.ShimenWorld(320, -34)),
            ("highland exit", world.River.ShimenWorld(260, -21))
        })
            Expect(world.CanMoveTo(shimen.CommandVehicle, target), $"MCV can reach Shimen's {name}");

        var point = world.River.ShimenWorld(283, -11);
        var n = world.Spawn("tank", 1, point.X, point.Y);
        var m = world.Spawn("squad", 2, point.X + Campaign.Tile, point.Y);
        var ally = world.Spawn("squad", 3, point.X + 3 * Campaign.Tile, point.Y);
        var cannon = world.Spawn("arty", 0, point.X - 5 * Campaign.Tile, point.Y);
        float alliedHealth = ally.Hp;
        world.Attack(n, m, true);
        Expect(n.Target == null && world.Suppress(cannon, ally.P), "Alliance also applies to the opposing coalition");
        WaitFor(() => cannon.FiredAt >= 0, 12, "Artillery fires across the friendly line");
        Expect(ally.Hp == alliedHealth, "Ground fire spread leaves allies intact");
        n.Hp = m.Hp = cannon.Hp = ally.Hp = 0;

        // Exercise the actual economy before isolating campaign scoring from match length.
        int deploymentEnd = world.Units.Max(unit => unit.Id);
        WaitFor(() => Enumerable.Range(1, 3).All(side => world.OreReceipts[side] > 0 &&
            world.Units.Any(u => u.Side == side && u.Id > deploymentEnd && u.T.Producer == "factory")),
            185, "All three AI factions mine, unload and produce vehicles from their own queues");
        VerifyShimenSight();
        Expect(world.Units.Where(u => u.Alive && u.Target != null).All(u => world.AreHostile(u.Side, u.Target.Side)),
            "Automatic contact and strategic orders never target either team's partners");

        foreach (var unit in world.Units.Where(unit => unit.Side == 1)) unit.Hp = 0;
        Simulate((float)MatchTempo.Step);
        Expect(!world.Won && !world.Lost && world.ShimenEnemies == 1, "One hostile faction remaining keeps the battle active");
        foreach (var unit in world.Units.Where(unit => unit.Side == 2)) unit.Hp = 0;
        WaitFor(() => sequence.Departing, 20, "Both hostile factions eliminated triggers the convoy");
        var trucks = world.Live(3).Where(shimen.IsTruck).ToArray();
        Expect(trucks.Length == ShimenSequence.ConvoySize &&
            trucks.All(u => !u.Mining && u.Cargo == ReferenceBalance.MinerStorage), "The whole column leaves fully loaded");
        var lane = map.ShimenWorld(289, -17);
        var parked = world.Spawn("tank", 0, lane.X, lane.Y);
        var roadPost = world.Spawn("post", 0, lane.X - 5 * Campaign.Tile, lane.Y);
        Expect(shimen.OccupiesLane(parked) && shimen.OccupiesLane(roadPost) &&
            !shimen.OccupiesLane(hall), "The departure set clears stopped traffic and buildings, preserving the warehouse");
        var radius = UnitGroundMetric.Radius("miner");
        var obstacles = map.YardBarriers.Append(Campaign.Footprint(hall.T, hall.P)).Select(r =>
        {
            r.Inflate(radius, radius);
            return r;
        }).ToArray();
        for (int step = 0; step < 1500 && !sequence.Complete; ++step)
        {
            Simulate((float)MatchTempo.Step);
            for (int i = 0; i < trucks.Length; i++)
            {
                Expect(!obstacles.Any(r => r.Contains(trucks[i].P)), "Truck body clears the warehouse, train, gate and loading shed");
                for (int j = 0; j < i; ++j)
                    Expect(Campaign.Dist(trucks[i].P, trucks[j].P) > 2 * radius, "Trucks stay separate through bends and beyond the pass");
            }
        }
        Expect(sequence.Complete && parked.Alive && roadPost.Alive && parked.P == lane &&
            trucks.All(t => t.Travel > 60 * Campaign.Tile), "Closing shot leaves battle assets intact and dispatches all loads");
        Expect(world.Won && !world.Lost && trucks.All(u => !world.Battlefield.Contains(u.P)) &&
            sequence.Debrief.Last().Contains("雾脊高地"), "Convoy leaves the map and the outcome leads toward the highland");

        var defeated = Campaign.OpenShimen();
        foreach (var unit in defeated.Units.Where(unit => unit.Side == 3 && unit.T.Key != "power")) unit.Hp = 0;
        for (int i = 0; i < 125 && !defeated.Lost; i++) defeated.Tick((float)MatchTempo.Step);
        Expect(defeated.HasSurrendered(3) && defeated.Lost && !defeated.Won && defeated.ShimenFailure.Contains("失去来源"),
            "Liang's surrender loses the mission even with player forces present");
        var playerDefeated = Campaign.OpenShimen();
        foreach (var unit in playerDefeated.Units.Where(unit => unit.Side == 0)) unit.Hp = 0;
        playerDefeated.Tick((float)MatchTempo.Step);
        Expect(playerDefeated.Lost && !playerDefeated.Won && !playerDefeated.ShimenAllyLost,
            "Losing the player expedition also loses Shimen");
        GD.Print("PASS: Shimen campaign / arrival anchors, vehicle routes, alliance and visibility, live AI economy, branches, scoring and convoy.");
    }

    private static void VerifyRelayDefenseBonus()
    {
        var battle = new Campaign(relay: true);
        var posts = battle.Live(1).Where(unit => unit.T.Key == "post").ToArray();
        Expect(posts.Length == 1, "Relay starts with a defense post at the enemy camp");
        var post = posts[0];
        var target = battle.Spawn("tank", 0, post.P.X, post.P.Y + ReferenceBalance.Range(post) * 2);
        var playerPost = battle.Spawn("post", 0, post.P.X + 50, post.P.Y + 300);
        var basin = new Campaign(basin: true);
        var basinPost = basin.Spawn("post", 1, basin.Home(1).X, basin.Home(1).Y);
        var weapon = ReferenceBalance.Weapon(post);
        float baseDamage = ReferenceBalance.Damage(post, target, weapon);
        Expect(battle.CombatRange(post) == ReferenceBalance.Range(post) * 3 &&
            battle.CombatDamage(post, target, weapon) == baseDamage * 11 &&
            battle.CombatRange(playerPost) == ReferenceBalance.Range(playerPost) &&
            basin.CombatRange(basinPost) == ReferenceBalance.Range(basinPost),
            "Only Relay enemy defense posts get triple range and elevenfold damage");
        foreach (var unit in battle.Units.Where(unit => unit.Side >= 0 && unit != post && unit != target && unit != battle.RelayStation))
            unit.Hp = 0;
        post.ScanIn = 0;
        float health = target.Hp;
        for (int i = 0; i < 25 && target.Hp == health; i++) battle.Tick((float)MatchTempo.Step);
        Expect(Campaign.TargetDistance(post, target) > ReferenceBalance.Range(post) &&
            Math.Abs(health - target.Hp - baseDamage * 11) < .01f, "The fixed post finds and hits targets beyond its normal range");
        GD.Print("PASS: Relay defense bonus / extended acquisition, range, damage and chapter scope.");
    }

    private void FinishOrderAnimation()
    {
        for (int frame = 0; frame < 60 && ReadingRoadOrder && roadOrderPhase != RoadOrderPhase.Ready; frame++)
            AdvanceRoadOrder(1f / 60);
        Expect(!ReadingRoadOrder || roadOrderPhase == RoadOrderPhase.Ready, "Road order animation reaches a readable or hidden state");
    }

    private void ReadRemainingOrders()
    {
        while (ReadingRoadOrder)
        {
            FinishOrderAnimation();
            AcknowledgeRoadOrder();
        }
    }

    private void BuildForVerification(string key, int x, int y)
    {
        var type = Campaign.Info(key);
        ProductionClick(type, false);
        WaitFor(() => world.Construction(type)?.Ready == true, type.Seconds * 2 + 8, "Prepare " + key);
        var site = SuggestedSite(type, RiverbendMap.PortPoint(x, y));
        Expect(!site.IsEmpty, "Find placement for " + key);
        ProductionClick(type, false);
        CancelMapMode();
        Expect(placing == null && world.Construction(type)?.Ready == true, "Cancel preview preserves the ready " + key);
        ProductionClick(type, false);
        MapClick(view.Screen(site), false, false, false);
        WaitFor(() => world.Live(0).Any(p => p.T == type), 8, "Place " + key);
    }

    private Point SuggestedSite(TypeInfo type, Point preferred)
    {
        for (int n = 0; n < 10; n++)
        for (int y = -n; y <= n; y++)
        for (int x = -n; x <= n; x++)
        {
            if (Math.Max(Math.Abs(x), Math.Abs(y)) != n) continue;
            var p = new Point(preferred.X + x * Campaign.Tile, preferred.Y + y * Campaign.Tile);
            if (world.CanPlace(type, p, null)) return Campaign.Middle(Campaign.Footprint(type, p));
        }
        return Point.Empty;
    }

    private async void RunInputVerification()
    {
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var viewport = GetViewport();
            viewport.NotifyMouseEntered();
            Click(archiveEntry.GetGlobalRect().GetCenter());
            Expect(archivePanel.IsVisibleInTree() && !startPanel.IsVisibleInTree(), "Campaign archive opens from the main menu");
            for (int i = 0; i < archiveCards.Length; i++)
            {
                Click(archiveCards[i].GetGlobalRect().GetCenter());
                var record = FactionArchive.Records[i];
                Expect(archiveIndex == i && archiveName.Text == record.Name &&
                    archiveMark.Texture != null && archiveMark.Texture == archiveMarks[i] &&
                    archiveAccent.Color == BattleArt.Faction(i) && archivePeople.Text == record.People &&
                    archiveRegion.Text == record.Region && archiveArticle.Text.Contains(record.Origins) &&
                    archiveArticle.Text.Contains(record.Operations) && archiveArticle.Text.Contains(record.Relations),
                    "Archive cards show each faction's role, people, history, work and relations");
                string article = archiveArticle.GetParsedText();
                Expect(!article.Contains("特色兵种") && !article.Contains(FactionVehicles.RocketType.Name) &&
                    !article.Contains(FactionVehicles.FlameType.Name), "The faction dossier contains no production catalogue");
                await SaveFrame("archive-" + record.Mark);
                Expect(archiveArticle.GetContentHeight() > 0 && archiveArticle.GetContentHeight() <= archiveArticle.Size.Y,
                    $"Default archive layout fits {record.Mark} ({archiveArticle.GetContentHeight()} / {archiveArticle.Size.Y})");
            }
            // Exercise the overflow fallback even when the edited dossiers fit at default size.
            int archiveSize = archiveArticle.GetThemeFontSize("normal_font_size");
            archiveArticle.AddThemeFontSizeOverride("normal_font_size", 36);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Click(archiveArticle.GetGlobalRect().GetCenter(), MouseButton.WheelDown);
            Expect(archiveArticle.GetVScrollBar().Value > 0, "Long archive can be read using the mouse wheel");
            viewport.PushInput(new InputEventKey { Keycode = Key.Left, Pressed = true }, true);
            Expect(archiveIndex == archiveCards.Length - 2, "Arrow key selects the adjacent archive card");
            Expect(archiveArticle.GetVScrollBar().Value == 0, "Switching faction returns the article to its beginning");
            archiveArticle.AddThemeFontSizeOverride("normal_font_size", archiveSize);
            viewport.PushInput(new InputEventKey { Keycode = Key.Enter, Pressed = true }, true);
            Expect(archivePanel.IsVisibleInTree() && !missionPanel.IsVisibleInTree(), "Enter does not open mission selection from the archive");
            viewport.PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = true }, true);
            Expect(startPanel.IsVisibleInTree(), "Escape returns from archive to main menu");
            await SaveFrame("main-menu-settings-entry");
            Click(settingsEntry.GetGlobalRect().GetCenter());
            Expect(settingsPanel.IsVisibleInTree() && !startPanel.IsVisibleInTree(), "Settings page opens from the main menu");
            await SaveFrame("main-menu-settings-page");
            Click(englishButton.GetGlobalRect().GetCenter());
            Expect(GameText.English && settingsEntry.Text == "Settings" && archiveEntry.Text == "Campaign Files",
                "English updates existing controls without reopening the menu");
            await SaveFrame("settings-english");
            Expect(GameText.Local("主战坦克已从车辆工厂 #4 出列。") == "Tank ready at War Factory #4." &&
                GameText.Local("缴获自 北线驻防军 · 原收报方 白石矿务警卫队") == "From Northern Garrison · Sent to Baishi Mine Guard" &&
                GameText.Local("油田每 15 游戏秒入账 300 军费。") == "Oil income: 300 every 15 game seconds." &&
                !GameText.HasChinese(GameText.Local("电力 +25       04:00\n雾脊高地          ×3")),
                "English queue, reordered amounts and battle clock");
            var original = chosenChapter;
            OpenFront(FrontPage.Missions);
            foreach (var chapter in CampaignChapter.Playable)
            {
                ChooseChapter(chapter);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                foreach (var field in new[] { briefStory, briefOrders, briefVictory })
                {
                    Expect(!GameText.HasChinese(field.Text), "Untranslated briefing in " + chapter.SaveId);
                    Expect(field.GetContentHeight() <= field.Size.Y + 1,
                        $"Clipped briefing in {chapter.SaveId}: {field.Text} {field.GetContentHeight()} / {field.Size.Y}");
                }
            }
            await SaveFrame("missions-english");
            if (OS.GetCmdlineUserArgs().Contains("--language-only"))
            {
                await CheckEnglishScreens();
                GD.Print("PASS: English UI and campaign");
                GetTree().Quit();
                return;
            }
            ChooseChapter(original);
            OpenSettings();
            Click(chineseButton.GetGlobalRect().GetCenter());
            Expect(!GameText.English && settingsEntry.Text == "设置" && briefTitle.Text == original.Brief.Title,
                "Restoring Chinese also updates hidden pages");
            Click(masterVolumeButtons[0].GetGlobalRect().GetCenter());
            Expect(masterVolume == 0 && AudioServer.IsBusMute(0), "Master mute");
            Click(masterVolumeButtons[6].GetGlobalRect().GetCenter());
            Expect(!AudioServer.IsBusMute(0) && Math.Abs(Mathf.DbToLinear(AudioServer.GetBusVolumeDb(0))-.6f)<.001f,
                "Master volume is applied to the final output");
            Click(defaultSpeedButtons[1].GetGlobalRect().GetCenter());
            Click(commandVolumeButtons[0].GetGlobalRect().GetCenter());
            Click(sceneVolumeButtons[1].GetGlobalRect().GetCenter());
            Click(musicVolumeButtons[4].GetGlobalRect().GetCenter());
            Expect(masterVolume == 60 && commandVolume == 0 && combatVolume == 75 && sceneVolume == 25 && musicVolume == 100,
                "Independent category levels under master volume");
            Click(edgeScrollOffButton.GetGlobalRect().GetCenter());
            Expect(defaultSpeed == 2 && !edgeScrollEnabled, "Main menu settings update default speed and edge scroll");
            OpenKeyboard();
            Expect(keyboardPanel.IsVisibleInTree() && !battlePause.IsVisibleInTree(), "Key bindings overlay opens from main menu settings");
            viewport.PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = true }, true);
            Expect(!keyboardPanel.IsVisibleInTree() && settingsPanel.IsVisibleInTree(), "Escape closes key bindings back to main menu settings");
            ResetDefaultSettings();
            if (DisplayServer.GetName() != "headless") GetWindow().Mode = Window.ModeEnum.Windowed;
            Expect(defaultSpeed == 1 && edgeScrollEnabled && commandVolume == 75 && combatVolume == 75 && sceneVolume == 75 &&
                musicVolume == 50 && masterVolume == 100 && !AudioServer.IsBusMute(0), "Reset restores default settings");
            viewport.PushInput(new InputEventKey { Keycode = Key.Enter, Pressed = true }, true);
            Expect(settingsPanel.IsVisibleInTree() && !missionPanel.IsVisibleInTree(), "Enter does not jump to mission selection from settings");
            viewport.PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = true }, true);
            Expect(startPanel.IsVisibleInTree(), "Escape returns from settings to main menu");
            Click(new Vector2(170, 586));
            Expect(rulesPanel.Visible && manualPages[0].Visible, "Field manual opens");
            Click(manualTabs[1].GetGlobalRect().GetCenter());
            Expect(manualPages[1].Visible && !manualPages[0].Visible, "Manual switches to unit roster");
            viewport.PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = true }, true);
            Click(new Vector2(200, 550));
            Expect(missionPanel.Visible, "Click starts mission selection");
            Click(new Vector2(1215, 650));
            Expect(started, "Click starts the opening");
            focused = false;
            Click(new Vector2(1390, 23));
            Expect(paused && scenePause.IsVisibleInTree(), "Cinematic opens its compact pause dialog");
            Click(new Vector2(618, 434));
            Expect(!paused, "Compact dialog resumes cinematic");
            WaitFor(() => sequence.CanTakeCommand, 180, "Wait for opening handoff");
            UpdateInterface();
            Click(takeCommand.GetGlobalRect().GetCenter());
            Expect(CanControl, "Click transfers control to the player");
            Expect(lessonFace.IsVisibleInTree() && lessonFace.Face == RadioFace.Xu, "Xu introduces the tutorial");
            await SaveFrame("01-harbor-instructor");

            var vehicle = world.HarborOperation.CommandVehicle;
            var water = view.Screen(RiverbendMap.PortPoint(12, 46));
            Click(water);
            Expect(selected.Single() == vehicle && vehicle.Path.Count == 0, "Water click preserves the selection");
            Click(view.Screen(vehicle.P));
            WaitFor(() => world.Lesson == 1, 14, "Click expands the command vehicle");
            UpdateInterface();

            var slot = tiles.Single(tile => tile.Type?.Key == "power");
            var powerPortrait = slot.Portrait.Texture;
            Expect(powerPortrait != null && powerPortrait.GetWidth() * 2 > powerPortrait.GetHeight(),
                "The power plant card shows one building frame, not the stacked atlas");
            Click(slot.Plate.GetGlobalRect().GetCenter());
            var power = Campaign.Info("power");
            WaitFor(() => world.Construction(power)?.Ready == true, power.Seconds + 8, "Click orders a power plant");
            UpdateInterface();
            Click(slot.Plate.GetGlobalRect().GetCenter());
            Expect(placing == power, "Second click previews the ready building");
            Click(new Vector2(490, 460), MouseButton.Right);
            Expect(placing == null && world.Construction(power)?.Ready == true, "Right click cancels placement");
            Click(slot.Plate.GetGlobalRect().GetCenter());
            Click(view.Screen(SuggestedSite(power, RiverbendMap.PortPoint(20, 38))));
            Expect(placing == null, "Successful placement exits preview");
            WaitFor(() => world.Live(0).Any(p => p.T == power), 8, "Click places the ready building");

            var infantry = world.Live(0).First(p => p.T.Foot);
            Click(view.Screen(infantry.P));
            Expect(selected.SingleOrDefault() == infantry, "Select an infantry member for the toolbar");
            Click(teamOne.GetGlobalRect().GetCenter());
            Expect(HasGroup(1), "Toolbar creates a team");
            Click(new Vector2(490, 460), MouseButton.Right);
            Click(teamOne.GetGlobalRect().GetCenter());
            Expect(selected.Single() == infantry, "Toolbar recalls a team");
            Click(routeCommand.GetGlobalRect().GetCenter());
            var pathOne = RiverbendMap.PortPoint(20.5f, 41.5f);
            var pathTwo = RiverbendMap.PortPoint(23.5f, 40.5f);
            Click(view.Screen(pathOne));
            Click(view.Screen(pathTwo));
            Expect(plannedRoutes.TryGetValue(infantry, out var waypoints) && waypoints.Count == 2, "Toolbar previews successive waypoints");
            Click(routeCommand.GetGlobalRect().GetCenter());
            Expect(!PlanningRoute && infantry.Waypoints.Count == 2, "Toolbar commits planned waypoints");
            Click(beaconCommand.GetGlobalRect().GetCenter());
            Click(view.Screen(pathOne));
            Expect(!beaconMode && view.Beacons.Count == 1, "Toolbar places a one-shot marker");
            viewport.PushInput(new InputEventKey { PhysicalKeycode = Key.Delete, Pressed = true }, true);
            Expect(view.Beacons.Count == 0, "Delete removes the selected marker");

            var dragAt = new Vector2(620, 350);
            var dragOffset = new Vector2(64, 34);
            var oldCamera = view.CameraPosition;
            ButtonAt(dragAt, MouseButton.Right, true);
            viewport.PushInput(new InputEventMouseMotion
            {
                Position = dragAt + dragOffset, GlobalPosition = dragAt + dragOffset, Relative = dragOffset,
                ButtonMask = MouseButtonMask.Right
            }, true);
            ButtonAt(dragAt + dragOffset, MouseButton.Right, false);
            Expect(Campaign.Dist(oldCamera, view.CameraPosition) > 1, "Right dragging moves the camera");
            var zoom = view.Zoom;
            Click(dragAt, MouseButton.WheelUp);
            Expect(view.Zoom > zoom, "Wheel zooms the playfield");
            Click(new Vector2(1350, 57));
            Expect(paused && showObjectives && battlePause.IsVisibleInTree(), "Objectives opens its mission dialog");
            viewport.PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = true }, true);
            Expect(!paused && CanControl, "Escape closes objectives and returns to the battlefield");
            Click(new Vector2(1420, 57));
            Expect(paused && !showObjectives && battlePause.IsVisibleInTree(), "Options opens the battle pause dialog");
            Click(rateButtons[3].GetGlobalRect().GetCenter());
            Expect(multiplier == 4 && paused, "Pause dialog changes game speed");
            Click(new Vector2(925, 633));
            Expect(paused && !queueOpen, "Pause dialog does not open the production overview");
            viewport.PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = true }, true);
            var queueOverview = queueSummary.GetChildren().OfType<Button>().Single(button => button.Text == "总览");
            Click(queueOverview.GetGlobalRect().GetCenter());
            Expect(!paused && queueOpen, "Battlefield sidebar opens the production overview");
            SetPaused(true);
            Click(new Vector2(500, 630));
            Expect(keyboardOpen && keyboardPanel.Visible, "Pause opens keyboard settings");
            Click(keyboardRows[0].GetGlobalRect().GetCenter());
            Press(Key.F9);
            Expect(capturingKey == Key.D && !chapterTestOpen, "F9 stays reserved while rebinding controls");
            viewport.PushInput(new InputEventKey { PhysicalKeycode = Key.J, Pressed = true }, true);
            Expect(draftBindings[Key.D] == Key.J, "Keyboard captures a new key");
            CloseKeyboard();
            Expect(BoundAction(Key.D) == Key.D, "Cancelling keeps the current binding");
            ReturnToMissions();
            Click(chapterButtons[1].GetGlobalRect().GetCenter());
            Expect(chosenChapter == CampaignChapter.Riverbend && briefTitle.Text == "河湾镇", "Second chapter has its own briefing");
            Click(new Vector2(180, 600));
            Expect(mapViewer.IsVisibleInTree() && expandedMap.Texture == briefMap.Texture, "Chosen map opens enlarged");
            Click(new Vector2(270, 690));
            Click(launchChapterButton.GetGlobalRect().GetCenter());
            Expect(SceneRunning && !messagePanel.Visible && !riverbendHandoff.Visible, "Riverbend begins without narration");
            WaitFor(() => sequence.CanTakeCommand, 65, "Second chapter completes opening");
            UpdateInterface();
            Click(riverbendHandoff.GetGlobalRect().GetCenter());
            Expect(CanControl && fieldRadio.Visible, "Second chapter hands off from its own button");
            var rover = selected.Single();
            var road = RiverbendMap.PortPoint(27, 34);
            RadarOrder(road, new InputEventMouseButton { ButtonIndex = MouseButton.Left });
            Expect(rover.Path.Count > 0 && Campaign.Dist(rover.Goal, road) < Campaign.Tile, "Radar left click orders a selected unit");
            Expect(view.DisplayedMoveTarget(rover) == road, "Move line points to the player's click");
            RadarOrder(RiverbendMap.PortPoint(61, 34), new InputEventMouseButton { ButtonIndex = MouseButton.Right });
            Expect(selected.Single() == rover && rover.Path.Count > 0, "Radar right click centers without changing orders");
            viewport.PushInput(new InputEventKey { Keycode = Key.Tab, PhysicalKeycode = Key.Tab, Pressed = true }, true);
            Expect(diplomacyOpen && factionLabels[2].Visible && factionLabels[2].Text.Contains("白石"), "Faction window lists both opponents");
            SetDiplomacy(false);
            var fighters = world.Live(0).Where(unit => world.Armed(unit)).Take(2).ToArray();
            var targetPoint = RiverbendMap.PortPoint(29, 33);
            var target = world.Spawn("power", 1, targetPoint.X, targetPoint.Y);
            world.RevealSceneGround(target.P, Campaign.Tile * 2);
            view.Center(target.P);
            selected.Clear();
            selected.AddRange(fighters);
            Click(view.Screen(target.P));
            Expect(fighters.All(unit => view.DisplayedAttackTarget(unit) == target.P) && view.MarkedTarget == target,
                "Clicking an enemy building gives every selected attacker a direct line and flashes the target");
            if (!string.IsNullOrEmpty(OS.GetEnvironment("GREYHAVEN_CAPTURE_DIR")))
            {
                view.Selection = fighters;
                await SaveFrame("attack-lines");
            }
            foreach (var unit in fighters) world.Halt(unit);
            Expect(fighters.All(unit => view.DisplayedAttackTarget(unit) == null), "Stopping units clears their attack lines");
            var bunkerSite = RiverbendMap.PortPoint(23, 46);
            var bunker = world.Spawn("bunker", 0, bunkerSite.X, bunkerSite.Y);
            var footSite = RiverbendMap.PortPoint(18, 46);
            var foot = world.Spawn("squad", 0, footSite.X, footSite.Y);
            world.RevealSceneGround(bunker.P, Campaign.Tile * 8);
            view.Center(bunker.P);
            selected.Clear();
            Click(view.Screen(foot.P, .19f));
            Expect(selected.SingleOrDefault() == foot, "A click on a small rifleman selects it");
            Click(view.Screen(bunker.P, .55f));
            Expect(foot.Entering == bunker, "Clicking the visible bunker assigns the rifleman's garrison order");
            var wall = Campaign.Info("wall");
            var yard = RiverbendMap.PortPoint(15, 37);
            world.Spawn("hq", 0, yard.X, yard.Y);
            var barracksSite = RiverbendMap.PortPoint(18, 38);
            world.Spawn("barracks", 0, barracksSite.X, barracksSite.Y);
            var wallSite = RiverbendMap.PortPoint(23.5f, 42.5f);
            world.RevealSceneGround(wallSite, Campaign.Tile * 8);
            view.Center(wallSite);
            Press(Key.W);
            UpdateInterface();
            var wallCard = tiles.Single(tile => tile.Type == wall);
            Expect(wallCard.Portrait.Texture != null, "The defense tab shows the wall with its faction-colored art");
            Click(wallCard.Plate.GetGlobalRect().GetCenter());
            WaitFor(() => world.Construction(wall)?.Ready == true, wall.Seconds * 2 + 8, "Prepare the wall from its card");
            UpdateInterface();
            Click(wallCard.Plate.GetGlobalRect().GetCenter());
            var site = SuggestedSite(wall, wallSite);
            Click(view.Screen(site));
            var placedWall = world.Live(0).Single(p => p.T.IsWall);
            Expect(placing == null && view.Pick(view.Screen(placedWall.P)) == placedWall, "A finished wall can be placed and hit-tested");
            selected.Clear();
            Click(view.Screen(placedWall.P));
            Expect(selected.Count == 0, "A wall is not selectable");
            VerifyEdgeScroll();
            LaunchChapter(CampaignChapter.Basin);
            WaitFor(() => sequence.CanTakeCommand, 110, "Basin opens for dossier input checks");
            TakeCommand();
            var oil = world.BasinOperation.OilDerrick;
            view.Center(oil.P);
            Click(view.Screen(oil.P));
            UpdateInterface();
            Expect(selected.SingleOrDefault() == oil && selectionText.Text.Contains("+120") &&
                view.Art.OilDerrick(0).GetSize().X > 0 &&
                view.Art.OilDerrick(0, .5f) != view.Art.OilDerrick(0),
                "The starting oil derrick is selectable, shows its income and has animated art");
            await VerifyRadioContacts();
            await CaptureBasinWeaponEffects();
            view.Center(oil.P);
            Press(Key.F9);
            Expect(chapterTestPanel.IsVisibleInTree() && paused, "F9 opens the local test panel during chapter three");
            Click(chapterTestReinforce.GetGlobalRect().GetCenter());
            Expect(CanControl && selected.Count == Campaign.TestReinforcementCount && selected.All(unit => unit.T.Key == "arty") &&
                selected.Select(unit => unit.P).Distinct().Count() == selected.Count, "The test panel places and selects sixteen self-propelled artillery units");
            Press(Key.Escape);
            Press(Key.F9);
            Expect(chapterTestPanel.IsVisibleInTree() && !battlePause.Visible, "F9 also works from battle pause");
            Click(chapterTestRivalry.GetGlobalRect().GetCenter());
            Expect(world.Remaining(1) == 0 && !ReadingRoadOrder && CanControl, "The rivalry button awards the first order to White Stone");
            Expect(basinDefeatFeed.Visible && basinDefeatLines.Text ==
                FactionText("白石矿务警卫队 击败了 北线驻防军"),
                "The left-side feed names the actual victor and loser in faction colors");
            Press(Key.F9);
            Click(chapterTestDefeat[1].GetGlobalRect().GetCenter());
            Expect(roadOrderOverlay.IsVisibleInTree() && !CanControl, "A visible dossier blocks battlefield input");
            Expect(roadOrderReference.Text.EndsWith("042") && roadOrderDirective.Text.StartsWith("换装站待发"),
                "The direct defeat button presents the order for White Stone's train at the terminus");
            FinishOrderAnimation();
            Expect(!fieldRadio.Visible && orderFace.IsVisibleInTree() && orderFace.Face == RadioFace.Xu &&
                roadOrderRadioText.GetContentHeight() <= roadOrderRadioText.Size.Y, "Xu's radio fits above the dossier");
            await SaveFrame("03-basin-order-radio");
            Press(Key.Enter);
            FinishOrderAnimation();
            Expect(ReadingRoadOrder && roadOrderReference.Text.EndsWith("041"), "Enter reveals the inherited North Line document");
            Click(roadOrderNext.GetGlobalRect().GetCenter());
            FinishOrderAnimation();
            Expect(CanControl && !roadOrderOverlay.Visible, "The last dossier button resumes the battle");
            await CaptureHeavySupport(position => Click(position));
            ReturnToMissions();
            Click(chapterButtons[3].GetGlobalRect().GetCenter());
            Expect(chosenChapter == CampaignChapter.Relay && briefMap.Texture != null && briefTitle.Text == "雾脊中继站",
                "The fourth mission is selectable and offers its terrain preview");
            Click(launchChapterButton.GetGlobalRect().GetCenter());
            WaitFor(() => ((RelaySequence)sequence).RadioSpeaker.Contains("中继站外岗"), 20, "The intro shows the station");
            CenterSequence();
            UpdateInterface();
            view.QueueRedraw();
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Expect(fieldRadio.IsVisibleInTree() && fieldFace.Face == RadioFace.Guard && world.RelayStation.Alive,
                "The station guard, not the officer he mentions, appears on the radio");
            await SaveFrame("04-relay-guard");
            WaitFor(() => sequence.CanTakeCommand, 42, "Relay scene reaches interactive handoff");
            UpdateInterface();
            Click(riverbendHandoff.GetGlobalRect().GetCenter());
            Expect(CanControl && relayObjective.IsVisibleInTree() &&
                relayObjective.GetChildren().OfType<Label>().Any(label => label.Text.Contains("攻击力 +1000%") && label.Text.Contains("射程 +200%")),
                "Relay shows the objective progress and defense bonus");
            SetDiplomacy(true);
            UpdateInterface();
            Expect(diplomacyNote.IsVisibleInTree() && diplomacyNote.Text.Contains("驻站守军一支敌军") && !basinObjective.IsVisibleInTree(),
                "Relay shows its single-faction diplomacy note without Basin's five-faction counter");
            SetDiplomacy(false);
            var relayBattle = world;
            var window = GetWindow();
            foreach (var mode in new[] { Window.ModeEnum.Windowed, Window.ModeEnum.Fullscreen })
            {
                window.Mode = mode;
                viewport.PushInput(new InputEventKey
                {
                    Keycode = Key.M, PhysicalKeycode = Key.M, CtrlPressed = true, Pressed = true
                }, true);
                Expect(window.Mode == Window.ModeEnum.Minimized && !focused, $"Ctrl+M minimizes from {mode}");
                float timeBeforeResume = world.Time;
                _Process(.2);
                Expect(ReferenceEquals(relayBattle, world) && world.Time == timeBeforeResume, "Minimizing preserves and suspends the battle");
                window.Mode = Window.ModeEnum.Windowed;
                RestoreGameFocus();
                Expect(window.Mode == mode && CanControl, $"Restore returns to the same playable battle in {mode}");
            }
            await VerifyShimenUi();
            await VerifyHighlandUi();
            VerifySceneSkipping();
            ReturnToMissions();
            for (int i = 0; i < CampaignChapter.Playable.Length; i++)
            {
                var chapter = CampaignChapter.Playable[i];
                Click(chapterButtons[i].GetGlobalRect().GetCenter());
                Expect(endingPreviewButton.IsVisibleInTree() && relayRoutePreviewButton.Visible == (chapter == CampaignChapter.Relay),
                    "The mission selector offers the right previews");
                if (chapter == CampaignChapter.Relay)
                {
                    await SaveFrame("test-selector");
                    Click(relayRoutePreviewButton.GetGlobalRect().GetCenter());
                    Expect(chapterPreview == ChapterPreview.RelayRoad && ((RelaySequence)sequence).ShowingRoad,
                        "Original road preview still jumps directly to the transition");
                    WaitFor(() => Finished, 65, "Road preview finishes");
                    UpdateInterface();
                    Expect(resultTitle.GetRect().End.X < resultMission.Position.X, "Road preview title clears the location");
                    Click(takeCommand.GetGlobalRect().GetCenter());
                }
                Click(endingPreviewButton.GetGlobalRect().GetCenter());
                Expect(sequence.Departing && world.Won && chapterPreview == ChapterPreview.Ending, "Clicked preview " + chapter.SaveId);
                Press(Key.Escape);
                Click(sceneReturn.GetGlobalRect().GetCenter());
                Expect(!started && chosenChapter == chapter, "Leaving a preview goes back to the same chapter");
                Click(launchChapterButton.GetGlobalRect().GetCenter());
                Press(Key.Escape);
                Expect(scenePause.IsVisibleInTree() && !chapterTestOpen && !HasTestButton(scenePause),
                    "No test entry on opening pause " + chapter.SaveId);
                if (i == 0) await SaveFrame("test-opening-pause");
                Press(Key.Escape);
                Press(Key.F9);
                Expect(chapterTestPanel.IsVisibleInTree() && !scenePause.Visible && chapterTestSkip.Visible, "Opening test panel");
                Press(Key.F9);
                Expect(sequence.Opening && !paused && !chapterTestOpen, "F9 resumes the opening " + chapter.SaveId);
                Press(Key.F9);
                if (i == 0) await SaveFrame("test-opening");
                Click(chapterTestSkip.GetGlobalRect().GetCenter());
                Expect(CanControl && !chapterTestOpen && !sequence.Opening, "Opening can hand off early " + chapter.SaveId);
                Press(Key.Escape);
                Expect(battlePause.IsVisibleInTree() && !chapterTestOpen && !HasTestButton(battlePause),
                    "No test entry on battle pause " + chapter.SaveId);
                if (i == 0) await SaveFrame("test-battle-pause");
                Press(Key.Escape);
                Press(Key.F9);
                Expect(paused && chapterTestPanel.IsVisibleInTree() && !chapterTestSkip.Visible, "Battle F9 " + chapter.SaveId);
                Press(Key.Escape);
                Expect(CanControl && !chapterTestOpen && !paused, "Esc resumes battle " + chapter.SaveId);
                Press(Key.F9);
                await SaveFrame("test-" + chapter.SaveId);
                if (world.ShimenMission)
                    Expect(!chapterTestDefeat[2].Visible && !world.DefeatTestFaction(3, 0), "No playtest defeat for allies");
                if (world.HighlandMission)
                {
                    for (int j = 0; j < relayTestSteps.Length; j++)
                    {
                        Click(relayTestSteps[j].GetGlobalRect().GetCenter());
                        Expect(CanControl && world.Highland.Seconds >= HighlandSteps[j] &&
                            (j is 1 or 4 || !string.IsNullOrEmpty(sequence.FieldRadio)),
                            "Highland test menu reaches landmark " + j);
                        Press(Key.F9);
                    }
                }
                if (world.RelayMission)
                {
                    for (int j = 0; j < 4; j++)
                    {
                        Click(relayTestSteps[j].GetGlobalRect().GetCenter());
                        Expect(CanControl && world.RelayStation.Side == 0 && world.RelayProgress >= j * Campaign.RelayDuration / 4 &&
                            world.RelaySupportResolved == (j >= 2) && !string.IsNullOrEmpty(sequence.FieldRadio), "Relay test step " + j);
                        if (j == 2) Expect(world.RelaySupportGranted, "Halfway test triggers actual support");
                        if (j == 3) Expect(sequence.FieldRadio == world.RelayRestorationNotice, "Three-quarter radio takes over");
                        Press(Key.F9);
                    }
                }
                Click(chapterTestFinish.GetGlobalRect().GetCenter());
                Expect(world.Won && sequence.Departing && !ReadingRoadOrder && !paused, "Instant finish " + chapter.SaveId);
                float endingLimit = world.HighlandMission
                    ? (HighlandSequence.ClosingEnd + 1) * MatchTempo.DefaultRate : 220;
                WaitFor(() => Finished, endingLimit, "Played ending " + chapter.SaveId);
                CenterSequence();
                UpdateInterface();
                await SaveFrame("test-ending-" + chapter.SaveId);
                Expect(resultTitle.GetRect().End.X < resultMission.Position.X, "Preview title clears the location");
                if (chapter.Next != null)
                {
                    Click(nextChapter.GetGlobalRect().GetCenter());
                    Expect(activeChapter == chapter.Next && sequence.Opening && chapterPreview == ChapterPreview.None,
                        "Next chapter starts normally after a preview");
                    ReturnToMissions();
                }
                else
                {
                    Click(takeCommand.GetGlobalRect().GetCenter());
                    Expect(!started && chosenChapter == chapter, "Last preview returns to mission list");
                }
            }
            GD.Print("PASS: all six mission previews, opening shortcuts, pause menus, F9 menus, ally filtering, restoration steps and endings.");
            GD.Print("PASS: viewport input / chapters, briefing, map, handoff, building, camera, pause, controls settings and diplomacy.");
            GetTree().Quit();

            static bool HasTestButton(Control menu) => menu.GetChildren().OfType<Button>().Any(button =>
                button.Text.Contains("关卡测试") || button.Text.Contains("Mission test") || button.Text.Contains("F9"));

            void Press(Key key) => viewport.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true }, true);

            void Click(Vector2 at, MouseButton button = MouseButton.Left)
            {
                viewport.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
                ButtonAt(at, button, true);
                ButtonAt(at, button, false);
            }

            void ButtonAt(Vector2 at, MouseButton button, bool down) =>
                viewport.PushInput(new InputEventMouseButton
                {
                    Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = down, Factor = 1
                }, true);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private void VerifyEdgeScroll()
    {
        LaunchChapter(CampaignChapter.Basin);
        WaitFor(() => sequence.CanTakeCommand, 110, "Basin opens for edge scrolling");
        TakeCommand();
        view.Center(new Point(3200, 2600));
        var bounds = GetViewport().GetVisibleRect();
        var before = view.CameraPosition;
        var center = bounds.GetCenter();
        PanAtEdge(center, bounds, .16f);
        PanAtEdge(new Vector2(view.Area.End.X + 64, center.Y), bounds, .16f);
        Expect(view.CameraPosition == before, "Inside the sidebar the camera remains still");
        PanAtEdge(new Vector2(view.Area.End.X - 5, center.Y), bounds, .16f);
        Expect(view.CameraPosition.X > before.X && view.CameraPosition.Y < before.Y, "The battlefield's right edge scrolls past the sidebar");
        before = view.CameraPosition;
        PanAtEdge(new Vector2(bounds.End.X + 25, center.Y), bounds, .16f);
        Expect(view.CameraPosition.X > before.X && view.CameraPosition.Y < before.Y, "Moving beyond the right window edge still scrolls");
        before = view.CameraPosition;
        PanAtEdge(new Vector2(center.X, bounds.Position.Y - 10), bounds, .16f);
        Expect(view.CameraPosition.X < before.X && view.CameraPosition.Y < before.Y, "Moving beyond the top window edge still scrolls");
        before = view.CameraPosition;
        PanAtEdge(center, bounds, .16f);
        Expect(view.CameraPosition == before, "Returning to the middle immediately stops scrolling");
    }

    private async void RunMemoryVerification()
    {
        try
        {
            focused = false;
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            for (int run = 1; run <= 3; run++)
            {
                LaunchChapter(CampaignChapter.Basin);
                WaitFor(() => sequence.CanTakeCommand, 110, "Basin opens for memory checks");
                TakeCommand();
                long cachePeak = 0, workingPeak = 0;
                const int stepsPerDraw = 15;
                for (int frame = 0; frame < 320; frame++)
                {
                    // Visit each faction in turn so both animated buildings and its units are drawn.
                    if (frame % 8 == 0)
                    {
                        var scene = world.Home(frame / 8 % world.FactionCount);
                        world.RevealSceneGround(scene, Campaign.Tile * 14);
                        view.Center(scene);
                    }
                    for (int tick = 0; tick < stepsPerDraw; tick++)
                        Simulate((float)MatchTempo.Step);
                    view.QueueRedraw();
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    cachePeak = Math.Max(cachePeak, view.Art.CachedFrameBytes);
                    process.Refresh();
                    workingPeak = Math.Max(workingPeak, process.WorkingSet64);
                }
                Expect(cachePeak > 0 && cachePeak <= BattleArt.FrameBudget * 3 / 2,
                    "Repeated battlefield draws keep the frame cache within its budget plus the active view");
                float time = world.Time;
                ReturnToMissions();
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                process.Refresh();
                Expect(!view.Visible && view.Art.CachedFrameBytes == 0, "Returning to missions releases battlefield frames");
                GD.Print($"Basin memory run {run}: {time:F0}s simulated, frame cache peak {cachePeak / 1048576.0:F1} MiB, " +
                    $"working set peak {workingPeak / 1048576.0:F1} MiB, {process.WorkingSet64 / 1048576.0:F1} MiB after returning.");
            }
            GD.Print("PASS: battlefield texture budget and release across three Basin restarts.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async void CapturePreview()
    {
        try
        {
            GetWindow().Size = new Vector2I(1472, 819);
            focused = false;
            await SaveFrame("00-menu");
            OpenArchive();
            SelectArchive(0);
            await SaveFrame("00-campaign-archive");
            CloseArchive();
            OpenFront(FrontPage.Missions);
            await SaveFrame("00-briefing");
            ResetChapter(true);
            await CaptureAt(() => world.HarborOperation.Scene == HarborScene.QuayWork && world.HarborOperation.Elapsed >= 3.55f, "01-quay");
            SetPaused(true);
            await SaveFrame("06-scene-pause");
            SetPaused(false);
            await CaptureAt(() => world.HarborOperation.Scene == HarborScene.Checkpoint && world.HarborOperation.Elapsed >= 5.05f, "02-checkpoint");
            await CaptureAt(() => world.HarborOperation.Scene == HarborScene.LowerRamp && world.HarborOperation.Elapsed >= 1.30f, "03-landing");
            WaitFor(() => sequence.CanTakeCommand, 60, "Capture handoff");
            TakeCommand();
            await SaveFrame("04-handoff");
            Deploy(world.HarborOperation.CommandVehicle);
            WaitFor(() => world.Lesson == 1, 14, "Deploy for capture");
            BuildForVerification("power", 20, 38);
            BuildForVerification("refinery", 29, 37);
            WaitFor(() => world.OreReceipts[0] >= Campaign.LoadValue, 175, "Capture first real delivery");
            view.Center(world.Home(0));
            UpdateInterface();
            await SaveFrame("05-first-ore");
            SetPaused(true);
            await SaveFrame("07-battle-pause");
            SetPaused(false);
            showObjectives = true;
            SetPaused(true);
            await SaveFrame("08-objectives");
            ReturnToMissions();
            ChooseChapter(CampaignChapter.Riverbend);
            await SaveFrame("09-riverbend-briefing");
            LaunchChapter(CampaignChapter.Riverbend);
            var river = world.RiverbendOperation;
            await CaptureAt(() => river.Elapsed >= 9.4f, "10-riverbend-front");
            WaitFor(() => sequence.CanTakeCommand, 65, "Capture Riverbend handoff");
            TakeCommand();
            await SaveFrame("11-riverbend-handoff");
            var hidden = RiverbendMap.PortPoint(74, 55);
            Expect(!world.Explored(0, hidden), "East camp remains outside explored vision");
            foreach (float delta in new[] { 0f, 3f, 17f, 41f, 73f })
            {
                view.Center(new Point(hidden.X + delta, hidden.Y - delta));
                await VerifyFogPixel(hidden);
            }
            view.Center(world.Home(0));
            SetPaused(false);
            selected.Clear();
            selected.AddRange(world.Live(0).Where(p => !p.T.Building).Take(4));
            view.Selection = selected.ToArray();
            var clickedRoad = RiverbendMap.PortPoint(36, 33);
            MapClick(view.Screen(clickedRoad), false, false, false);
            await SaveFrame("14-riverbend-orders");
            Deploy(world.RiverbendOperation.CommandVehicle);
            WaitFor(() => world.RiverbendOperation.CommandVehicle.T.Key == "hq" && world.RiverbendOperation.CommandVehicle.Deployed, 14, "Deploy for repair preview");
            var hq = world.RiverbendOperation.CommandVehicle;
            hq.Hp *= .42f;
            world.ToggleRepair(hq);
            hq.RepairAt = world.VisualTime - .06f;
            selected.Clear();
            selected.Add(hq);
            view.Selection = selected.ToArray();
            await SaveFrame("15-riverbend-repair");
            SetDiplomacy(true);
            await SaveFrame("12-riverbend-factions");
            SetDiplomacy(false);
            SetPaused(true);
            OpenKeyboard();
            await SaveFrame("13-keyboard");
            ReturnToMissions();
            ChooseChapter(CampaignChapter.Basin);
            await SaveFrame("16-basin-briefing");
            OpenMapViewer();
            await SaveFrame("19-basin-full-map");
            CloseMapViewer();
            LaunchChapter(CampaignChapter.Basin);
            await CaptureAt(() => ((BasinSequence)sequence).Elapsed >= 1.2f, "16b-basin-arrival");
            await CaptureAt(() => world.BasinOperation.ConvoyParked && world.BasinOperation.Freight.Loads == 1, "16c-basin-loading");
            for (int side = 1; side < world.FactionCount; side++)
                await CaptureAt(() => ((BasinSequence)sequence).ReconSide == side &&
                    ((BasinSequence)sequence).OpeningShade == 0, $"17-basin-checkpoint-{side}");
            WaitFor(() => sequence.CanTakeCommand, 50, "Basin handoff for preview");
            TakeCommand();
            await SaveFrame("18-basin-handoff");
            var tankSite = RiverbendMap.PortPoint(19, 118);
            var ifvSite = RiverbendMap.PortPoint(23, 117);
            world.Spawn("tank", 0, tankSite.X, tankSite.Y);
            world.Spawn("ifv", 0, ifvSite.X, ifvSite.Y);
            var comparisonCenter = HarborOperation.Glide(tankSite, world.BasinOperation.Freight.Wagon(0).Position, .5f);
            view.Center(comparisonCenter);
            await SaveFrame("18b-basin-model-comparison");
            foreach (var enemy in world.Units.Where(unit => unit.Side > 0)) enemy.Hp = 0;
            Simulate((float)MatchTempo.Step);
            UpdateInterface();
            FinishOrderAnimation();
            await SaveFrame("20-basin-road-order");
            AcknowledgeRoadOrder();
            AdvanceRoadOrder(.10f);
            await SaveFrame("20b-basin-road-order-turn");
            ReadRemainingOrders();
            await CaptureAt(() => sequence.Departing && ((BasinSequence)sequence).Elapsed >= 4.0f, "22-basin-departure");
            await CaptureAt(() => sequence.Departing && ((BasinSequence)sequence).Elapsed >= 9.0f, "21-basin-closing-radio");
            await CaptureAt(() => Finished, "23-basin-result-train");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private Point HeavyStrikePoint(int side)
    {
        var candidates = world.Live(side).ToArray();
        var hq = candidates.First(unit => unit.T.Key == "hq");
        var factory = candidates.First(unit => unit.T.Key == "factory");
        return new Point((hq.P.X + factory.P.X) * .5f, (hq.P.Y + factory.P.Y) * .5f);
    }

    private async System.Threading.Tasks.Task CaptureHeavySupport(Action<Vector2> click)
    {
        var support = world.HeavySupport;
        float battleAt = world.Time;
        WaitFor(() => support.Driving && support.Seconds > 2.65f, 8, "The truck comes in from Riverbend after the documents");
        CenterSequence();
        UpdateInterface();
        Expect(!fieldRadio.Visible && string.IsNullOrEmpty(sequence.Caption),
            "The launcher entrance plays without an added subtitle");
        await SaveFrame("heavy-support-arrival");
        WaitFor(() => support.Stage == BasinHeavySupport.Phase.Arriving && support.Deployment > .91f, 10,
            "The launcher stops and raises the launch rack");
        CenterSequence();
        UpdateInterface();
        await SaveFrame("heavy-support-deployed");
        WaitFor(() => support.Stage == BasinHeavySupport.Phase.Ready, 5, "The single strike is ready");
        UpdateInterface();
        Expect(CanControl && world.Time == battleAt && basinStrikeButton.Visible && !basinStrikeButton.Disabled &&
            fieldRadio.Visible && fieldRadioText.Text.Contains("常规导弹"),
            "The short cutscene preserves the battle, exposes the one-shot control and plays Xu's single arrival line");
        click(basinStrikeButton.GetGlobalRect().GetCenter());
        Expect(choosingStrike, "The support button enters target selection");
        ConfirmBasinStrike(view.Screen(world.Home(0)));
        Expect(choosingStrike && support.Stage == BasinHeavySupport.Phase.Ready, "Invalid targets do not spend the strike");

        var target = HeavyStrikePoint(3);
        var hq = world.Live(3).First(unit => unit.T.Key == "hq");
        var factory = world.Live(3).First(unit => unit.T.Key == "factory");
        view.Center(target, 1.37f);
        click(view.Screen(target));
        Expect(support.Stage == BasinHeavySupport.Phase.Ignition && !choosingStrike, "Battlefield click commits the strike");
        WaitFor(() => support.Seconds > 1.69f, 6, "The missile lifts off from the model muzzle");
        CenterSequence();
        UpdateInterface();
        Expect(!fieldRadio.Visible && string.IsNullOrEmpty(sequence.Caption),
            "The launch shot plays without an added subtitle");
        await SaveFrame("heavy-support-liftoff");
        WaitFor(() => support.Stage == BasinHeavySupport.Phase.InFlight, 6, "The camera returns to the confirmed target");
        WaitFor(() => support.Stage == BasinHeavySupport.Phase.Spent && support.Seconds > .08f, 12, "The strike detonates");
        UpdateInterface();
        await SaveFrame("heavy-support-impact-flash");
        WaitFor(() => support.Stage == BasinHeavySupport.Phase.Spent && support.Seconds > .38f, 12, "The strike expands across the camp");
        UpdateInterface();
        await SaveFrame("heavy-support-impact");
        WaitFor(() => support.Stage == BasinHeavySupport.Phase.Spent && support.Seconds > .95f, 12, "The blast column rises");
        UpdateInterface();
        await SaveFrame("heavy-support-impact-plume");
        WaitFor(() => support.Stage == BasinHeavySupport.Phase.Spent && support.Seconds > 1.72f, 12, "The charred crater remains");
        UpdateInterface();
        await SaveFrame("heavy-support-impact-crater");
        Expect(!hq.Alive && !factory.Alive && support.HitFactions == 1 << 3 &&
            basinStrikeButton.Disabled && !support.TryFire(target, view.Zoom),
            "The strike destroys the camp's core, records the actual target team and consumes the charge");
    }

    private async System.Threading.Tasks.Task CaptureBasinWeaponEffects()
    {
        var rocket = world.Live(1).Single(world.BasinOperation.IsCheckpointVehicle);
        var point = new System.Drawing.PointF(rocket.P.X - 7 * Campaign.Tile, rocket.P.Y);
        var decoy = world.Spawn("tank", 0, point.X, point.Y);
        WaitFor(() => rocket.BurstRemaining == 4 && rocket.BurstAt > 0, 6, "Basin checkpoint rocket warning");
        view.Center(HarborOperation.Glide(rocket.P, rocket.BurstPoint, .55f), 2.2f);
        view.Hovered = rocket;
        await SaveFrame("basin-rocket-warning");
        view.Center(view.CameraPosition, BattlefieldView.DefaultZoom);
        await SaveFrame("basin-rocket-default");

        var flame = world.Live(4).Single(world.BasinOperation.IsCheckpointVehicle);
        point = new System.Drawing.PointF(flame.P.X + 3 * Campaign.Tile, flame.P.Y);
        var bunker = world.Spawn("bunker", 0, point.X, point.Y);
        var rifle = world.Spawn("squad", 0, bunker.P.X, bunker.P.Y);
        rifle.Carrier = bunker;
        WaitFor(() => rifle.Hp < rifle.T.Hp, 8, "Basin checkpoint flame affects a live garrison");
        view.Center(HarborOperation.Glide(flame.P, bunker.P, .55f), 2.6f);
        view.Hovered = flame;
        await SaveFrame("basin-flame-garrison");
        view.Center(view.CameraPosition, BattlefieldView.DefaultZoom);
        await SaveFrame("basin-flame-default");
        view.Hovered = null;
        decoy.Hp = bunker.Hp = rifle.Hp = 0;
    }

    private async System.Threading.Tasks.Task VerifyRadioContacts()
    {
        // Draw the five original exchanges without the initial briefing refreshing
        // over the test panel between the viewport update and FramePostDraw.
        var savedHud = nextHud;
        nextHud = double.PositiveInfinity;
        RadioFace[] speakers = [RadioFace.Lu, RadioFace.Gu, RadioFace.Liang, RadioFace.Fang, RadioFace.Wei];
        for (int side = 1; side <= speakers.Length; side++)
        {
            var line = BasinOperation.ContactReport(side);
            var tip = FactionVehicles.TacticalTip(world.FactionOf(side));
            if (tip != null) line += "\n侦察组：" + tip;
            int height = ShowFieldRadio(line, false);
            basinObjective.Position = new Vector2(16, height + 26);
            Expect(fieldFace.Face == RadioFace.Xu && replyFace.IsVisibleInTree() &&
                replyFace.Face == speakers[side - 1] && scoutRadio.Visible == (tip != null) &&
                replyText.GetContentHeight() <= replyText.Size.Y && replyText.GetRect().End.Y < height,
                "Basin radio keeps both speakers and any scout report distinct");
            if (side == 1) await SaveFrame("03-basin-contact");
            if (side == 5)
            {
                for (int frame = 0; frame < 18; frame++)
                {
                    replyFace.Advance(.08f);
                    Expect(!replyFace.MouthOpen, "Wei's ellipsis stays silent");
                }
                await SaveFrame("03-basin-silence");
            }
        }
        nextHud = savedHud;
        UpdateInterface();
        Expect(!replyFace.Visible && !scoutRadio.Visible, "Returning to single-speaker radio clears both extra rows");
    }

    private void VerifyPortraitTiming()
    {
        // Sample the actual Shimen opening in short steps, with HUD refreshes and a pause.
        string line = sequence.Caption;
        float seconds = sequence.CaptionSecondsLeft;
        Expect(CountGestures(RadioFace.Liang, line, seconds, pause: true) == 3,
            "Liang speaks three sentences with one mouth gesture each, including after resume");
        Expect(CountGestures(RadioFace.Xu, BasinOperation.ReconRadio(1), 3.65f) == 1,
            "A single sentence with a colon and comma only moves once");
        Expect(CountGestures(RadioFace.Lu, BasinOperation.ContactReport(1).Split('\n')[1], 4) == 2,
            "Speaker prefix and dispatch number do not start new gestures");
        Expect(CountGestures(RadioFace.Xu, BasinOperation.HandoffRadio, 12) == 2,
            "A newline after punctuation adds no gesture, and the idle portrait never loops");
        Expect(CountGestures(RadioFace.Wei, "魏廷：……", 3) == 0 &&
            CountGestures(RadioFace.Receiver, line, 3) == 0, "Silence and radio equipment never move a mouth");
        fieldFace.Present(RadioFace.Liang, line, seconds: seconds);
        fieldFace.Advance(.3f);
        Expect(fieldFace.MouthOpen, "A new speaking turn begins");
        fieldFace.Present(RadioFace.Liang, line, false);
        Expect(!fieldFace.MouthOpen, "A listener closes their mouth immediately");
        UpdateInterface();
        GD.Print("PASS: sentence-level radio timing, punctuation, speaker changes, pauses and silence.");

        int CountGestures(RadioFace face, string words, float duration, bool pause = false)
        {
            fieldFace.ResetLine();
            int count = 0;
            bool open = false;
            float lastStart = -1;
            for (int frame = 0; frame < duration * 50; frame++)
            {
                float t = frame * .02f;
                if (frame % 5 == 0) fieldFace.Present(face, words, seconds: duration - t);
                if (pause && frame == 42)
                {
                    SetPaused(true);
                    AdvanceRadio(1);
                    SetPaused(false);
                }
                fieldFace.Advance(.02f);
                if (!open && fieldFace.MouthOpen)
                {
                    Expect(t - lastStart >= .75f, "Adjacent gestures have a visible pause");
                    count++;
                    lastStart = t;
                }
                open = fieldFace.MouthOpen;
            }
            Expect(!open, "The portrait rests before the line ends");
            return count;
        }
    }

    private async System.Threading.Tasks.Task VerifyShimenUi()
    {
        GetWindow().Mode = Window.ModeEnum.Windowed;
        RestoreGameFocus();
        ReturnToMissions();
        ChooseChapter(CampaignChapter.Shimen);
        UpdateInterface();
        Expect(chapterButtons.Length == 6 && chapterButtons[^1].GetGlobalRect().End.Y < chosenLocation.GetGlobalRect().Position.Y &&
            briefTitle.Text == "石门货场" && briefMap.Texture != null, "The fifth chapter fits in the mission selector");
        await SaveFrame("05-shimen-01-select");
        OpenMapViewer();
        UpdateInterface();
        Expect(expandedMap.IsVisibleInTree() && expandedMap.Texture == briefMap.Texture,
            "Shimen opens the same clean terrain map view");
        await SaveFrame("05-shimen-02-map");
        CloseMapViewer();
        LaunchChapter(CampaignChapter.Shimen);
        await CaptureAt(() => ((ShimenSequence)sequence).Elapsed >= .4f, "05-shimen-03-arrival");
        Expect(fieldFace.Face == RadioFace.Liang && fieldFace.GetRect().End.X < fieldRadioText.Position.X &&
            fieldRadioText.GetContentHeight() <= fieldRadioText.Size.Y, "Liang's portrait precedes his caption");
        VerifyPortraitTiming();
        await CaptureAt(() => ((ShimenSequence)sequence).Elapsed >= 5.8f, "05-shimen-13-west");
        await CaptureAt(() => ((ShimenSequence)sequence).Elapsed >= 8.8f, "05-shimen-14-bridge");
        Expect(fieldFace.Face == RadioFace.Xu, "Xu speaks while addressing both opponents");
        await CaptureAt(() => ((ShimenSequence)sequence).Elapsed >= 13f, "05-shimen-04-north");
        Expect(fieldFace.Face == RadioFace.Lu, "Lu answers on the northern bank");
        await CaptureAt(() => ((ShimenSequence)sequence).Elapsed >= 21.9f, "05-shimen-05-east");
        Expect(fieldFace.Face == RadioFace.Gu, "Gu answers from White Stone");
        await CaptureAt(() => ((ShimenSequence)sequence).Elapsed >= 24.5f, "05-shimen-12-overview");
        WaitFor(() => sequence.CanTakeCommand, 45, "Shimen interactive handoff");
        TakeCommand();
        Simulate((float)MatchTempo.Step);
        UpdateInterface();
        Expect(CanControl && shimenObjective.IsVisibleInTree() && shimenEnemies.Text.Contains("2 / 2"),
            "The battlefield shows the allied defense objective");
        Expect(radar.IsVisibleInTree() && !radarOffline.Visible && !world.SatelliteOnline(0) &&
            fieldFace.Face == RadioFace.Xu && fieldRadio.GetRect().End.Y < shimenObjective.Position.Y,
            "Shimen has live radar at handoff and the objective clears the portrait");
        view.Center(world.Home(2), 1.28f);
        var headquarters = world.Live(2).First(u => u.T.Key == "hq");
        Expect(view.Pick(view.Screen(headquarters.P)) == headquarters && world.Live(2).All(world.Visible),
            "The player can inspect the distant camp without a scout or satellite");
        await SaveFrame("05-shimen-18-sight");
        view.Center(world.River.ShimenWorld(310, -7), 1.06f);
        await SaveFrame("05-shimen-06-battle");
        var hall = world.Units.Single(u => u.Alive && u.T.Civilian);
        var owner = hall.Side;
        try
        {
            view.Center(hall.P, BattlefieldView.DefaultZoom);
            await SaveFrame("05-shimen-16-neutral");
            hall.Side = 0;
            await SaveFrame("05-shimen-17-claimed");
        }
        finally
        {
            hall.Side = owner;
            view.Center(world.River.ShimenWorld(310, -7), 1.06f);
        }
        SetDiplomacy(true);
        UpdateInterface();
        Expect(diplomacyNote.IsVisibleInTree() && factionStates[0].Text == "我方" &&
            factionStates[1].Text == "敌方联军" && factionStates[2].Text == "敌方联军" &&
            factionStates[3].Text == "盟友", "Tab identifies all four members of the two teams");
        await SaveFrame("05-shimen-07-alliance");
        SetDiplomacy(false);
        SetPaused(true);
        UpdateInterface();
        await SaveFrame("05-shimen-10-briefing");
        SetPaused(false);
        var scout = world.Live(0).Single(unit => unit.T.Key == "ifv");
        world.Move(scout, world.River.ShimenWorld(301, -25), true);
        WaitFor(() => world.Shots.Any(shot => world.AreHostile(0, shot.Side) && world.Explored(0, shot.B)),
            210, "The opening deployment develops into a visible fight");
        var battleShot = world.Shots.Last(shot => world.AreHostile(0, shot.Side) && world.Explored(0, shot.B));
        view.Center(battleShot.B, 1.15f);
        UpdateInterface();
        await SaveFrame("05-shimen-11-firefight");
        foreach (var unit in world.Units.Where(unit => world.AreHostile(0, unit.Side))) unit.Hp = 0;
        await CaptureAt(() => sequence.Departing && ((ShimenSequence)sequence).Elapsed > 1.8f, "05-shimen-16-loading");
        await CaptureAt(() => ((ShimenSequence)sequence).Elapsed > 5.8f, "05-shimen-17-gate");
        await CaptureAt(() => sequence.Departing && ((ShimenSequence)sequence).Elapsed > 9, "05-shimen-08-convoy");
        await CaptureAt(() => ((ShimenSequence)sequence).Elapsed >= 16, "05-shimen-15-pass");
        await CaptureAt(() => ((ShimenSequence)sequence).Elapsed >= 21.6f, "05-shimen-18-tail");
        await CaptureAt(() => sequence.Complete, "05-shimen-09-result");
    }

    private async System.Threading.Tasks.Task CaptureAt(Func<bool> condition, string name)
    {
        WaitFor(condition, 150, "Capture " + name);
        CenterSequence();
        UpdateInterface();
        await SaveFrame(name);
    }

    private async System.Threading.Tasks.Task VerifyFogPixel(Point point)
    {
        view.QueueRedraw();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var frame = GetViewport().GetTexture().GetImage();
        var pixel = view.Screen(point) / GetViewport().GetVisibleRect().Size * new Vector2(frame.GetWidth(), frame.GetHeight());
        var color = frame.GetPixel((int)pixel.X, (int)pixel.Y);
        Expect(color.R < .11f && color.G < .17f && color.B < .17f, "Unexplored terrain stays dark during camera motion");
    }

    private async System.Threading.Tasks.Task SaveFrame(string name)
    {
        view.QueueRedraw();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        var folder = OS.GetEnvironment("GREYHAVEN_CAPTURE_DIR");
        if (string.IsNullOrEmpty(folder)) folder = ProjectSettings.GlobalizePath("user://");
        System.IO.Directory.CreateDirectory(folder);
        var result = image.SavePng(System.IO.Path.Combine(folder, name + ".png"));
        Expect(result == Error.Ok, "Write preview " + name + ": " + result);
    }
}
