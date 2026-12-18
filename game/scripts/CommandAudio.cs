using System;
using System.Collections.Generic;
using Godot;
using Greyhaven;
using Point = System.Drawing.PointF;

// Command acknowledgements, the player's economy and alerts use a separate bus.
// Nothing here advances the simulation or writes into the campaign save.
internal sealed class CommandAudio : IDisposable
{
    private const string Bus = "Command";
    private readonly BattlefieldView view;
    private readonly Dictionary<string, AudioStreamWav> clips =
        BattleAudio.LoadBank("command/", "generator", "pump", "mill", "drill");
    private readonly AudioStreamPlayer[] voices = new AudioStreamPlayer[10];
    private readonly Dictionary<string, double> until = new();
    private readonly Machine[] equipment;
    private readonly record struct UnitState(int Side, bool Seen, bool Volley, bool Unloading,
        bool Assembling, int Rank, Piece Carrier, bool Entrenched, bool BaseTransition);
    private Dictionary<Piece, UnitState> previous = new(), current = new();
    private Campaign world;
    private bool listening, resultShown, missile, missileReady, enabled;
    private bool powerLow, radar, satellite, stalled, allyPressed;
    private int goal, surrendered;
    private float lastVisual, lastTime;
    private readonly ConstructionJob[] ready = new ConstructionJob[2];
    private double nextReport, nextChapterAt, quietUntil;
    private static double Now => Time.GetTicksMsec() / 1000.0;
    internal int BusIndex => AudioServer.GetBusIndex(Bus);
    internal int ClipCount => clips.Count;
    internal int Requests { get; private set; }
    internal int PlayCount { get; private set; }
    internal bool HasPlayed(string name) => until.ContainsKey(name);

    internal CommandAudio(BattlefieldView view)
    {
        this.view = view;
        int bus = AudioServer.BusCount;
        AudioServer.AddBus();
        AudioServer.SetBusName(bus, Bus);
        AudioServer.AddBusEffect(bus, new AudioEffectHardLimiter { CeilingDb = -4 });
        for (int i = 0; i < voices.Length; ++i)
        {
            voices[i] = new AudioStreamPlayer { Bus = Bus };
            view.AddChild(voices[i]);
        }
        equipment = new Machine[4];
        int index = 0;
        foreach (string key in new[] { "generator", "pump", "mill", "drill" })
        {
            var player = new AudioStreamPlayer2D { Bus = Bus, Stream = clips[key],
                MaxDistance = 4096, Attenuation = .01f, PanningStrength = 1.4f };
            view.AddChild(player);
            equipment[index++] = new Machine(player);
        }
    }

    internal void SetVolume(int percent)
    {
        enabled = percent > 0;
        AudioServer.SetBusMute(BusIndex, !enabled);
        AudioServer.SetBusVolumeDb(BusIndex, Mathf.LinearToDb(Math.Max(.001f, percent / 100f)));
        if (!enabled) Reset();
    }

    internal void Reset()
    {
        Silence();
        world = null;
        resultShown = missile = missileReady = false;
        nextChapterAt = quietUntil = 0;
        until.Clear();
    }

    internal void Silence()
    {
        foreach (var voice in voices) voice.Stop();
        StopField();
        nextChapterAt = quietUntil = 0;
    }

    internal void StopField()
    {
        if (!listening) return;
        listening = false;
        previous.Clear();
        current.Clear();
        Array.Clear(ready);
        foreach (var m in equipment) m.Stop();
    }

    public void Dispose()
    {
        Reset();
        if (BusIndex > 0) AudioServer.RemoveBus(BusIndex);
        foreach (var clip in clips.Values) clip.Dispose();
    }

    // Two voices are reserved for warnings and results. Rapid selection changes,
    // batch orders and high simulation speeds must not displace these cues.
    internal void Play(string name, float gain = .18f, double gap = .075, bool priority = false)
    {
        Requests++;
        double now = Now;
        if (!enabled || gain < .008f || now < until.GetValueOrDefault(name)) return;
        int first = priority ? 0 : 2, end = priority ? 2 : voices.Length;
        int slot = first;
        for (int i = first; i < end; ++i)
        {
            if (!voices[i].Playing) { slot = i; break; }
            if (voices[i].GetPlaybackPosition() > voices[slot].GetPlaybackPosition()) slot = i;
        }
        var voice = voices[slot];
        voice.Stop();
        voice.Stream = clips[name];
        voice.VolumeDb = Mathf.LinearToDb(gain * (!priority && now < quietUntil ? .43f : 1));
        voice.Play();
        until[name] = now + gap;
        if (priority) quietUntil = now + voice.Stream.GetLength();
        PlayCount++;
    }

    private void Alert(string key, double gap, float gain = .29f) => Play(key, gain, gap, true);

    // Each machine type has a single bed, brought up only near a working facility.
    private sealed class Machine(AudioStreamPlayer2D player)
    {
        internal float Target, Pan, Level;
        internal void Offer(float volume, float x)
        {
            if (volume <= Target) return;
            Target = volume;
            Pan = x;
        }
        internal void Step(float dt, Vector2 center)
        {
            Level = Mathf.MoveToward(Level, Target, dt*.12f);
            if (Level <= .0001f) { if (player.Playing) player.Stop(); return; }
            player.VolumeDb = Mathf.LinearToDb(Level);
            var pos = center + new Vector2(Pan*center.X*.8f, 0);
            player.Position = player.Playing ? player.Position.Lerp(pos, Math.Min(1, dt*8)) : pos;
            if (!player.Playing) player.Play();
        }
        internal void Stop() { player.Stop(); Level = Target = 0; }
    }

    private float Local(Point point, out float pan)
    {
        var d = (view.Screen(point)-view.Area.GetCenter()) / (view.Area.Size*.5f);
        pan = Math.Clamp(d.X, -1, 1);
        return Mathf.SmoothStep(.45f, 1.7f, view.Zoom) * (1-Mathf.SmoothStep(.35f, 1.2f, d.Length()));
    }

    private int Objective() => world.Tutorial ? world.Lesson :
        world.Highland != null ? world.Highland.Stage*10 + world.Highland.Verified :
        world.RelayMission ? (int)(world.RelayProgress / (Campaign.RelayDuration/4)) :
        world.BasinOperation != null ? world.BasinOperation.Orders.Defeats.Count :
        world.ShimenMission ? 2-world.ShimenEnemies : world.RiverbendOperation?.Crossed == true ? 1 : 0;

    private void Survey(bool baseline)
    {
        foreach (var m in equipment) m.Target = 0;
        bool baseHit = false, truckHit = false, contact = false, salvo = false, waiting = false;
        bool hasRadar = false, delivered = false;
        foreach (var p in world.Units)
        {
            bool own = p.Side == 0;
            bool enemy = p.Deployed && world.AreHostile(0, p.Side);
            bool seen = enemy && !p.T.IsWall && world.Visible(p);
            bool volley = enemy && p.T.Key == FactionVehicles.RocketCarrier && p.BurstWeapon != null && p.BurstRemaining > 0 &&
                world.Explored(0, p.BurstPoint);
            bool known = previous.TryGetValue(p, out var old);
            bool drilling = own && p.Deployed && p.Mining && p.Patch != null && !p.Returning &&
                p.Path.Count == 0 && p.Unload <= 0 && p.Cargo > 0;
            current[p] = new(p.Side, seen, volley, p.Unload > 0, p.Ready < 1, p.Rank, p.Carrier,
                p.Entrenched, p.BaseTransition);
            if (!baseline)
            {
                if (old.Side != 0 && known && own && p.T.Building && p.Alive) Play("captured", .23f, .8);
                if (known && old.Side == 0 && !own && p.Alive && p.T.Building) baseHit = true;
                if (seen && !old.Seen && !world.GlobalVision && !world.SatelliteOnline(0) &&
                    !p.T.Building && world.Armed(p)) contact = true;
                if (volley && !old.Volley)
                    foreach (var friend in world.Units)
                        if (friend.Side == 0 && friend.Alive && friend.Carrier == null &&
                            Campaign.Dist(Campaign.TargetPoint(p.BurstPoint,friend),p.BurstPoint) < p.BurstWeapon.Spread)
                        { salvo = true; break; }
                if (own && p.HitAt > lastVisual)
                {
                    baseHit |= p.T.Building && !p.T.IsWall;
                    truckHit |= p.T.Key == "miner";
                }
            }
            if (!own || !p.Alive) continue;
            if (p.Deployed)
            {
                hasRadar |= p.T.Key is "radar" or "satellite";
                waiting |= !p.ProductionPaused && p.Queue.TryPeek(out var queued) && p.WorkPaid < queued.Price;
                int machine = p.T.Key switch { "power" => 0, "oilwell" => 1,
                    "refinery" when p.Door > 0 => 2, _ when drilling => 3, _ => -1 };
                if (machine >= 0)
                {
                    float volume = Local(p.P, out float pan);
                    equipment[machine].Offer(volume*(machine == 0 ? .050f : .089f), pan);
                }
            }
            if (baseline) continue;
            if (p.T.Building && p.CompletedAt > lastVisual) Play("built", .24f, .62);
            if (known && p.BaseTransition && !old.BaseTransition && !p.Selling)
                Play(p.Packing > 0 ? "retract" : "extend", .46f*Local(p.P,out _), .8);
            else if (p.T.Building && p.Ready < 1 && !old.Assembling && !p.BaseTransition)
                Play("construct", .37f*Local(p.P,out _), .38);
            if (p.ReceiptAt > lastTime && p.LastReceipt > 0) delivered = true;
            if (p.Unload > 0 && !old.Unloading) Play("unload", .29f*Local(p.P,out _), .7);
            if (p.RepairAt > lastVisual)
            {
                bool mobile = world.RepairVehicle(p);
                var site = mobile ? p.RepairPoint : p.P;
                Play(mobile || p.Repairing ? "weld" : "tools", .31f*Local(site,out _), 1.25);
            }
            if (!known && (p.Rollout > 0 || p == world.LastReady))
                Play(p.T.Foot ? "trained" : "rollout", p.T.Foot ? .16f : .27f, .68);
            if (known && p.Rank > old.Rank) Play("rank", .16f, 2.8);
            if (known && p.Carrier != old.Carrier)
            {
                var carrier = p.Carrier ?? old.Carrier;
                string action = carrier.T.Building
                    ? (p.Carrier == null ? "leave" : "enter")
                    : (p.Carrier == null ? "disembark" : "board");
                if (carrier.Alive) Play(action, .34f*Local(carrier.P,out _), .42);
            }
            else if (known && p.T.DeployableFoot && p.Deployed && p.Entrenched != old.Entrenched)
                Play(p.Entrenched ? "sandbag" : "stow", .33f*Local(p.P,out _), .45);
        }
        (previous,current) = (current,previous);
        current.Clear();
        for (int i = 0; i < 2; ++i)
        {
            var job = world.Construction(0,i);
            if (job is { Paused:false, Ready:false } && job.Paid < job.Type.Price) waiting = true;
            if (!baseline && job?.Ready == true && job != ready[i]) Play("ready", .22f, .5);
            ready[i] = job?.Ready == true ? job : null;
        }
        bool shortfall = world.Power(0) < 0;
        bool online = world.GlobalVision || hasRadar && !shortfall;
        bool watching = world.SatelliteOnline(0);
        bool broke = waiting && world.Funds[0] <= 0;
        bool pressure = world.ShimenMission && world.ShimenUnderPressure;
        int nowGoal = Objective(), flags = 0;
        for (int side = 1; side < world.FactionCount; side++)
            if (world.HasSurrendered(side) && world.AreHostile(0,side)) flags |= 1 << side;
        if (!baseline)
        {
            if (salvo) Alert("salvo", 3.6, .28f);
            if (baseHit || pressure && !allyPressed) Alert("base", 13);
            if (truckHit) Alert("miner", 12);
            if (contact && Now >= quietUntil) Play("contact", .15f, 14);
            if (shortfall && !powerLow) Play("lowpower", .24f, 9);
            if (broke && !stalled) Play("poor", .21f, 12);
            if (watching && !satellite) Play("satellite", .2f, 4);
            else if (online != radar && (!shortfall || powerLow)) Play(online ? "online" : "offline", .17f, 3);
            if (delivered) Play("funds", .09f, 5);
            if ((flags & ~surrendered) != 0) Play("withdraw", .21f, 1);
            else if (nowGoal > goal) Play("objective", .17f, 1);
        }
        goal = nowGoal;
        surrendered = flags;
        allyPressed = pressure;
        powerLow = shortfall;
        radar = online;
        satellite = watching;
        stalled = broke;
        lastTime = world.Time;
        lastVisual = world.VisualTime;
    }

    internal void Update(Campaign mission, float dt, bool field, bool incoming, bool finished, bool next, bool scored = false)
    {
        if (!enabled) return;
        if (mission != world)
        {
            Reset();
            world = mission;
            missileReady = mission.HeavySupport?.Stage == BasinHeavySupport.Phase.Ready;
        }
        if (finished && !resultShown)
        {
            StopField();
            resultShown = true;
            if (!scored) Alert(world.Won ? "victory" : "defeat", 1, .35f);
            if (world.Won && next) nextChapterAt = Now + 1.94;
        }
        if (nextChapterAt > 0 && Now >= nextChapterAt)
        {
            nextChapterAt = 0;
            Play("next", .15f);
        }
        if (incoming && !missile) Alert("warning", 4, .32f);
        missile = incoming;
        bool armed = mission.HeavySupport?.Stage == BasinHeavySupport.Phase.Ready;
        if (armed && !missileReady) Play("armed", .23f, 2);
        missileReady = armed;
        if (!field)
        {
            if (listening)
            {
                if (mission.Won && !finished) Play("complete", .205f);
                StopField();
            }
            return;
        }
        nextReport -= dt;
        if (!listening || nextReport <= 0)
        {
            Survey(!listening);
            listening = true;
            nextReport = .064;
        }
        var center = view.GetViewportRect().GetCenter();
        foreach (var m in equipment) m.Step(dt, center);
    }
}
