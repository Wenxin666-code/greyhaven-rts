using Godot;
using Greyhaven;
using System;
using System.Collections.Generic;
using Point = System.Drawing.PointF;
using HeavyPhase = Greyhaven.BasinHeavySupport.Phase;

// Visual cues sample the campaign once per rendered frame. The simulation,
// saves and scripted events never wait for, or advance, an audio player.
internal sealed class SceneAudio : IDisposable
{
    private const string Bus = "Scenery";
    private static readonly string[] Beds = ["surf", "river", "wind", "vessel", "column", "hoist",
        "yard", "rail", "construction", "rack", "jamming", "leaves"];
    private readonly Dictionary<string, AudioStreamWav> clips = BattleAudio.LoadBank("scene/", Beds);
    private readonly BattlefieldView view;
    private readonly AudioStreamPlayer2D[] voices = new AudioStreamPlayer2D[10];
    private readonly Dictionary<string, double> cooldown = new();
    private sealed class Bed(AudioStreamPlayer player)
    {
        internal readonly AudioStreamPlayer Player = player;
        internal float Level, Target;
    }
    private readonly Dictionary<string, Bed> beds = new();
    private Campaign campaign;
    private bool enabled = true, sampled, reading, held, reinforced, rolling, arriving;
    private readonly float[] assembled = new float[3];
    private int cargo, lastShot, chapterPhase;
    private string lastStation;
    private float lastTime, from, to;
    private double clock;
    private RadioFace? channel;
    private double release, nextSwitch, nextGrove, nextBird;
    private float foliage, birdPan;
    private readonly Random variation = new(905);
    private readonly Dictionary<int, int> bridgeJoints = new();
    internal int BusIndex => AudioServer.GetBusIndex(Bus);
    internal int ClipCount => clips.Count;
    internal int PlayCount { get; private set; }
    internal bool HasPlayed(string key) => cooldown.ContainsKey(key);
    internal bool Active(string key) => beds[key].Level > 0;

    internal SceneAudio(BattlefieldView view)
    {
        this.view = view;
        int bus = AudioServer.BusCount;
        AudioServer.AddBus();
        AudioServer.SetBusName(bus, Bus);
        AudioServer.AddBusEffect(bus, new AudioEffectHardLimiter { CeilingDb = -6 });
        foreach (string key in Beds)
        {
            var player = new AudioStreamPlayer { Bus = Bus, Stream = clips[key] };
            view.AddChild(player);
            beds.Add(key, new Bed(player));
        }
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = new AudioStreamPlayer2D { Bus = Bus, MaxDistance = 4096, Attenuation = .01f };
            view.AddChild(voices[i]);
        }
    }

    internal void SetVolume(int value)
    {
        enabled = value > 0;
        AudioServer.SetBusMute(BusIndex, !enabled);
        AudioServer.SetBusVolumeDb(BusIndex, Mathf.LinearToDb(Math.Max(.001f, value/100f)));
        if (!enabled) Reset();
    }

    internal void Reset()
    {
        if (campaign == null) return;
        foreach (var v in voices) v.Stop();
        foreach (var b in beds.Values)
        {
            b.Player.Stop();
            b.Level = b.Target = 0;
        }
        campaign = null;
        channel = null;
        foliage = 0;
        nextGrove = nextSwitch = 0;
        sampled = reading = false;
        lastShot = 0;
        lastStation = null;
        bridgeJoints.Clear();
        cooldown.Clear();
    }

    public void Dispose()
    {
        Reset();
        foreach (var voice in voices) voice.QueueFree();
        foreach (var bed in beds.Values) bed.Player.QueueFree();
        if (BusIndex > 0) AudioServer.RemoveBus(BusIndex);
        foreach (var clip in clips.Values) clip.Dispose();
    }

    private void Play(string name, float gain, float pan = 0, float pitch = 1, double gap = .2)
    {
        if (gain < .008f || clock < cooldown.GetValueOrDefault(name)) return;
        var center = view.GetViewportRect().GetCenter();
        // Leave two slots for the receiver even during convoy unloading.
        bool radio = name is "radioon" or "radiooff" or "radioswitch";
        for (int i = radio ? 8 : 0; i < (radio ? voices.Length : 8); i++)
        {
            var v = voices[i];
            if (v.Playing) continue;
            v.Stream = clips[name];
            v.Position = new Vector2(center.X * (1 + pan), center.Y);
            v.VolumeDb = Mathf.LinearToDb(gain);
            v.PitchScale = pitch;
            v.Play();
            cooldown[name] = clock + gap;
            PlayCount++;
            return;
        }
    }

    private float Near(Point position)
    {
        var delta = (view.Screen(position) - view.Area.GetCenter()) / (view.Area.Size * .5f);
        return 1 - Mathf.SmoothStep(.38f, 1.86f, delta.Length());
    }

    private void BedLevel(string key, float level) => beds[key].Target = level;

    private void Mix(float dt)
    {
        foreach (var b in beds.Values)
        {
            if (b.Level == 0 && b.Target == 0) continue;
            b.Level = Mathf.MoveToward(b.Level, b.Target, .41f * dt);
            if (b.Level <= 0) { b.Player.Stop(); continue; }
            b.Player.VolumeDb = Mathf.LinearToDb(Math.Max(b.Level, .0001f));
            if (!b.Player.Playing) b.Player.Play();
        }
    }

    // Establish a baseline on load, resume and seek. Only natural phase
    // changes should cross early cue points in the new shot.
    private void Timeline(int phase, float seconds)
    {
        from = !sampled ? seconds : phase == chapterPhase ? lastTime : -1;
        chapterPhase = phase;
        to = lastTime = seconds;
    }
    private bool At(float time) => from < time && to >= time;

    private void Receiver(RadioFace? speaker)
    {
        if (!sampled) channel = speaker;
        if (speaker.HasValue)
        {
            // The station patch and the start of a report can coincide.
            bool patched = speaker == RadioFace.Receiver && clock < cooldown.GetValueOrDefault("patch");
            if (!patched && speaker != channel && clock >= nextSwitch)
            {
                Play(channel.HasValue ? "radioswitch" : "radioon", channel.HasValue ? .091f : .155f,
                    pitch: .96f + .08f*variation.NextSingle());
                nextSwitch = clock + .48;
            }
            channel = speaker;
            release = clock + .35;
        }
        else if (channel.HasValue && clock >= release)
        {
            Play("radiooff", .108f);
            channel = null;
        }
    }

    private void Grove(bool talking)
    {
        if (view.Cinematic || view.World != campaign || campaign.River == null) return;
        if (clock >= nextGrove)
        {
            nextGrove = clock + .55;
            var at = view.Ground(view.Area.GetCenter());
            int x = (int)MathF.Floor(at.X / Campaign.Tile), y = (int)MathF.Floor(at.Y / Campaign.Tile);
            float trees = 0, offset = 0;
            for (int i=-10; i<=10; i++)
            for (int j=-10; j<=10; j++)
            {
                if (i*i+j*j >= 100 || campaign.River.At(x+i,y+j)?.Tree != true) continue;
                var p = RiverbendMap.PortPoint(x+i,y+j);
                if (!campaign.Explored(0,p)) continue;
                float weight = 1 - (i*i+j*j)/100f;
                trees += weight;
                offset += (i-j)*weight;
            }
            foliage = Math.Clamp(trees/16,0,1);
            birdPan = Math.Clamp(offset / (10*Math.Max(1,trees)), -.66f, .66f);
        }
        BedLevel("leaves", foliage * .061f);
        if (talking) nextBird = Math.Max(nextBird, clock+4);
        foreach (var shot in campaign.Shots)
            if (campaign.Explored(0,shot.A) && Near(shot.A) > .08f)
            {
                nextBird = Math.Max(nextBird, clock+12);
                break;
            }
        if (clock < nextBird || foliage < .43f) return;
        Play("songbird", .052f*foliage, birdPan, .87f+.24f*variation.NextSingle());
        nextBird = clock + 25 + 23*variation.NextSingle();
    }

    internal void Update(Campaign world, ChapterSequence sequence, float dt, bool orderOpen = false,
        RadioFace? speaker = null)
    {
        if (!enabled || sequence.Complete || world.Lost && world.OutcomeReady ||
            sequence is HighlandSequence { Credits: true })
        {
            Reset();
            return;
        }
        if (campaign != world)
        {
            Reset();
            campaign = world;
            nextBird = clock + 12;
        }
        clock += dt;
        foreach (var b in beds.Values) b.Target = 0;
        if (orderOpen)
        {
            if (!reading) Play("papers", .23f);
            reading = true;
            Receiver(speaker);
            sampled = true;
            Mix(dt);
            return;
        }
        reading = false;
        switch (sequence)
        {
            case HarborSequence: Harbor(world.HarborOperation); break;
            case RiverbendSequence: Riverbend(world.RiverbendOperation); break;
            case BasinSequence basin: Basin(basin); break;
            case RelaySequence relay: Relay(relay); break;
            case ShimenSequence yard: Shimen(yard); break;
            case HighlandSequence hill: Highland(hill); break;
        }
        Receiver(speaker);
        if (!sequence.Opening && !sequence.Departing && !world.Won && !world.Lost)
            Grove(speaker.HasValue);
        sampled = true;
        Mix(dt);
    }

    private void Harbor(HarborOperation op)
    {
        Timeline((int)op.Scene, op.Elapsed);
        float coast = op.Scene is HarborScene.ApproachShore or HarborScene.LowerRamp ? 1 :
            Math.Max(Near(HarborOperation.CargoBerth), Near(op.LandingHull));
        BedLevel("surf", .033f + .102f*coast);
        if (sampled && cargo < op.CargoOnQuay) Play("cargo", .34f, .19f);
        cargo = op.CargoOnQuay;
        switch (op.Scene)
        {
            case HarborScene.QuayWork:
                if (At(.45f)) Play("foggy", .16f, -.32f);
                if (to > 1.16f && op.CraneCycle < 1) BedLevel("hoist", .18f);
                break;
            case HarborScene.Blackout:
                if (At(1.18f)) Play("cutout", .25f);
                break;
            case HarborScene.Checkpoint:
                if (At(2.92f)) Play("points", .18f);
                break;
            case HarborScene.ApproachShore:
                BedLevel("vessel", .19f);
                if (At(7.05f)) Play("berth", .34f);
                break;
            case HarborScene.LowerRamp:
                if (At(1.41f)) Play("ramp", .38f);
                break;
            case HarborScene.ReopenGate:
                if (At(1.11f)) Play("points", .22f);
                BedLevel("vessel", .1f);
                break;
            case HarborScene.ReturnShip:
                if (At(.32f)) Play("foggy", .2f, -.25f);
                if (At(3.21f)) Play("berth", .27f);
                if (to > 3.58f) BedLevel("hoist", .17f);
                break;
            case HarborScene.Dispatch:
                BedLevel("column", .09f);
                break;
        }
    }

    private void Riverbend(RiverbendOperation op)
    {
        Timeline((int)op.Scene, op.Elapsed);
        var bridge = op.Bridge;
        float near = Near(RiverbendMap.PortPoint(bridge.Left + bridge.Width*.5f, bridge.Top + bridge.Height*.5f));
        BedLevel("river", .02f + .127f*near);
        if (op.Departing)
        {
            BedLevel("column", .105f);
            if (At(.36f)) Play("dispatch", .18f);
        }
        foreach (var p in campaign.Units)
        {
            if (!p.Deployed || p.T.Foot || p.T.Building) continue;
            int joint = (int)(p.P.X/(Campaign.Tile*2));
            bool crossed = bridgeJoints.TryGetValue(p.Id, out int old) && joint != old;
            bridgeJoints[p.Id] = joint;
            if (!crossed || !bridge.Contains((int)(p.P.X/Campaign.Tile), (int)(p.P.Y/Campaign.Tile))) continue;
            if (p.Side != 0 && !view.FullSceneVisibility && !campaign.Explored(0,p.P)) continue;
            Play("deck", .175f*Near(p.P), 0, .91f+.04f*(p.Id%5), .43);
        }
        // A distant response belongs only to an actual exchange near the bridge.
        foreach (var shot in campaign.Shots)
        {
            if (shot.Id <= lastShot) continue;
            lastShot = shot.Id;
            if (sampled && Math.Abs(shot.A.X/Campaign.Tile - bridge.Left - bridge.Width*.5f) < 10 &&
                Math.Abs(shot.A.Y/Campaign.Tile - bridge.Top) < 12 &&
                (view.FullSceneVisibility || campaign.Explored(0,shot.A)))
                Play("farfire", .105f*Near(shot.A), .16f, 1, 5);
        }
    }

    private void Basin(BasinSequence scene)
    {
        var train = campaign.BasinOperation.Freight;
        var launcher = campaign.HeavySupport;
        bool arrivingNow = launcher?.Stage == HeavyPhase.Arriving;
        Timeline(scene.Opening ? 1 : scene.Departing ? 2 : arrivingNow ? 3 : 0,
            arrivingNow ? launcher.Seconds : scene.Elapsed);
        if (scene.Opening)
        {
            if (scene.ReconSide == 0 && train.Loads < 2) BedLevel("yard", .105f);
            if (At(4.52f)) Play("crossing", .135f, .26f);
            if (sampled && cargo < train.Loads) Play("cargo", .26f);
        }
        cargo = train.Loads;
        if (arrivingNow)
        {
            if (sampled && !arriving) Play("dispatch", .25f);
            if (At(BasinHeavySupport.DrivingSeconds)) Play("outrigger", .31f);
        }
        arriving = arrivingNow;
        bool moving = scene.Departing && train.RouteClear && !train.AtEnd;
        if (moving)
        {
            if (sampled && !rolling) Play("whistle", .26f);
            BedLevel("rail", .23f * Math.Clamp(train.Speed/305f, .23f, 1));
        }
        rolling = moving;
    }

    private void Relay(RelaySequence scene)
    {
        var station = campaign.RelayStation;
        bool online = station is { Alive:true, Side:0 };
        Timeline(scene.Opening ? 1 : scene.Departing ? 2 : 0, scene.Departing ? scene.SceneElapsed : campaign.RelayProgress);
        BedLevel("wind", scene.ShowingShimen ? .036f : .096f);
        if (station.Alive && !scene.ShowingRoad)
            BedLevel("rack", Near(station.P) * (online ? .147f : .05f));
        if (sampled)
        {
            if (held != online) Play(online ? "unlock" : "broken", .23f);
            if (!reinforced && campaign.RelaySupportGranted) Play("reinforce", .24f);
            if (!scene.Departing)
            {
                if (At(90) || At(270)) Play("patch", .18f);
                if (At(Campaign.RelayDuration-.001f)) Play("unlock", .24f);
            }
        }
        held = online;
        reinforced = campaign.RelaySupportGranted;
        if (scene.Departing)
        {
            if (At(27.7f)) Play("dispatch", .19f);
            if (scene.ConvoyProgress is > 0 and < 1) BedLevel("column", .125f);
            if (scene.ShowingShimen) BedLevel("yard", .085f);
        }
    }

    private void Shimen(ShimenSequence scene)
    {
        Timeline(scene.Opening ? 1 : scene.Departing ? 2 : 0, scene.Elapsed);
        var station = campaign.River.FreightYard
            ? campaign.River.FromShimenArrival(RiverbendMap.ShimenRailView)
            : campaign.River.ShimenWorld(304, -5);
        if (!scene.AtCrossing) BedLevel("yard", .125f*Near(station));
        if (scene.Opening)
        {
            if (At(.19f)) Play("braking", .21f, -.25f);
            if (At(2.61f)) Play("points", .22f, .27f);
        }
        else if (scene.Departing)
        {
            if (to < 2.2f) BedLevel("hoist", .16f);
            if (At(.81f)) Play("cargo", .25f);
            if (At(1.84f)) Play("dispatch", .23f);
            if (to > 2.2f) BedLevel("column", .155f * (1-scene.ClosingShade));
            if (At(19.91f)) Play("crossing", .12f, .15f);
        }
    }

    private void Highland(HighlandSequence scene)
    {
        var h = campaign.Highland;
        if (scene.Departing)
        {
            Finale(scene.Elapsed);
            // The counterattack ending compresses the remaining calls into a
            // prelude before the common closing film. The battle clock is frozen.
            if (scene.Elapsed < 0) StationCall(scene);
            if (campaign.HighlandBreakthrough && from < 0 && At(0)) Play("standdown", .21f);
            return;
        }
        BedLevel("wind", .097f);
        if (scene.Opening)
        {
            Timeline(1, scene.Elapsed);
            if (to < 15.5f || to is >= HighlandSequence.ReverseAt and < HighlandSequence.NightAt)
                BedLevel("column", .169f);
            if (to >= HighlandSequence.LiftTime(0) && to < HighlandSequence.LiftTime(7)+HighlandSequence.LiftDuration)
                BedLevel("hoist", .154f);
            for (int i = 0; i < ShimenSequence.ConvoySize; i++)
                if (At(HighlandSequence.UnloadAt(i)))
                    Play("cargo", i%2==0 ? .255f : .193f, i%2==0 ? -.31f : .31f, .88f+i%4*.073f);
            if (At(HighlandSequence.ReverseAt)) Play("dispatch", .203f);
            if (to is >= HighlandSequence.NightAt and < HighlandSequence.DawnAt)
            {
                BedLevel("construction", .16f);
                for (int i = 0; i < 3; i++)
                    if (sampled && assembled[i] < .86f && scene.AssemblyProgress(i) >= .86f)
                        Play("bolts", .29f, .28f*(i-1), .95f+i*.06f);
            }
            for (int i = 0; i < 3; i++) assembled[i] = scene.AssemblyProgress(i);
            return;
        }
        if (scene.Striking)
        {
            Timeline(2, scene.Elapsed);
            if (At(2.5f)) Play("outrigger", .24f);
            // BattleAudio handles the launch, incoming warhead and explosion.
            if (At(HighlandSequence.ImpactAt+.43f)) Play("aftershock", .32f);
            return;
        }

        Timeline(0, h.Seconds);
        float near = Near(h.Tower.P);
        if (to < HighlandOperation.Broadcast)
        {
            if (to%38 < 3.6f) BedLevel("construction", .073f*near);
        }
        else BedLevel("rack", .09f*near);
        // A counterattack can skip directly to the public channel.
        bool advanced = to-from < 3;
        if (advanced && At(HighlandOperation.Broadcast)) Play("unlock", .235f);
        if (to >= HighlandOperation.Repeat && to < HighlandOperation.TransmissionComplete && (to-HighlandOperation.Repeat)%19 < 3.2f)
            BedLevel("jamming", .093f);
        if (At(HighlandOperation.PublicChannel)) Play("unlock", .21f);
        if (to >= HighlandOperation.PublicChannel) StationCall(scene);
        if (At(HighlandOperation.StandDownTimes[1].Listen)) Play("standdown", .21f);
    }

    private void StationCall(HighlandSequence scene)
    {
        if (scene.Voice != RadioFace.Receiver || scene.RadioSpeaker == lastStation) return;
        lastStation = scene.RadioSpeaker;
        if (sampled) Play("patch", .192f);
    }

    private void Finale(float elapsed)
    {
        Timeline(3, elapsed);
        if (to < HighlandSequence.YardAt) BedLevel("wind", .081f);
        else if (to < HighlandSequence.BridgeAt)
        {
            BedLevel("yard", .092f);
            if (At(HighlandSequence.YardAt+.4f)) Play("whistle", .23f);
            if (to > HighlandSequence.YardAt+1.28f) BedLevel("rail", .19f);
        }
        else if (to < HighlandSequence.HarborAt)
        {
            BedLevel("river", .126f);
            BedLevel("column", .145f);
            if (At(120.5f) || At(122.2f) || At(124.3f)) Play("deck", .205f);
        }
        else
        {
            float fade = 1-Mathf.SmoothStep(HighlandSequence.FadeOut, HighlandSequence.ThanksAt, to);
            BedLevel("surf", .135f*fade);
            BedLevel("hoist", .099f*fade);
            if (At(HighlandSequence.HarborAt+1)) Play("foggy", .176f, -.28f);
            if (At(136.3f) || At(141.6f)) Play("cargo", .168f, .22f);
        }
    }
}
