using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Greyhaven;
using Point = System.Drawing.PointF;
using Phase = Greyhaven.BasinHeavySupport.Phase;

// One listener at the viewport centre. Rendering owns playback; neither the
// simulation clock nor campaign RNG depends on the availability of sound.
internal sealed class BattleAudio : IDisposable
{
    private const string Bus = "Battle";
    private const string Reports = "Gunfire", Distant = "DistantFire", Horizon = "HorizonFire";
    private readonly BattlefieldView view;
    private static readonly string[] Beds = { "tracks", "wheels", "idle", "march", "slew", "blaze", "rollsoil", "rollgrass", "rollroad",
        "convoybass", "convoyclank" };
    private readonly Dictionary<string, AudioStreamWav> sounds = LoadBank("battle/", Beds);
    private readonly AudioStreamPlayer2D[] voices = new AudioStreamPlayer2D[24];
    private readonly int[] priorities = new int[24];
    private readonly Dictionary<string, double> next = new();
    private readonly Dictionary<string, double> nextDistant = new();
    private readonly List<(Piece Victim, bool Crushed)> deaths = new();
    private readonly Random variation = new(363);
    private readonly record struct Sample(Point Point, float Turret, float Hull, float Health);
    private Dictionary<Piece, Sample> previous = new(), current = new();
    private readonly Dictionary<string, Motor> beds = new();
    private readonly Cluster walkers = new();
    private readonly List<(Shot Shot, int Voice, AudioStream Stream)> shells = new();
    private readonly List<(Piece Victim, bool Secondary)> wrecks = new();
    private double nextStride;
    private int stride;
    internal bool Active(string key) => beds[key].Player.Playing;
    internal float Level(string key) => beds[key].Level;
    private Campaign world;
    private double clock, nextTraffic;
    private float previousVisual;
    private double reloadAt;
    private Piece loadingTank;
    private int lastShot;
    private int strikeMarker;
    private bool active;
    private float volume = 1, dialogueGain = 1;
    private double release;
    internal int PlayCount { get; private set; }
    internal int ClipCount => sounds.Count;
    internal bool HasPlayed(string cue) => next.ContainsKey(cue) || nextDistant.ContainsKey(cue);
    internal int BusIndex => AudioServer.GetBusIndex(Bus);

    internal static Dictionary<string, AudioStreamWav> LoadBank(string prefix, params string[] loops)
    {
        var bank = new Dictionary<string, AudioStreamWav>();
        var library = typeof(BattleAudio).Assembly;
        foreach (string name in library.GetManifestResourceNames())
        {
            if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            using var stream = library.GetManifestResourceStream(name);
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            var wav = AudioStreamWav.LoadFromBuffer(bytes) ?? throw new InvalidDataException(name);
            string key = Path.GetFileNameWithoutExtension(name);
            if (Array.IndexOf(loops, key) >= 0)
            {
                wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                wav.LoopEnd = (int)Math.Round(wav.GetLength() * wav.MixRate);
            }
            bank.Add(key, wav);
        }
        return bank;
    }

    internal BattleAudio(BattlefieldView view)
    {
        this.view = view;
        int bus = AudioServer.BusCount;
        AudioServer.AddBus();
        AudioServer.SetBusName(bus, Bus);
        AudioServer.AddBusEffect(bus, new AudioEffectHardLimiter { CeilingDb = -2.5f });
        // Godot mixes buses from right to left. All three gunfire paths return
        // through Battle so mute, dialogue ducking and the limiter apply once.
        AddPath(Reports, Bus);
        AddPath(Distant, Reports, 3200);
        AddPath(Horizon, Reports, 1080);
        for (int i = 0; i < voices.Length; i++) voices[i] = NewPlayer();
        foreach (string key in Beds) beds.Add(key, new Motor(NewPlayer(),sounds[key]));
    }

    private static void AddPath(string name, string send, float cutoff = 0)
    {
        int index = AudioServer.BusCount;
        AudioServer.AddBus();
        AudioServer.SetBusName(index, name);
        AudioServer.SetBusSend(index, send);
        if (cutoff > 0)
            AudioServer.AddBusEffect(index, new AudioEffectLowPassFilter { CutoffHz = cutoff, Resonance = .45f });
    }

    private static void Reflections(Campaign map)
    {
        int bus = AudioServer.GetBusIndex(Reports);
        // Release the delay lines on pause, scene cut and chapter change.
        for (int i = AudioServer.GetBusEffectCount(bus) - 1; i >= 0; --i)
            AudioServer.RemoveBusEffect(bus, i);
        if (map == null || !(map.HighlandMission || map.RelayMission)) return;
        bool hill = map.HighlandMission;
        AudioServer.AddBusEffect(bus, new AudioEffectDelay {
            Dry = 1, FeedbackActive = false,
            Tap1Active = true, Tap1DelayMs = hill ? 178 : 113, Tap1Pan = -.53f, Tap1LevelDb = hill ? -13 : -19,
            Tap2Active = true, Tap2DelayMs = hill ? 327 : 212, Tap2Pan = .59f, Tap2LevelDb = hill ? -17 : -23
        });
        AudioServer.AddBusEffect(bus, new AudioEffectReverb {
            Dry = 1, Wet = hill ? .22f : .11f, RoomSize = hill ? .73f : .53f, Damping = .72f,
            PredelayMsec = hill ? 85 : 56, PredelayFeedback = 0, Spread = .91f, Hipass = .15f
        });
    }

    private AudioStreamPlayer2D NewPlayer()
    {
        var player = new AudioStreamPlayer2D {
            Bus = Bus, MaxDistance = 4096, Attenuation = .01f, PanningStrength = 1.5f
        };
        view.AddChild(player);
        return player;
    }

    internal void SetVolume(float amount)
    {
        volume = amount;
        AudioServer.SetBusMute(BusIndex, amount <= 0);
        ApplyLevel();
    }

    private void ApplyLevel() =>
        AudioServer.SetBusVolumeDb(BusIndex, Mathf.LinearToDb(Math.Max(.001f, volume*dialogueGain)));

    internal void Reset()
    {
        if (world != null) world.CombatDeath -= RememberDeath;
        world = null;
        foreach (var player in voices) player.Stop();
        foreach (var bed in beds.Values) bed.Stop();
        if (active) Reflections(null);
        if (dialogueGain != 1) { dialogueGain = 1; ApplyLevel(); }
        release = 0;
        walkers.Begin();
        nextStride = 0;
        shells.Clear();
        wrecks.Clear();
        previous.Clear();
        current.Clear();
        loadingTank = null;
        deaths.Clear();
        next.Clear();
        nextDistant.Clear();
        active = false;
        lastShot = 0;
    }

    public void Dispose()
    {
        Reset();
        foreach (var player in voices) player.QueueFree();
        foreach (var bed in beds.Values) bed.Player.QueueFree();
        foreach (string name in new[] { Horizon, Distant, Reports })
        {
            int i = AudioServer.GetBusIndex(name);
            if (i > 0) AudioServer.RemoveBus(i);
        }
        if (BusIndex > 0) AudioServer.RemoveBus(BusIndex);
        foreach (var clip in sounds.Values) clip.Dispose();
    }

    private void RememberDeath(Piece victim, bool crushed) => deaths.Add((victim, crushed));

    // Never reveal hidden units by sound. Known, nearby events outside the
    // viewport fade into the distance instead of cutting off at its edge.
    private float Locate(Point at, out Vector2 position, bool friendly)
    {
        position = default;
        if (!friendly && !view.FullSceneVisibility && !world.Explored(0, at)) return float.PositiveInfinity;
        var delta = (view.Screen(at) - view.Area.GetCenter()) / (view.Area.Size * .5f);
        float distance = delta.Length();
        var center = view.GetViewportRect().GetCenter();
        position = center + new Vector2(Math.Clamp(delta.X, -1, 1) * center.X * .82f, 0);
        return distance;
    }

    private float Proximity(float distance) => Math.Clamp(view.Zoom * .47f + .48f, .56f, 1) *
        (1 - Mathf.SmoothStep(.4f, 2.05f, distance));

    private float Gain(Point at, out Vector2 position, bool friendly = false) =>
        Proximity(Locate(at, out position, friendly));

    // A wide strategic view must not bring all distant sources to the listener.
    private float Range(float distance) => distance * (.55f + .63f / view.Zoom);
    private static float ReportLevel(float range) =>
        (1 - .70f*Mathf.SmoothStep(.40f, 1.75f, range)) * (1 - Mathf.SmoothStep(1.4f, 3.1f, range));

    private int Cue(string key, Point at, float level, double cooldown, int priority = 1,
        bool friendly = false, float pitch = 1)
    {
        bool shot = key is "grand" or "grandhit" or "arty" or "shell" or "tank" or "direct" or "rocket"
            or "missile" or "rifle" or "burst" or "sniper" or "bunker" or "ifvgun" or "ifvat" or "blast"
            or "gunfall" or "wreck" or "cookoff" or "ruin";
        float distance = Locate(at, out var pos, friendly);
        if (!float.IsFinite(distance)) return -1;
        float range = Range(distance);
        bool far = shot && range >= .84f;
        var ready = far ? nextDistant : next;
        if (clock < ready.GetValueOrDefault(key)) return -1;
        float gain = level * (shot ? ReportLevel(range) : Proximity(distance));
        if (gain < .016f) return -1;
        if (far && priority < 5) priority = Math.Max(0,priority-1);
        int slot = -1;
        int capacity = far && priority < 4 ? voices.Length-6 : voices.Length;
        for (int i = 0; i < capacity; i++)
        {
            if (!voices[i].Playing) { slot = i; break; }
            if (priorities[i] < priority && (slot < 0 || priorities[i] < priorities[slot])) slot = i;
        }
        if (slot < 0) return -1;
        string name = key is "rifle" or "burst" or "shell" or "stepsoil" or "stepgrass" or "steproad"
            ? key + variation.Next(3) : key;
        var player = voices[slot];
        player.Stop();
        player.Bus = !shot ? Bus : !far ? Reports : range < 1.56f ? Distant : Horizon;
        player.Stream = sounds[name];
        player.Position = pos;
        player.VolumeDb = Mathf.LinearToDb(gain);
        player.PitchScale = pitch * (priority >= 4 ? 1 : .952f + .096f * variation.NextSingle());
        priorities[slot] = priority;
        ready[key] = clock + (far ? Math.Max(.185, cooldown) : cooldown);
        player.Play();
        PlayCount++;
        return slot;
    }

    // Match the short visual shell arc and tracer, without delaying game damage.
    // Use visual time so a fast frame can finish the arc in a single update.
    private void Launch(Shot shot)
    {
        bool heavy = shot.Weapon == "grand";
        float age = world.VisualTime - shot.Born;
        if (age >= (heavy ? .12f : .14f)) { Impact(shot); return; }
        if (shells.Count >= 24 || Range(Locate(shot.B, out _, false)) >= 3.1f) return;
        int slot = -1;
        if (Campaign.Dist(shot.A,shot.B) > 2*Campaign.Tile &&
            (shot.Side == 0 || view.FullSceneVisibility || world.Explored(0,shot.A)))
            slot = Cue(heavy ? "heavyfly" : "flyby", shot.A, heavy ? .33f : .23f, .16, 2, shot.Side == 0);
        shells.Add((shot,slot,slot < 0 ? null : voices[slot].Stream));
    }

    private void Impact(Shot shot)
    {
        if (shot.Weapon == "grand") Cue("grandhit", shot.B, .56f, .09, 3);
        else Cue("shell", shot.B, .35f, .09, 2);
    }

    private void ShellFlight()
    {
        for (int i = shells.Count-1; i >= 0; --i)
        {
            var (shot,slot,stream) = shells[i];
            float t = (world.VisualTime-shot.Born)/(shot.Weapon == "grand" ? .12f : .14f);
            if (slot >= 0 && voices[slot].Stream == stream)
            {
                Gain(shot.A,out var a, true);
                Gain(shot.B,out var b, true);
                voices[slot].Position = a.Lerp(b, Mathf.Clamp(t,0,1));
            }
            if (t < 1) continue;
            Impact(shot);
            shells.RemoveAt(i);
        }
    }

    private void ShotSound(Shot shot)
    {
        var a = shot.A;
        var b = shot.B;
        bool own = shot.Side == 0;
        switch (shot.Weapon)
        {
            case "grand":
                Cue("grand", a, .76f, .09, 4, own);
                Launch(shot);
                return;
            case "arty":
                Cue("arty", a, .42f, .095, 2, own);
                Launch(shot);
                return;
            case "tank":
                Cue("tank", a, .37f, .075, 2, own);
                Cue("direct", b, .29f, .08, 2);
                if (loadingTank == null && Gain(a, out _, own) > .64f)
                {
                    loadingTank = world.Units.Find(p => p.Id == shot.SourceId);
                    reloadAt = clock + .47;
                }
                return;
            case FactionVehicles.RocketCarrier:
                Cue("rocket", a, .34f, .068, 2, own);
                Cue("shell", b, .29f, .082, 2);
                return;
            case FactionVehicles.FlameCarrier:
                Cue("flame", a, .36f, .33, 2, own);
                Cue("fire", b, .14f, .61);
                return;
        }
        var passenger = shot.Weapon == "ifv" ? world.Units.Find(p => p.Id == shot.SourceId)?.Passenger?.T.Key : null;
        if (shot.Rocket)
        {
            Cue(passenger == "at" ? "ifvat" : "missile", a, .36f, .105, 2, own);
            Cue("shell", b, .33f, .105, 2);
            return;
        }
        bool sniper = shot.Weapon == "sniper" || passenger == "sniper";
        if (sniper) Cue("sniper", a, .42f, .17, 2, own);
        else if (shot.Garrison) Cue("bunker", a, .3f, .12, 1, own);
        else if (passenger == "squad") Cue("ifvgun", a, .29f, .11, 1, own);
        else if (shot.Weapon is "ifv" or "post" or "at" || shot.Stance > .5f)
            Cue("burst", a, .27f, .104, 1, own, shot.Weapon == "post" ? .85f : 1);
        else Cue("rifle", a, .26f, .073, 1, own);

        if (shot.HitFoot) Cue("cloth", b, .14f, .12);
        else if (shot.TargetId == 0) Cue("dirt", b, .15f, .105);
        else if (world.Units.Find(p => p.Id == shot.TargetId)?.T.Building == true)
            Cue("stone", b, .17f, .115);
        else Cue(shot.Id % 6 == 0 ? "ricochet" : "metal", b, .15f, .14);
    }

    private void Destruction(Piece p, bool crushed)
    {
        if (p.T.Key == "grand") Cue("gunfall", p.P, .62f, .17, 4, p.Side == 0);
        else if (p.T.IsWall) Cue("wall", p.P, .32f, .12, 2);
        else if (p.T.Foot) Cue(crushed ? "crush" : "fall", p.P, .18f, .18, 1);
        else
        {
            if (Gain(p.P,out _,p.Side == 0) < .035f) return;
            if (!p.T.Building) Cue("wreck", p.P, .47f, .145, 3, p.Side == 0);
            else Cue("fracture", p.P, .32f, .26, 2, p.Side == 0);
            if (wrecks.Count < 48) wrecks.Add((p,false));
        }
    }

    private void WreckSounds()
    {
        for (int i = wrecks.Count-1; i >= 0; --i)
        {
            var (p,secondary) = wrecks[i];
            float after = p.Dead - (p.T.Building ? 1.28f : 0);
            if (!secondary && after >= 0)
            {
                if (p.T.Building) Cue("ruin",p.P,.47f,.145,3,p.Side == 0);
                Cue("debris",p.P,.18f,.32,1,p.Side == 0);
                wrecks[i] = (p,true);
            }
            if (after < .54f) continue;
            if (p.T.Key is "tank" or "arty" or FactionVehicles.RocketCarrier)
                Cue("cookoff",p.P,.235f,.64,2,p.Side == 0);
            wrecks.RemoveAt(i);
        }
    }

    private static int StrikeMarker(BasinHeavySupport strike) => strike?.Stage switch
    {
        Phase.Arriving when strike.Driving => 1,
        Phase.Arriving when strike.Deployment > .01f => 2,
        Phase.Ready => 3,
        Phase.Ignition => strike.Seconds >= BattlefieldView.LiftOffAt - .22f ? 5 : 4,
        Phase.InFlight => strike.Seconds >= BasinHeavySupport.FlightSeconds - .8f ? 6 : 5,
        Phase.Spent => 7,
        _ => 0
    };

    private void StrikeSound(BasinHeavySupport strike)
    {
        int marker = StrikeMarker(strike);
        if (strikeMarker == marker) return;
        strikeMarker = marker;
        switch (marker)
        {
            case 1: Cue("start", strike.Position, .36f, .25, 2, true); break;
            case 2: Cue("erect", strike.Position, .43f, 1, 3, true); break;
            case 5: Cue("ignition", strike.Position, .73f, .6, 5, true); break;
            case 6: Cue("incoming", strike.Target, .51f, .5, 5, true); break;
            case 7: Cue("blast", strike.Target, .91f, 2, 5, true); break;
        }
    }

    // The nearest source sets loudness, the group sets pan and density.
    private class Cluster
    {
        internal float Pan, Weight, Peak;
        internal Point Nearest;
        internal void Begin() => Pan = Weight = Peak = 0;
        internal void Include(float gain, Vector2 pos, Point at)
        {
            if (gain < .045f) return;
            if (gain > Peak) { Peak = gain; Nearest = at; }
            Weight += gain;
            Pan += gain * pos.X;
        }
    }

    private sealed class Motor : Cluster
    {
        internal readonly AudioStreamPlayer2D Player;
        internal float Level;
        internal bool Running;
        internal double LastMove;
        internal Motor(AudioStreamPlayer2D player, AudioStreamWav clip)
        {
            Player = player;
            Player.Stream = clip;
        }
        internal void Stop()
        {
            Player.Stop();
            Running = false;
            Level = 0;
            Begin();
        }
    }

    private void Drive(Motor motor, float dt, float level, bool vehicle = false, float fade = .47f)
    {
        if (motor.Peak > 0)
        {
            motor.LastMove = clock;
            if (!motor.Running)
            {
                motor.Running = true;
                if (vehicle) Cue("start", motor.Nearest, .145f, .95, 1);
            }
            if (!motor.Player.Playing)
            {
                motor.Player.Position = new Vector2(motor.Pan / motor.Weight, view.GetViewportRect().GetCenter().Y);
                motor.Player.VolumeDb = -55;
                motor.Player.Play();
            }
            var pos = motor.Player.Position;
            pos.X = Mathf.Lerp(pos.X, motor.Pan / motor.Weight, Math.Min(1, dt * 7));
            motor.Player.Position = pos;
        }
        else if (motor.Running && clock - motor.LastMove > .18)
        {
            motor.Running = false;
            if (vehicle) Cue("brake", motor.Nearest, .112f, 1);
        }
        float target = motor.Peak * level * (.78f + .22f * Math.Min(3, MathF.Sqrt(motor.Weight)));
        motor.Level = Mathf.MoveToward(motor.Level, target, dt * fade);
        if (motor.Level <= 0 && !motor.Running) { motor.Player.Stop(); return; }
        motor.Player.VolumeDb = Mathf.LinearToDb(Math.Max(.001f, motor.Level));
    }

    private string Ground(Point at)
    {
        var surface = world.River?.At((int)MathF.Floor(at.X/Campaign.Tile),(int)MathF.Floor(at.Y/Campaign.Tile))?.Ground;
        return surface switch
        {
            RiverbendMap.Surface.Road or RiverbendMap.Surface.Ramp or RiverbendMap.Surface.Bridge or
                RiverbendMap.Surface.Square or RiverbendMap.Surface.Rock => "road",
            RiverbendMap.Surface.Meadow or RiverbendMap.Surface.Marsh => "grass",
            _ => "soil"
        };
    }

    private static float Turn(float a,float b) => Math.Abs((a-b+24)%16-8);

    private struct Column
    {
        internal int Count;
        internal float SumRange, SumPan;
    }
    private readonly Dictionary<(int X, int Y, bool Allied), Column> columns = new();

    private void CountArmor(Piece p, float range, float pan)
    {
        // Overlapping 10-tile squares avoid splitting a platoon at a grid
        // boundary. Only the strongest square contributes to the sound.
        int x = (int)MathF.Floor(p.P.X / (5*Campaign.Tile));
        int y = (int)MathF.Floor(p.P.Y / (5*Campaign.Tile));
        bool allied = world.AreAllies(0, p.Side);
        for (int i=0; i<2; i++)
        for (int j=0; j<2; j++)
        {
            var cell = (x+i, y+j, allied);
            var group = columns.GetValueOrDefault(cell);
            group.Count++;
            group.SumRange += range;
            group.SumPan += pan;
            columns[cell] = group;
        }
    }

    private void ColumnSound()
    {
        float strongest = 0, links = 0, pan = 0;
        foreach (var group in columns.Values)
        {
            if (group.Count < 4) continue;
            float range = group.SumRange / group.Count;
            float size = MathF.Sqrt(Math.Min(1,(group.Count-3)/12f));
            float pressure = size * (1-Mathf.SmoothStep(.18f,3.38f,range));
            if (pressure <= strongest) continue;
            strongest = pressure;
            links = pressure * (1-Mathf.SmoothStep(.32f,1.6f,range));
            pan = group.SumPan / group.Count;
        }
        beds["convoybass"].Include(strongest,new Vector2(pan,0),default);
        beds["convoyclank"].Include(links,new Vector2(pan,0),default);
    }

    private void Survey(BasinHeavySupport strike)
    {
        foreach (var bed in beds.Values) bed.Begin();
        walkers.Begin();
        columns.Clear();
        foreach (var p in world.Units)
        {
            if (!p.Deployed || p.T.IsWall) continue;
            float hp = p.Hp / p.T.Hp;
            float distance = Locate(p.P, out var pos, p.Side == 0);
            if (!float.IsFinite(distance)) continue;
            float gain = Proximity(distance);
            bool armor = p.T.Key is "tank" or "arty" or "ifv" or FactionVehicles.RocketCarrier or FactionVehicles.FlameCarrier;
            if (gain < .045f && (!armor || Range(distance) >= 3.38f)) continue;
            current[p] = new Sample(p.P,p.TurretTurn,p.Turn,hp);
            if (!p.T.Foot && hp < .25f) beds["blaze"].Include(gain,pos,p.P);
            if (!previous.TryGetValue(p, out var old)) continue;
            if (p.T.Building)
            {
                if (old.Health >= .25f && hp < .25f)
                {
                    Cue("fracture",p.P,.225f,.7,1,p.Side == 0);
                    if (p.T.Key is "power" or "radar" or "satellite" or "beacon" or "relay")
                        Cue("short",p.P,.183f,.75,1,p.Side == 0);
                }
                if (p.T.Key == "grand")
                {
                    if (Turn(old.Turret,p.TurretTurn) > .04f) beds["slew"].Include(gain,pos,p.P);
                    float latch = p.FiredAt + .62f*MatchTempo.DefaultRate;
                    if (previousVisual < latch && world.VisualTime >= latch)
                        Cue("breech",p.P,.26f,.33,1,p.Side == 0);
                }
                continue;
            }
            bool moving = Campaign.Dist(old.Point, p.P) is > .04f and < Campaign.Tile * 5;
            if (moving && armor) CountArmor(p,Range(distance),pos.X);
            if (gain < .045f) continue;
            if (p.T.Foot)
            {
                if (moving && !p.Entrenched) walkers.Include(gain,pos,p.P);
                continue;
            }
            bool tracked = p.T.Key is "tank" or "arty";
            if (moving)
            {
                beds[tracked ? "tracks" : "wheels"].Include(gain,pos,p.P);
                beds[Ground(p.P) switch { "road"=>"rollroad", "grass"=>"rollgrass", _=>"rollsoil" }].Include(gain,pos,p.P);
            }
            else if (gain > .53f) beds["idle"].Include(gain,pos,p.P);
            if ((moving || tracked) && Turn(old.Hull,p.Turn) > .27f && gain > .46f)
                Cue(tracked ? "pivot" : "tyre",p.P,.105f,.62,0,p.Side == 0);
            if (p.T.Key == "tank" && Turn(old.Turret,p.TurretTurn) > .05f && gain > .54f)
                Cue("turret", p.P, .079f, .65, 0,p.Side == 0);
        }
        (previous,current) = (current,previous);
        current.Clear();
        ColumnSound();
        previousVisual = world.VisualTime;
        if (walkers.Peak > 0)
        {
            if (walkers.Weight >= 2*walkers.Peak)
                beds["march"].Include(walkers.Peak,new Vector2(walkers.Pan/walkers.Weight,0),walkers.Nearest);
            if (clock >= nextStride)
            {
                var at = walkers.Nearest;
                Cue("step"+Ground(at),at,.105f,.2,0,true);
                if (++stride%3 == 1) Cue("webbing",at,.037f,.9,0,true);
                nextStride = clock + .30 + variation.NextDouble()*.06;
            }
        }
        foreach (var wreck in wrecks)
        {
            var p = wreck.Victim;
            beds["blaze"].Include(Gain(p.P,out var pos,p.Side == 0),pos,p.P);
        }
        if (strike?.Driving == true)
        {
            float gain = Gain(strike.Position, out var pos, true);
            beds["wheels"].Include(gain, pos, strike.Position);
        }
    }

    internal void Update(bool audible, float dt, bool talking = false)
    {
        if (!audible || view.World == null)
        {
            if (active) Reset();
            return;
        }
        clock += dt;
        var strike = view.OnScreenStrike;
        if (!active || view.World != world)
        {
            Reset();
            world = view.World;
            Reflections(world);
            world.CombatDeath += RememberDeath;
            active = true;
            if (world.Shots.Count > 0) lastShot = world.Shots[^1].Id;
            strikeMarker = StrikeMarker(strike);
            nextTraffic = clock;
        }
        if (talking) release = clock + .24;
        bool duck = clock < release && strike is not { Stage: Phase.Ignition or Phase.InFlight }
            and not { Stage: Phase.Spent, Seconds: < 1.65f };
        float mix = Mathf.MoveToward(dialogueGain, duck ? .57f : 1, dt * (duck ? 2.8f : .55f));
        if (mix != dialogueGain) { dialogueGain = mix; ApplyLevel(); }
        StrikeSound(strike);
        ShellFlight();
        if (loadingTank != null && clock >= reloadAt)
        {
            if (loadingTank.Deployed) Cue("load", loadingTank.P, .125f, .76, 0);
            loadingTank = null;
        }
        foreach (var shot in world.Shots)
        {
            if (shot.Id <= lastShot) continue;
            lastShot = shot.Id;
            ShotSound(shot);
        }
        foreach (var death in deaths) Destruction(death.Victim, death.Crushed);
        deaths.Clear();
        WreckSounds();
        if (clock >= nextTraffic)
        {
            Survey(strike);
            nextTraffic = clock + .065;
        }
        Drive(beds["wheels"],dt,.123f,true);
        Drive(beds["tracks"],dt,.123f,true);
        Drive(beds["idle"],dt,.039f);
        Drive(beds["march"],dt,.077f);
        Drive(beds["blaze"],dt,.116f);
        Drive(beds["slew"],dt,.151f);
        Drive(beds["rollsoil"],dt,.075f);
        Drive(beds["rollgrass"],dt,.069f);
        Drive(beds["rollroad"],dt,.058f);
        Drive(beds["convoybass"],dt,.208f,fade:.17f);
        Drive(beds["convoyclank"],dt,.108f,fade:.122f);
    }
}
