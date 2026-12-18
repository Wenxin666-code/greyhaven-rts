using Godot;
using Greyhaven;
using System;
using System.Collections.Generic;
using System.IO;

// All stems run on one audio transport. Gameplay only changes the mix. Timers
// below are in real seconds, including when the player changes simulation speed.
internal sealed class CampaignMusic : IDisposable
{
    internal enum Cue { Silence, J1, Menu, Briefing, Field, Victory, Defeat, Epilogue, Credits }
    private const string Bus = "Music";
    private readonly Dictionary<string, AudioStreamOggVorbis> clips = new();
    private readonly AudioStreamSynchronized score = new() { StreamCount = 4 };
    private readonly AudioStreamPlayer[] decks = new AudioStreamPlayer[2];
    private readonly float[] gains = new float[2];
    private readonly float[] mix = [1,0,0,0];
    private int current;
    private bool suspended, heardCredits;
    private float survey, contactHold, assaultHold, dialogueGain = 1;
    private Campaign campaign;

    internal Cue Current { get; private set; }
    internal int BusIndex => AudioServer.GetBusIndex(Bus);
    internal bool Enabled { get; private set; }
    internal int ClipCount => clips.Count;
    internal float Layer(int i) => mix[i];
    internal float Position => decks[current].GetPlaybackPosition();
    internal int Starts { get; private set; }

    internal CampaignMusic(Node parent)
    {
        var assembly = typeof(CampaignMusic).Assembly;
        foreach (string path in assembly.GetManifestResourceNames())
        {
            if (!path.StartsWith("music/", StringComparison.Ordinal)) continue;
            using var resource = assembly.GetManifestResourceStream(path);
            var bytes = new byte[resource.Length];
            resource.ReadExactly(bytes);
            string name = Path.GetFileNameWithoutExtension(path);
            var stream = AudioStreamOggVorbis.LoadFromBuffer(bytes) ?? throw new InvalidDataException(path);
            stream.Loop = name is "menu" or "briefing" or "watch" or "engage" or "assault" or "summit";
            clips.Add(name, stream);
        }
        int i = 0;
        foreach (string name in new[] { "watch", "engage", "assault", "summit" })
        {
            var stem = clips[name];
            if (Math.Abs(stem.GetLength() - 230.4) > .01) throw new InvalidDataException(name);
            stem.Bpm = 100;
            stem.BeatCount = 384;
            score.SetSyncStream(i, stem);
            score.SetSyncStreamVolume(i, Db(mix[i]));
            i++;
        }
        int bus = AudioServer.BusCount;
        AudioServer.AddBus();
        AudioServer.SetBusName(bus, Bus);
        AudioServer.AddBusEffect(bus, new AudioEffectHardLimiter { CeilingDb = -6 });
        for (i = 0; i < decks.Length; i++)
        {
            decks[i] = new AudioStreamPlayer { Bus = Bus };
            parent.AddChild(decks[i]);
        }
        Enabled = true;
    }

    private static float Db(float gain) => Mathf.LinearToDb(Math.Max(.00001f, gain));

    internal void SetVolume(int percent)
    {
        Enabled = percent > 0;
        AudioServer.SetBusVolumeDb(BusIndex, Db(percent / 100f));
        AudioServer.SetBusMute(BusIndex, !Enabled || suspended);
        if (!Enabled) Stop();
    }

    internal void Suspend(bool pause)
    {
        if (suspended == pause) return;
        suspended = pause;
        AudioServer.SetBusMute(BusIndex, !Enabled || pause);
        foreach (var deck in decks) deck.StreamPaused = pause;
    }

    internal void Stop()
    {
        foreach (var deck in decks) deck.Stop();
        Array.Clear(gains);
        Current = Cue.Silence;
    }

    public void Dispose()
    {
        Stop();
        foreach (var deck in decks)
        {
            deck.Stream = null;
            deck.QueueFree();
        }
        if (BusIndex > 0) AudioServer.RemoveBus(BusIndex);
        score.Dispose();
        foreach (var clip in clips.Values) clip.Dispose();
    }

    internal void Signature()
    {
        if (!Enabled || suspended) return;
        Transition(Cue.J1, 0);
        Level(current,.68f);
    }

    internal void Front(bool briefing, float dt)
    {
        campaign = null;
        if (Enabled && !suspended) Blend(briefing ? Cue.Briefing : Cue.Menu, dt, false);
    }

    private void Level(int index, float value)
    {
        gains[index] = value;
        decks[index].VolumeDb = Db(value);
    }

    private void Transition(Cue next, float offset)
    {
        if (Current == next) return;
        Current = next;
        current = 1-current;
        var deck = decks[current];
        deck.Stop();
        Level(current,0);
        if (next == Cue.Silence) return;
        deck.Stream = next == Cue.Field ? score : clips[next.ToString().ToLowerInvariant()];
        deck.Play(offset);
        Starts++;
    }

    private void Blend(Cue cue, float dt, bool speaking, float offset = 0, bool foregroundEffect = false)
    {
        Transition(cue, offset);
        int old = 1-current;
        if (gains[old] > 0)
        {
            Level(old, Mathf.MoveToward(gains[old],0,dt*(cue is Cue.Victory or Cue.Defeat ? 1.4f : .54f)));
            if (gains[old] == 0) decks[old].Stop();
        }
        if (cue == Cue.Silence) return;
        float target = cue switch
        {
            Cue.Field => .49f,
            Cue.Briefing => .59f,
            Cue.Epilogue => .55f,
            Cue.Menu => .69f,
            _ => .64f
        };
        dialogueGain = Mathf.MoveToward(dialogueGain, speaking ? .61f : 1, dt*(speaking ? 1.42f : .38f));
        if (foregroundEffect) target = 0;
        Level(current, Mathf.MoveToward(gains[current], target*dialogueGain, dt*(cue == Cue.Field ? .45f : .88f)));
        // Seek only timed films. A single-line skip or a saved epilogue can
        // jump across multiple bars without changing the selected track.
        if (cue is Cue.Epilogue or Cue.Credits && decks[current].Playing && Math.Abs(Position-offset) > .85f)
            decks[current].Seek(offset);
    }

    // Count distinct combatants, not projectile instances. Repeated volleys
    // and high simulation speeds must not multiply one tank into an army.
    private static int Pressure(Campaign w)
    {
        float since = w.VisualTime - 3*MatchTempo.DefaultRate;
        int pressure = 0;
        foreach (var p in w.Units)
        {
            if (p.Side < 0) continue;
            bool ours = w.AreAllies(0,p.Side);
            if (!ours && (p.Target == null || !w.AreAllies(0,p.Target.Side) || !w.Visible(p))) continue;
            bool hit = ours && p.HitAt > since;
            if (!hit && p.FiredAt <= since) continue;
            pressure += hit && p.T.Building && !p.T.IsWall ? 6 :
                p.T.Key is "tank" or "arty" or "grand" or FactionVehicles.RocketCarrier ? 3 : 1;
            if (pressure >= 18) break;
        }
        return pressure;
    }

    private void LayerTo(int index, float target, float dt)
    {
        float level = Mathf.MoveToward(mix[index], target, dt*(mix[index] < target ? .54f : .24f));
        if (level == mix[index]) return;
        mix[index] = level;
        score.SetSyncStreamVolume(index, Db(level));
    }

    private void Field(Campaign world, ChapterSequence scene, float dt, bool speaking)
    {
        var hill = scene as HighlandSequence;
        bool combat = !scene.Opening && !scene.Departing && !world.Won && !world.Lost;
        bool missile = hill?.Striking == true || world.HeavySupport?.Stage is
            BasinHeavySupport.Phase.Ignition or BasinHeavySupport.Phase.InFlight;
        if (!combat)
        {
            contactHold = assaultHold = survey = 0;
        }
        else if ((survey -= dt) <= 0)
        {
            survey = .2f;
            int count = Pressure(world);
            if (count >= 3) contactHold = 8;
            if (count >= 18) assaultHold = 5;
        }
        bool lastStand = combat && hill != null && world.Highland.Seconds is
            >= HighlandOperation.Broadcast and < HighlandOperation.PublicChannel;
        bool ceasefire = hill != null && world.Highland.Seconds >= HighlandOperation.StandDownTimes[1].Listen;
        bool heavy = !ceasefire && (assaultHold > 0 || missile);
        bool engaged = !ceasefire && (heavy || contactHold > 0 || lastStand);
        contactHold -= dt;
        assaultHold -= dt;
        LayerTo(0, heavy ? .52f : engaged ? .72f : 1, dt);
        LayerTo(1, engaged ? .92f : 0, dt);
        LayerTo(2, heavy ? .89f : 0, dt);
        LayerTo(3, hill != null && (heavy || lastStand) ? .81f : 0, dt);
        int chapter = scene switch
        {
            RiverbendSequence => 1, BasinSequence => 2, RelaySequence => 3,
            ShimenSequence => 4, HighlandSequence => 5, _ => 0
        };
        // Leave a gap for the first gust at nightfall, and for the strike itself.
        bool drop = hill is { Opening:true, Elapsed: >= HighlandSequence.NightAt-1 and < HighlandSequence.NightAt+1 }
            or { Striking:true, Elapsed: >= HighlandSequence.ImpactAt-1 and < HighlandSequence.ImpactAt+1.7f };
        Blend(Cue.Field, dt, speaking, chapter*38.4f, drop);
    }

    internal void Update(Campaign world, ChapterSequence scene, float dt, bool talking)
    {
        if (!Enabled || suspended) return;
        if (campaign != world)
        {
            if (Current == Cue.Field) Stop();
            campaign = world;
            heardCredits = false;
            survey = contactHold = assaultHold = 0;
            for (int i=0;i<4;i++) LayerTo(i, i==0 ? 1 : 0, 5);
        }
        if (scene.ResultReady || world.Lost && world.OutcomeReady)
        {
            Blend(heardCredits ? Cue.Silence : world.Won ? Cue.Victory : Cue.Defeat, dt, false);
            return;
        }
        if (scene is HighlandSequence { Departing: true, Elapsed: >= 0 } hill)
        {
            if (hill.Credits)
            {
                heardCredits = true;
                Blend(Cue.Credits, dt, false, hill.Elapsed-HighlandSequence.ThanksAt);
            }
            else if (hill.Elapsed >= HighlandSequence.FadeOut) Blend(Cue.Silence, dt, false);
            else Blend(Cue.Epilogue, dt, talking, hill.Elapsed);
            return;
        }
        Field(world, scene, dt, talking);
    }
}
