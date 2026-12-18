using Greyhaven;
using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

public partial class HarborGame
{
    private void VerifyDeployedRange()
    {
        var drill=Campaign.OpenHighland();
        var pos=RiverbendMap.Ridge(-18,75);
        var soldier=drill.Spawn("squad",0,pos.X,pos.Y);
        float range=Campaign.Tile*5;
        var tank=drill.Spawn("tank",1,pos.X+range,pos.Y);
        // Hold the tank in place without revealing the terrain or naming a target.
        drill.Highland.Column[tank]=new HighlandOperation.Member {
            Left=true, Side=1, Unit=tank, Model="tank", ReleaseAt=900
        };
        drill.ToggleInfantry(soldier);
        for(int i=0;i<60;i++)drill.Tick((float)MatchTempo.Step);
        Expect(soldier.Entrenched && drill.CombatRange(soldier)==range,"Deployed rifle range stays at five cells");
        System.Drawing.PointF boundary=tank.P;
        for(int i=0;i<360;i++)
        {
            float angle=MathF.PI*i/180;
            tank.P=new(pos.X+range*MathF.Cos(angle),pos.Y+range*MathF.Sin(angle));
            Expect(drill.VisibleTo(0,tank) && drill.CanShootAt(soldier,tank),
                "A contact on the edge of range is visible and targetable in every direction");
            if(Campaign.Dist(pos,tank.P)>range)boundary=tank.P;
        }
        tank.P=boundary;
        drill.Halt(soldier);
        soldier.Entrenched=true;
        soldier.Stance=1;
        soldier.Cool=tank.Cool=0;
        tank.Target=null;
        float hp=tank.Hp;
        for(int i=0;i<90;i++)drill.Tick((float)MatchTempo.Step);
        Expect(tank.Hp<hp && soldier.Target==tank && tank.FiredAt>=0,
            "Deployed riflemen exchange fire at five cells without a manual order");
        tank.P=new(pos.X+range+Campaign.Tile*.01f,pos.Y);
        Expect(!drill.CanShootAt(soldier,tank),"The fog fix does not extend weapon reach");
        for(int i=0;i<30;i++)drill.Tick((float)MatchTempo.Step);
        Expect(soldier.Target==null,"Out-of-range return fire cannot keep a deployed rifleman locked");
    }

    // Exercise player commands only. The same oil income, build queues, fog,
    // and pathfinding apply as in a played match.
    private static void ReinforceHighland(Campaign battle,int i,ref int planned)
    {
        var h=battle.Highland;
        if(battle.Live(0).Count(p=>p.T.Key=="factory")<3)
        {
            var job=battle.Construction(0,0);
            if(job==null)battle.StartConstruction(Campaign.Info(battle.Power(0)<45?"power":"factory"),0);
            else if(job.Ready)
            {
                var center=RiverbendMap.Ridge(10,-11);
                var lots=from u in Enumerable.Range(-15,31) from v in Enumerable.Range(-18,25)
                         let site=RiverbendMap.Ridge(u,v) orderby Campaign.Dist(site,center) select site;
                foreach(var site in lots)
                    if(battle.Build(job.Type,site))break;
            }
        }
        foreach(var structure in h.Guns.Append(h.Tower))
            if(structure.Alive && !structure.Repairing && structure.Hp<structure.T.Hp)
                battle.ToggleRepair(structure);
        if(battle.VehicleQueue(0)?.Queue.Count<3)
            Expect(battle.Train(Campaign.Info(planned++%2==0 ? "arty" : "tank"),0,null),"Factory queue");
        if(battle.InfantryQueue(0)?.Queue.Count<3)
            Expect(battle.Train(Campaign.Info("at"),0,null),"Barracks queue");
        if(i%600==0)
        {
            foreach(var u in battle.Live(0).Where(p=>(p.T.Key is "tank" or "at" or "arty") &&
                RiverbendMap.RidgeUV(p.P).Y<6 && p.Path.Count==0))
            {
                int side=u.Id%2==0 ? -1 : 1;
                battle.Move(u,RiverbendMap.Ridge(side*(6+u.Id/2%5),
                    (u.T.Key=="arty" ? 7 : 11)+(u.Id%7)*1.36f),true);
            }
        }
        if(i%1800==0)
        {
            // Send a mobile section to intercept a spotted battery or a flanking platoon.
            var contact=battle.Live(0).Count(p=>p.T.Key=="tank")<6 ? null :
                battle.Units.Where(p=>p.Side>0 && p.Deployed && !h.Ceasefire(p.Side) && battle.VisibleTo(0,p)
                    && !p.T.Building && Campaign.Dist(p.P,h.Tower.P)<40*Campaign.Tile)
                    .OrderByDescending(p=>p.T.Key=="arty").ThenBy(p=>Campaign.Dist(p.P,h.Tower.P)).FirstOrDefault();
            if(contact!=null)
            {
                var intercept=RiverbendMap.RidgeUV(contact.P);
                foreach(var p in battle.Live(0).Where(p=>(p.T.Key is "tank" or "arty") &&
                    p.Target==null && p.Path.Count==0).OrderBy(p=>Campaign.Dist(p.P,contact.P)).Take(8))
                {
                    float scale=p.T.Key=="arty"?.75f:.93f;
                    battle.Move(p,RiverbendMap.Ridge(intercept.X*scale+p.Id%5-2,intercept.Y*scale+p.Id%3-1),true);
                }
            }
        }
    }

    private static void VerifyHighlandShots()
    {
        static System.Drawing.PointF Cell(int x,int y)=>new((x+.5f)*Campaign.Tile,(y+.5f)*Campaign.Tile);
        var drill=Campaign.OpenHighland();
        var high=Cell(71,108);
        var low=Cell(68,108);
        var tank=drill.Spawn("tank",0,high.X,high.Y);
        var enemy=drill.Spawn("tank",1,low.X,low.Y);
        drill.Highland.Column[enemy]=new HighlandOperation.Member{
            Unit=enemy,Model="tank",Side=1,Left=true,ReleaseAt=900
        };
        Expect(drill.GroundHeight(high)-drill.GroundHeight(low)>1.01f &&
            drill.CanShootAt(tank,enemy) && drill.CanShootAt(enemy,tank),
            "A continuous three-cell slope admits fire uphill and downhill");
        for(int i=0;i<120;i++)drill.Tick((float)MatchTempo.Step);
        Expect(tank.Hp<tank.T.Hp && enemy.Hp<enemy.T.Hp && tank.Target==enemy,
            "Both tanks acquire and exchange fire on the slope");

        var gun=drill.Spawn("arty",0,high.X,high.Y);
        tank.P=gun.P=Cell(150,85);
        enemy.P=Cell(149,89);
        Expect(!drill.CanShootAt(tank,enemy) && !drill.CanShootAt(enemy,tank) && drill.CanShootAt(gun,enemy),
            "A low crest blocks direct shots but the shell arc clears it");
        tank.P=gun.P=Cell(167,72);
        enemy.P=Cell(163,75);
        Expect(!drill.CanShootAt(tank,enemy) && !drill.CanShootAt(gun,enemy),
            "The high rock face blocks even the artillery arc");

        var march=Campaign.OpenHighland();
        var road=march.River.HillRoad;
        var start=road.Sample(120,-.865f);
        var goal=road.Sample(124,-.865f);
        var lead=march.Spawn("tank",2,start.X,start.Y);
        march.Spawn("tank",0,goal.X,goal.Y);
        march.Highland.Column[lead]=new HighlandOperation.Member{
            Unit=lead,Model="tank",Side=2,Left=true,Wave=1,Moved=120,Slot=HighlandOperation.Member.FormationBase
        };
        var previous=lead.P;
        for(int i=0;i<120 && lead.FiredAt<0;i++)
        {
            previous=lead.P;
            march.Tick((float)MatchTempo.Step);
        }
        Expect(lead.FiredAt>=0 && lead.P!=previous && Campaign.Dist(lead.P,goal)<Campaign.Dist(start,goal),
            "An assault tank advances during its firing tick");
    }

    private void VerifyHighlandDefense()
    {
        VerifyDeployedRange();
        VerifyHighlandShots();
        // In the old bend the green radar sits on the lip of a ridge. A
        // range-only endpoint there used to leave the tank facing a cliff.
        foreach (var flank in new[] { Campaign.OpenNorthBend(), Campaign.OpenHighland() })
        {
            for (int i=0; i<71*60; ++i) flank.Tick((float)MatchTempo.Step);
            var radar = flank.Live(2).Single(p => p.T.Key == "radar");
            var uv = RiverbendMap.RidgeUV(radar.P);
            var spot = RiverbendMap.Ridge(uv.X-4,uv.Y+2);
            var gunner = flank.Spawn("tank",0,spot.X,spot.Y);
            for (int i=0; i<60 && !flank.VisibleTo(0,radar); ++i) flank.Tick((float)MatchTempo.Step);
            Expect(flank.VisibleTo(0,radar),"Reconnaissance reveals the green radar");
            float hp = radar.Hp;
            flank.Attack(gunner,radar);
            for (int i=0; i<30*60 && radar.Hp>=hp; ++i) flank.Tick((float)MatchTempo.Step);
            Expect(radar.Hp<hp,"An ordered attack on the green radar can find a clear firing position");
        }
        var traffic = Campaign.OpenHighland();
        for(int i=0;i<101*60;i++) traffic.Tick((float)MatchTempo.Step);
        var tanks=traffic.Highland.Orders.Where(m=>m.Left && m.Model=="tank" && m.Unit.Deployed).ToArray();
        var front=tanks.MaxBy(m=>m.Moved);
        var behind=tanks.Where(m=>m.Moved<front.Moved).ToArray();
        var stopped=front.Unit.P;
        front.ReleaseAt=300;
        for(int i=0;i<29*60;i++) traffic.Tick((float)MatchTempo.Step);
        Expect(front.Unit.P==stopped && behind.Length>=2 && behind.All(m=>m.Moved>front.Moved),
            "Other tanks can go around a stopped vehicle on the first bend");

        var impact = Campaign.OpenHighland();
        foreach (var (key,gate,basePoint) in new[] {
            ("tank",RiverbendMap.Ridge(-7,10),RiverbendMap.Ridge(-6,74)),
            ("squad",RiverbendMap.Ridge(8,10),RiverbendMap.Ridge(2,76)) })
        {
            var mover = impact.Spawn(key,0,gate.X,gate.Y);
            Expect(impact.Route(mover,basePoint), $"{key} can descend from the summit");
            mover.P = basePoint;
            mover.Path.Clear();
            Expect(impact.Route(mover,gate), $"{key} can return through the gate");
        }
        var center = impact.Highland.Guns[2].P;
        var victim = impact.Spawn("tank",0,center.X+BasinHeavySupport.OuterRadius-1,center.Y);
        var enemy = impact.Spawn("squad",2,center.X-5*Campaign.Tile,center.Y);
        var outside = impact.Spawn("tank",0,center.X+BasinHeavySupport.OuterRadius+1,center.Y);
        impact.Highland.ResolveStrike(impact);
        Expect(!victim.Alive && !enemy.Alive && outside.Alive, "Both sides follow the displayed strike radius");
        outside.P = center;
        impact.Highland.ResolveStrike(impact);
        Expect(outside.Alive, "Resuming a resolved impact never repeats damage");

        // Exercise the full clock without time jumps, removed waves or bonus funds.
        var progressDir = System.Environment.GetEnvironmentVariable("GREYHAVEN_CAPTURE_DIR");
        foreach (bool reinforce in new[] { false, true })
        {
            var battle = Campaign.OpenHighland();
            var h = battle.Highland;
            for (int i = 0; i < 3; ++i)
            {
                var p = h.Guns[i].P;
                Expect(Math.Abs(Campaign.Dist(p, h.Tower.P) / Campaign.Tile - 20) < .01f &&
                    Math.Abs(Campaign.Dist(p, h.Guns[(i+1)%3].P) / Campaign.Tile - 20*MathF.Sqrt(3)) < .01f,
                    "Three summit positions are a regular triangle");
            }
            Expect(!battle.Units.Any(o=>o.Side>0 && battle.Visible(o)) && !battle.Ore.Any(p=>battle.Explored(0,p.P)),
                "Camps and mines are concealed at handoff");
            for (int row=0; row<battle.MapFogRows; row++)
            for (int col=0; col<battle.MapFogCols; col++)
            {
                var point = new System.Drawing.PointF(battle.FogOriginX+(col+.5f)*Campaign.FogSize,
                    battle.FogOriginY+(row+.5f)*Campaign.FogSize);
                bool covered = false;
                foreach (var gun in h.Guns)
                    if (Campaign.Dist(gun.P,point)<=battle.CombatRange(gun)) { covered=true; break; }
                if (covered != battle.Seen(0,col,row))
                    throw new InvalidOperationException($"Unexpected initial vision at {point}");
            }
            for (float d = 0; d < battle.River.HillRoad.Length; d += .4f)
                foreach (float offset in new[] { -5.9f, -.89f, .66f, 1.79f, 5.9f })
                {
                    var p = battle.River.HillRoad.Sample(d, offset);
                    var cell = battle.River.At((int)(p.X/Campaign.Tile), (int)(p.Y/Campaign.Tile));
                    Expect(!cell.Cliff && !cell.Tree && !cell.Railroad, "The road and the gentle slopes on either side stay open");
                }
            if (!reinforce)
            {
                var yard = RiverbendMap.Shimen();
                var exit = new RiverbendMap.Grade(yard.ShimenConvoyRoute);
                var origin = yard.ShimenWorld(249, -21);
                for (int truck = 0; truck < 8; truck++)
                {
                    float d = RiverbendMap.FreightTravel(24, truck) / Campaign.Tile;
                    var p = exit.Sample(d);
                    var translated = new System.Drawing.PointF(p.X - origin.X + battle.River.RidgeSeam.X,
                        p.Y - origin.Y + battle.River.RidgeSeam.Y);
                    Expect(Campaign.Dist(translated, battle.River.HillApproach.Sample(d)) < .1f * Campaign.Tile,
                        $"Truck {truck} crosses from the Shimen closing frame into the same lane on the highland");
                }
            }
            foreach (var road in new[] {battle.River.HillApproach, battle.River.WestGate, battle.River.EastGate})
                for (float d=0; d<road.Length; d+=.18f)
                {
                    var at=road.Sample(d);
                    var cell=battle.River.At((int)MathF.Floor(at.X/Campaign.Tile),(int)MathF.Floor(at.Y/Campaign.Tile));
                    Expect(cell is { Ground:RiverbendMap.Surface.Road or RiverbendMap.Surface.Ramp, Tree:false, Cliff:false },
                        $"Continuous freight lane through the crossing at {at}");
                }
            bool firedBeforeStrike = false;
            bool reachedNorth = false, enteredFromFlank = false;
            int planned=0;
            var openedFire=new HashSet<HighlandOperation.Member>();
            var contacts=new Queue<(int Frame,string Model)>();
            int mixedPeak=0;
            var column=h.Orders.Where(m=>m.Wave==1 && m.Model=="tank").ToArray();
            int travelFrames=0,stoppedFrames=0;
            for (int i = 0; i < HighlandOperation.Duration*60 && !battle.Lost && !battle.Won; ++i)
            {
                if (i % (60 * 60) == 0 && !string.IsNullOrEmpty(progressDir))
                    System.IO.File.WriteAllText(System.IO.Path.Combine(progressDir, "defense-progress.txt"),
                        $"Reinforcement={reinforce}, minute {i / 3600} of {HighlandOperation.Duration / 60}");
                if (i%60==0)
                    foreach (var wing in h.Orders.Where(o=>o.Flanking && !o.Returning && o.Unit.Deployed))
                    {
                        var at = RiverbendMap.RidgeUV(wing.Unit.P);
                        reachedNorth |= at.Y < -22;
                        enteredFromFlank |= wing.InCourt && at.Y < -4 && at.X > 0;
                    }
                if(reinforce && i%300==0)ReinforceHighland(battle,i,ref planned);
                if(reinforce && i%60==0)
                {
                    // Count first shots at the front, not units still driving or training.
                    while(contacts.Count>0 && contacts.Peek().Frame<=i-600)contacts.Dequeue();
                    foreach(var member in h.Orders)
                        if(member.Left && member.Model is ("tank" or "arty") && member.Unit.FiredAt>=0 && openedFire.Add(member))
                            contacts.Enqueue((i,member.Model));
                    int guns=contacts.Count(c=>c.Model=="arty");
                    if(guns>=2 && contacts.Count-guns>=3)mixedPeak=Math.Max(mixedPeak,contacts.Count);
                }
                if (i < HighlandOperation.StrikeAt*60 && h.FirstVolleys!=0) firedBeforeStrike=true;
                // An undefended gate may fall before the cutaway. Compare the
                // surviving sites on the two frames bracketing the event.
                var beforeStrike = h.Frames == HighlandOperation.StrikeAt*60-1
                    ? h.Guns.Select(g => g.Alive).ToArray() : null;
                battle.Tick((float)MatchTempo.Step);
                if(i>=220*60 && i<435*60)
                    foreach(var m in column)
                        if(m.Left && m.Moved>=12 && m.Moved<210 && m.Unit.Deployed && m.Unit.Target==null)
                        {
                            travelFrames++;
                            if(m.Unit.MovedAt!=battle.VisualTime)stoppedFrames++;
                        }
                if (i == HighlandOperation.AssaultAt[1]*60-1)
                {
                    var north = h.Guns[0];
                    Expect(north.FiredAt >= 0 &&
                        RiverbendMap.RidgeUV(north.LastFirePoint).Y < RiverbendMap.RidgeUV(north.P).Y,
                        "The north emplacement engages the first wave on the north bend");
                }
                if (i == 70*60)
                    Expect(Enumerable.Range(1,5).All(side => battle.OreReceipts[side]>0 &&
                        battle.Live(side).Any(p=>p.T.Key=="barracks") && battle.Live(side).Any(p=>p.T.Key=="radar")),
                        "All five camps mine and build up before the first wave");
                if (beforeStrike != null)
                {
                    int site = Array.LastIndexOf(beforeStrike, true);
                    Expect(h.StrikeResolved && h.StrikeSite == site, "The cutaway selects a surviving position");
                    if (reinforce)
                        Expect(site == 2 && beforeStrike.All(alive => alive), "Reinforcements hold all three sites until the cutaway");
                    if (site >= 0) beforeStrike[site] = false;
                    Expect(h.Guns.Select(g => g.Alive).SequenceEqual(beforeStrike),
                        "Only the selected emplacement falls during the cutaway");
                }
            }
            Expect(firedBeforeStrike, "The battle reaches the summit before the cutaway");
            Expect(travelFrames>6000 && stoppedFrames<travelFrames*.05f,
                "Main-road tanks spend less than five percent of the unopposed climb stopped");
            if (reinforce)
                Expect(reachedNorth && enteredFromFlank && Enumerable.Range(1,5).All(side =>
                    h.Orders.Any(o=>o.Side==side && o.Flanking) &&
                    h.Orders.Any(o=>o.Side==side && !o.Flanking && o.Left)),
                    "Every camp feeds both the road and the northern approach, with real arrivals on the east shoulder");
            if (!reinforce)
                Expect(h.FirstVolleys == 7 && h.Orders.Any(o => o.InCourt), "All three emplacements and the inner court see action");
            if (reinforce)
            {
                var main=h.Orders.Where(m=>m.Left && m.Wave==HighlandOperation.MainPush).ToArray();
                Expect(main.Count(m=>m.Model=="tank")==35 && main.Count(m=>m.Model=="arty")==15 &&
                    main.Select(m=>m.Side).Distinct().Count()==5 && mixedPeak>=10,
                    "All camps contribute to a massed assault and tanks and artillery reach combat together");
                Expect(h.Orders.Any(o=>o.Left && o.ReleaseAt>=HighlandOperation.PublicChannel) &&
                    h.Orders.All(o=>!o.Left || o.ReleaseAt<HighlandOperation.StandDownTimes[o.Side].Listen),
                    "Reserves continue during verification, never after their own ceasefire");
                Expect(battle.Won && h.Seconds==HighlandOperation.Duration && h.Released==HighlandOperation.AssaultAt.Length &&
                    h.Orders.Where(o=>o.Wave<=HighlandOperation.MainPush).GroupBy(o=>o.Wave)
                        .All(g=>g.Any(o=>o.Left && o.Unit.T.Foot) && g.Any(o=>o.Left && !o.Unit.T.Foot)) &&
                    Enumerable.Range(1,5).All(side=>h.Orders.Count(m=>m.Side==side && m.Left && m.Model=="tank")>=25),
                    "Expanded production and counterattacks can hold through the last broadcast");
                GD.Print($"Highland joint defense: {planned} vehicle orders, {mixedPeak} enemy tanks and guns opened fire in ten seconds.");
            }
            else Expect(battle.Lost && h.Seconds > 360, "The player must intervene after the early defense");
            GD.Print($"PASS: Highland regular defense, reinforcement={reinforce}, time={h.Seconds:F1}, waves={h.Released}.");
        }
    }

    private void VerifyHighlandProgress()
    {
        ReturnToMissions();
        // Restoring an 18-minute checkpoint cannot move the story back before
        // the strike, resurrect a column, or start another withdrawal.
        var doublePass=Campaign.OpenDoublePass();
        var shortClock=new HighlandSequence(doublePass);
        doublePass.Highland.Frames=813*60;
        doublePass.Highland.Silenced=1<<3;
        shortClock.RestoreShortClock();
        Expect(doublePass.Highland.Seconds==1626 && doublePass.Highland.Verified==1 &&
            doublePass.Highland.Ceasefire(3) && !doublePass.Highland.Withdrawing(3),
            "Old two-loop save stays in the railway station's report");

        foreach (var previous in new[] { Campaign.OpenOriginalHill(), Campaign.OpenOuterBend(), Campaign.OpenNorthBend() })
        {
            var checkpoint=new ChapterProgress(previous,new HighlandSequence(previous),0,1,
                previous.Home(0),.65f,0,[],new(),[]);
            ResetChapter(true,CampaignChapter.Highland,checkpoint);
            SkipOpening();
            WaitFor(() => previous.Highland.Seconds >= 150,310,"Previous hill checkpoint");
            var oldLead=previous.Highland.Orders.First();
            ReturnToMissions();
            var saved=ReadChapterProgress(CampaignChapter.Highland,ChapterProgressPath(CampaignChapter.Highland));
            var oldOrder=saved.World.Highland.Orders.First();
            Expect(saved.World.River.Layout==previous.River.Layout && oldOrder.Moved>0 &&
                oldLead.Moved==oldOrder.Moved && oldLead.Unit.P==oldOrder.Unit.P &&
                saved.World.River.HillRoad.Length==previous.River.HillRoad.Length,
                $"{previous.River.Layout} preserves the road, column distance and location");
        }
        LaunchChapter(CampaignChapter.Highland);
        Expect(CampaignChapter.Shimen.Next == activeChapter && activeChapter.Next == null, "Final chapter link");
        WaitFor(() => ((HighlandSequence)sequence).Elapsed >= 8, 20, "Highland convoy");
        ReturnToMissions();
        ResumeChosenChapter();
        Expect(sequence.Opening && world.Live(3).Count(p => p.T.Key == "miner") == 8, "Saved convoy");
        WaitFor(() => ((HighlandSequence)sequence).Elapsed >= 68, 133, "The five camps come into view");
        CenterSequence();
        ReturnToMissions();
        ResumeChosenChapter();
        Expect(view.Zoom < .5f && sequence.Voice == RadioFace.He, "Wide shot and deputy survive a checkpoint");
        SkipOpening();
        Expect(world.Highland.Guns.All(g => g.Alive && !world.CanSell(g)) &&
            !world.CanSell(world.Highland.Tower) && world.Live(0).Count(p => p.T.IsOilDerrick) == 3 &&
            world.Power(0) >= 0, "Summit facilities and fixed supply");
        WaitFor(() => world.Highland.Seconds >= 100, 210, "All five camps launch independently");
        var head = world.Highland.Orders.First();
        Expect(world.Highland.Orders.Where(m => m.Left).Select(m => m.Side).Distinct().Count() == 5 &&
            head.Moved > 0, "First attack includes troops from every camp");
        float progress = head.Moved;
        ReturnToMissions();
        ResumeChosenChapter();
        var h = world.Highland;
        Expect(world.River.Offensive &&
            h.Orders.First().Moved == progress && h.Column[h.Orders.First().Unit] == h.Orders.First() &&
            world.Units.Contains(h.Tower) && h.Guns.All(world.Units.Contains), "Restored road and tower identities");
        world.JumpHighland(HighlandOperation.StrikeAt-5);
        WaitFor(() => sequence is HighlandSequence { Striking:true, Elapsed:>=11 }, 40, "Midpoint cutaway");
        CenterSequence();
        Expect(view.Zoom > 2.4f && h.Guns.Count(g=>g.Alive)==3 && sequence.Caption.Contains("导弹"), "Opening of the cutaway");
        ReturnToMissions();
        ResumeChosenChapter();
        h = world.Highland;
        WaitFor(() => sequence is HighlandSequence { Striking:true,Elapsed:>=16 }, 13, "Missile arrives after resuming");
        Expect(!h.Guns[2].Alive && h.StrikeResolved && h.Seconds < HighlandOperation.StrikeAt,
            "Only the gate emplacement falls while the battle is suspended");
        ReturnToMissions();
        ResumeChosenChapter();
        h = world.Highland;
        WaitFor(() => h.Seconds>=HighlandOperation.StrikeAt+1,25,"Return control to the summit");
        Expect(h.Guns.Count(g=>g.Alive)==2 && !h.Guns[2].Alive, "No repeated cutaway or second hit after loading");
        world.JumpHighland(HighlandOperation.PublicChannel);
        WaitFor(() => h.Seconds >= 1600, 88, "Rail station begins reading");
        var held = h.Orders.First(o => o.Side == 3 && o.Left && o.Unit.Deployed);
        var stopPosition = held.Unit.P;
        Expect(h.Ceasefire(3) && !held.Returning && sequence.Voice == RadioFace.Receiver,
            "The railway column holds its position while the station reads");
        ReturnToMissions();
        ResumeChosenChapter();
        h = world.Highland;
        held = h.Orders.First(o => o.Side == 3 && o.Left && o.Unit.Deployed);
        WaitFor(() => h.Seconds >= 1639.5f, 85, "Report finishes after resume");
        Expect(!held.Returning && held.Unit.P == stopPosition && !world.AreHostile(0, 3),
            "Restoring a ceasefire must not start the withdrawal early");
        WaitFor(() => h.Seconds >= 1646, 48, "First public reply");
        Expect(held.Returning && held.Unit.P != stopPosition && !h.Ceasefire(1) && h.Verified == 1 &&
            sequence.Voice == RadioFace.Liang && sequence.FieldRadio.Contains("盆地"), "Station and Basin report");
        foreach (var (side, listen, leave) in new[] { (4,1710,1750), (5,1820,1860), (2,1940,1980) })
        {
            world.JumpHighland(listen);
            Expect(h.Ceasefire(side) && !h.Orders.Any(o => o.Side == side && o.Returning),
                "Each column stops before its commander's reply");
            world.JumpHighland(leave);
            Expect(h.Orders.Any(o => o.Side == side && o.Returning), "Jumping to a reply releases that column");
        }
        world.JumpHighland(2072);
        Expect(h.Verified == 4 && sequence.Voice == RadioFace.Receiver && sequence.FieldRadio.Contains("041"),
            "North pass reads its own receipt before verification");
        world.JumpHighland(2102);
        Expect(h.Verified == 5 && !h.Ceasefire(1) && sequence.Voice == RadioFace.Receiver &&
            sequence.FieldRadio.Contains("贺峻"), "North pass checks the signer before the final halt");
        WaitFor(() => h.Seconds >= 2132, 68, "North pass gives the order to withdraw");
        Expect(h.Ceasefire(1) && h.Withdrawing(1) && !world.Won && sequence.Voice == RadioFace.Lu,
            "The last column stops when Lu orders the ceasefire, before the victory screen");
        WaitFor(() => sequence.Departing, 70, "Public verification completes");
        Expect(world.Won && h.Verified == 5 && Enumerable.Range(1,5).All(h.Ceasefire), "Five independent withdrawals");
        WaitFor(() => sequence.Complete, 340, "Highland credits");
        ReturnToMissions();
        LaunchChapter(CampaignChapter.Highland);
        SkipOpening();
        var rear = RiverbendMap.Ridge(0,70);
        var survivor = world.Spawn("tank",1,rear.X,rear.Y);
        foreach (var p in world.Units.Where(p => p.Side>0 && p!=survivor)) p.Hp=0;
        WaitFor(() => world.HasSurrendered(2), 3, "Mining camp knocked out");
        Expect(!world.HasSurrendered(1) && !world.Won, "An armed survivor keeps the pass contested");
        world.JumpHighland(408);
        Expect(sequence.Voice==RadioFace.Gu && sequence.FieldRadio.Contains("山脚"),
            "A defeated camp speaks from off the map");
        survivor.Hp=0;
        WaitFor(() => sequence.Departing, 8, "All camps lost before the missile");
        var closing = (HighlandSequence)sequence;
        Expect(world.HighlandBreakthrough && closing.Elapsed<0 && !world.Highland.StrikeResolved,
            "Clearing the field bypasses the remaining combat and the missile");
        string evidence="";
        while (closing.Elapsed<0)
        {
            closing.Tick(.5f*MatchTempo.DefaultRate);
            if (closing.Voice==RadioFace.Receiver) evidence+=closing.Caption;
        }
        Expect(new[] {"041","042","043","044","045","贺峻"}.All(id=>evidence.Contains(id)) &&
            closing.Debrief[0].Contains("下山"), "Early clear retains five independent records and the signer");
        SkipCurrentScene();
        Expect(sequence.Complete && Finished, "Skipping the counterattack finale reaches the result");
        ReturnToMissions();
        LaunchChapter(CampaignChapter.Highland);
        SkipOpening();
        world.Highland.Tower.Hp = 0;
        Simulate((float)MatchTempo.Step);
        Expect(world.Lost && !world.Won && sequence.Failure.Contains("发射台被毁"), "Losing the transmitter");
        WaitFor(() => Finished, 5, "Loss settles");
        GD.Print("PASS: Highland convoy, checkpoint, mixed camps, supply, radio branches, withdrawal and loss.");
    }

    private async void CaptureHighland()
    {
        try
        {
            RestoreGameFocus();
            OpenFront(FrontPage.Missions);
            await VerifyDispatchHandoff();
            await VerifyHighlandUi();
            VerifySceneSkipping();
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async System.Threading.Tasks.Task VerifyDispatchHandoff()
    {
        // Check the rendered chassis footprint, not the smaller simulation
        // radius used by empty harvesters. Test separated axes in ground space.
        static void CheckClearance(Piece[] column,float seconds)
        {
            for(int i=0;i<column.Length;i++)for(int j=0;j<i;j++)
            {
                var a=column[i]; var b=column[j];
                if(Campaign.Dist(a.P,b.P)>3.55f*Campaign.Tile)continue;
                var delta=new Vector2(a.P.X-b.P.X,a.P.Y-b.P.Y)/Campaign.Tile;
                Vector2 Axis(Piece p)
                {
                    float angle=Mathf.Round(p.Turn*2)*Mathf.Pi/16;
                    return new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
                }
                Vector2 u=Axis(a),v=Axis(b);
                bool Clear(Vector2 along,Vector2 other)
                {
                    float c=Math.Abs(along.Dot(other)),s=Math.Abs(along.Cross(other));
                    return Math.Abs(delta.Dot(along))>=1.51f*(1+c)+.65f*s ||
                           Math.Abs(delta.Cross(along))>=.65f*(1+c)+1.51f*s;
                }
                if(!Clear(u,v) && !Clear(v,u))
                    throw new InvalidOperationException($"Freight bodies {i}/{j} overlap at {seconds:F2} ({delta})");
            }
        }
        ResetChapter(true,CampaignChapter.Shimen);
        PlayTestEnding();
        var yard=(ShimenSequence)sequence;
        var column=yard.FreightColumn.ToArray();
        Expect(column.Length==8,"Eight Shimen trucks");
        int capture=0;
        int[] shots=[5,14,21,23];
        while(!sequence.Complete)
        {
            Simulate((float)MatchTempo.Step);
            CheckClearance(column,yard.Elapsed);
            if(capture>=shots.Length || yard.Elapsed<shots[capture])continue;
            CenterSequence();
            UpdateInterface();
            await SaveFrame($"05-dispatch-{shots[capture++]:00}");
        }
        CenterSequence();
        var origin=world.River.ShimenWorld(249,-21);
        var focus=view.CameraPosition;
        float zoom=view.Zoom;
        ResetChapter(true,CampaignChapter.Highland);
        var hill=(HighlandSequence)sequence;
        CenterSequence();
        Expect(Campaign.Dist(view.CameraPosition,focus)<1 && Math.Abs(zoom-view.Zoom)<.005f,"Same camera at the crossing");
        var arrivals=world.Live(3).Where(p=>hill.FreightIndex(p)>=0).OrderBy(hill.FreightIndex).ToArray();
        Expect(arrivals.Length==8,"Eight trucks arrive at the crossing");
        for(int i=0;i<column.Length;i++)
        {
            var truck=column[i];
            var other=arrivals[i];
            var expected=new System.Drawing.PointF(truck.P.X-origin.X+world.River.RidgeSeam.X,
                truck.P.Y-origin.Y+world.River.RidgeSeam.Y);
            Expect(Campaign.Dist(expected,other.P)<.04f*Campaign.Tile &&
                Mathf.Round(truck.Turn*2)==Mathf.Round(other.Turn*2) &&
                truck.Cargo==other.Cargo && yard.FreightIndex(truck)==hill.FreightIndex(other),
                "Same pose and manifest across the cut "+i);
        }
        while(hill.Elapsed<HighlandSequence.NightAt)
        {
            Simulate((float)MatchTempo.Step);
            CheckClearance(arrivals,hill.Elapsed);
        }
        GD.Print("PASS: Shimen and Highland share the eight freight truck poses and camera. Body clearance checked through departure.");
    }

    private void VerifySceneSkipping()
    {
        void Tab() => GetViewport().PushInput(new InputEventKey { Keycode=Key.Tab, PhysicalKeycode=Key.Tab, Pressed=true },true);
        void Space(bool held=false) => GetViewport().PushInput(new InputEventKey {
            Keycode=Key.Space, PhysicalKeycode=Key.Space, Pressed=true, Echo=held },true);
        foreach (var chapter in CampaignChapter.Playable)
        {
            ResetChapter(true,chapter);
            Expect(skipScene.IsVisibleInTree(), "Opening skip button "+chapter.SaveId);
            if (chapter == CampaignChapter.Highland)
            {
                Expect(nextLine.IsVisibleInTree() && !nextLine.GetGlobalRect().Intersects(skipScene.GetGlobalRect()),
                    "Next line has a separate hit target");
                Space();
                var hill = (HighlandSequence)sequence;
                Expect(hill.Elapsed is >=1 and <1.1f && hill.Caption.Length>0,"Space reaches the first cue from silence");
                float first = hill.Elapsed;
                Space(true);
                Expect(hill.Elapsed==first,"Holding Space cannot skip more dialogue");
                Space();
                Expect(hill.Elapsed is >=10.5f and <10.6f && hill.Opening,"Space skips a gap to the next cue");
            }
            else if (sequence.Caption.Length>0)
            {
                string before = sequence.Caption;
                Space();
                Expect(sequence.Opening && sequence.Caption.Length>0 && sequence.Caption!=before,
                    "One caption advances, even across camera cuts "+chapter.SaveId);
            }
            Tab();
            Expect(CanControl && !skipScene.Visible && !diplomacyOpen, "Tab transfers control "+chapter.SaveId);
            if (chapter == CampaignChapter.Basin)
            {
                TestDefeat(1,0);
                Expect(ReadingRoadOrder,"Document before arrival");
                Tab();
                Expect(!ReadingRoadOrder && world.BasinOperation.Orders.ReadCount==1,"Skip collected orders");
                WaitFor(()=>world.HeavySupport.Cinematic,3,"Start convoy arrival");
                float clock=world.Time;
                Tab();
                var support=world.HeavySupport;
                Expect(world.Time==clock && support.Stage==BasinHeavySupport.Phase.Ready,"Skip support arrival only");
                var target=HeavyStrikePoint(3);
                world.RevealSceneGround(target,Campaign.Tile*5);
                Expect(support.TryFire(target,1),"Begin launch cutaway");
                Tab();
                Expect(world.Time==clock && support.Stage==BasinHeavySupport.Phase.InFlight,"Return to the live flight");
                WaitFor(()=>support.Stage==BasinHeavySupport.Phase.Spent,12,"Normal impact after skip");
                if (ReadingRoadOrder) Tab();
            }
            if (chapter == CampaignChapter.Highland)
            {
                world.JumpHighland(HighlandOperation.StrikeAt-1);
                WaitFor(()=>sequence is HighlandSequence { Striking:true },5,"Highland event before skipping");
                int at=world.Highland.Frames;
                Space();
                Space();
                Expect(sequence is HighlandSequence { Elapsed:>=8.5f and <8.6f } && !world.Highland.StrikeResolved,
                    "The second line precedes the missile strike");
                Space();
                Expect(sequence is HighlandSequence { Elapsed:>=16.5f and <16.6f } && world.Highland.StrikeResolved &&
                    world.Highland.Frames==at, "The next line applies the impact without running the battle");
                Tab();
                Expect(CanControl && world.Highland.Frames==at && world.Highland.StrikeResolved &&
                    world.Highland.Guns.Count(p=>p.Alive)==2,"Skipping applies the event once, without live ticks");
            }
            PlayTestEnding();
            Expect(sequence.Departing,"Ending ready "+chapter.SaveId);
            if (chapter == CampaignChapter.Highland)
            {
                Space();
                Space();
                Expect(sequence.Voice==RadioFace.Lu && sequence.Departing, "Step through the final confrontation");
            }
            Tab();
            Expect(sequence.Complete && Finished && !skipScene.Visible,"Tab reaches the result "+chapter.SaveId);
            if (chapter == CampaignChapter.Highland)
                Expect(hillBlack.Visible && !thanks.Visible && messagePanel.Visible && !top.Visible,
                    "Skipping directly to results also keeps the black background");
        }
        ResetChapter(true,CampaignChapter.Highland);
        WaitFor(()=>((HighlandSequence)sequence).Elapsed>=16,35,"Reach the unloading shot");
        UpdateInterface();
        int convoy=world.Live(3).Count(p=>p.T.Key=="miner");
        var linePoint=nextLine.GetGlobalRect().GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position=linePoint, GlobalPosition=linePoint },true);
        foreach (bool down in new[]{true,false})
            GetViewport().PushInput(new InputEventMouseButton { Position=linePoint, GlobalPosition=linePoint,
                ButtonIndex=MouseButton.Left, Pressed=down, Factor=1 },true);
        Expect(sequence is HighlandSequence { Opening:true, Elapsed:>=27.4f and <27.5f } &&
            sequence.Voice==RadioFace.Liang, "Clicking next line stops at the handoff dialogue");
        var position=skipScene.GetGlobalRect().GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position=position, GlobalPosition=position },true);
        foreach (bool down in new[]{true,false})
            GetViewport().PushInput(new InputEventMouseButton { Position=position, GlobalPosition=position,
                ButtonIndex=MouseButton.Left, Pressed=down, Factor=1 },true);
        Expect(CanControl && world.Live(3).Count(p=>p.T.Key=="miner")==convoy-8 &&
            world.Highland.Frames==0,"Clicking skip during unloading removes only the eight freight trucks");
        GD.Print("PASS: Tab skips all chapter opening, interruption and departure scenes. Clicked skip during unloading.");
    }

    private async System.Threading.Tasks.Task VerifyHighlandUi()
    {
        ReturnToMissions();
        ChooseChapter(CampaignChapter.Highland);
        UpdateInterface();
        await SaveFrame("06-highland-01-select");
        void CheckFit(params RichTextLabel[] labels)
        {
            foreach (var label in labels)
                Expect(label.GetContentHeight() <= label.Size.Y,
                    $"Highland text height {label.GetContentHeight()} / {label.Size.Y}: {label.Text}");
        }
        CheckFit(briefStory, briefOrders, briefVictory);
        LaunchChapter(CampaignChapter.Highland);
        var scene = (HighlandSequence)sequence;
        foreach (int t in new[]{1,3,6,9,11,13,15,16,17,18,19,20,22,24,25,27,29,32,35,38,41,42,43,44,45,46,47,49,51,55,67,71,79})
            await CaptureAt(() => scene.Elapsed >= t, $"06-highland-intro-{t:00}");
        WaitFor(() => sequence.CanTakeCommand, 13, "Summit handoff");
        CenterSequence();
        var camera = (view.CameraPosition,view.Zoom,view.Screen(world.Highland.Tower.P));
        TakeCommand();
        UpdateInterface();
        Expect(camera == (view.CameraPosition,view.Zoom,view.Screen(world.Highland.Tower.P)), "No jump in zoom or framing at handoff");
        WaitFor(() => world.Highland.Seconds >= 7, 16, "First transmission");
        UpdateInterface();
        Expect(hillObjective.Visible && fieldRadio.Visible && fieldFace.Face == RadioFace.Liang &&
            hillObjective.GetGlobalRect().Position.Y > fieldRadio.GetGlobalRect().End.Y, "The objective clears the radio");
        await SaveFrame("06-highland-02-summit");
        SetPaused(true);
        UpdateInterface();
        await SaveFrame("06-highland-02-pause");
        CheckFit(pauseStory, pauseOrders, pauseVictory);
        SetPaused(false);
        view.Center(RiverbendMap.Ridge(0,-10), .235f);
        var emplacement = world.Highland.Guns[2];
        // Exercise the same cursor hit test as ordinary play, without moving the system mouse.
        pointerTime = 2;
        view.Hovered = PickOrderTarget(view.Screen(emplacement.P) - new Vector2(0, 32*view.Zoom),false,false,false);
        Expect(view.Hovered == emplacement, "Pointer over the summit emplacement");
        Expect(view.RangePreview == view.Hovered && view.DefenseRadius(view.Hovered) == world.Sight(view.Hovered),
            "Hover range uses the summit vision radius");
        await SaveFrame("06-highland-03-road");
        view.Hovered = null;
        pointerTime = 0;
        var road=world.River.HillRoad;
        float[] lanes=[-.89f,.66f,1.79f];
        for(float s=0;s<road.Length;s+=.37f)
            foreach (float lane in lanes)
            {
                var p=road.Sample(s,lane);
                Expect(Campaign.Dist(p,view.Ground(view.Screen(p)))<.2f*Campaign.Tile,
                    "Screen picking lands on the correct level of the pass");
            }
        view.Center(RiverbendMap.Ridge(0,25), .62f);
        await SaveFrame("06-highland-03-south");
        view.Center(RiverbendMap.Ridge(-45,6), .82f);
        await SaveFrame("06-highland-03-west");
        WaitFor(() => world.Highland.Seconds >= 64, 124, "Assembly");
        view.Center(RiverbendMap.Ridge(0,82), .67f);
        UpdateInterface();
        await SaveFrame("06-highland-04-assembly");
        WaitFor(() => world.Highland.FirstVolleys != 0, 410, "First volley");
        var gun = world.Highland.Guns.MaxBy(g => g.FiredAt);
        var gunUV = RiverbendMap.RidgeUV(gun.P);
        view.Center(RiverbendMap.Ridge(gunUV.X,gunUV.Y-33.5f), 1.45f);
        WaitFor(() => world.VisualTime-gun.FiredAt > .16f, 1, "Animated volley");
        UpdateInterface();
        await SaveFrame("06-highland-05-volley");
        world.JumpHighland(HighlandOperation.StrikeAt-5);
        foreach (float t in new[] { 4, 10.8f, 12.1f, 13.7f, 14.8f, 15.4f, 18, 22 })
            await CaptureAt(() => scene.Striking && scene.Elapsed >= t, $"06-highland-strike-{t:00.0}");
        WaitFor(() => !scene.Striking, 10, "Return to the player's camera");
        Expect(world.Highland.Guns.Count(g=>g.Alive)==2, "The cutaway destroys one position");
        foreach (int t in new[] { 1080, 1560, 1624, 1642, 1734, 1844, 1964, 2072, 2102, 2134 })
        {
            world.JumpHighland(t);
            scene.BattleRadio();
            UpdateInterface();
            await SaveFrame($"06-highland-radio-{t}");
            Expect(fieldRadio.Visible && hillStage.GetRect().End.X <= 291 &&
                hillObjective.GetGlobalRect().Position.Y > fieldRadio.GetGlobalRect().End.Y,
                $"Broadcast and status fit at {t}s");
            CheckFit(fieldRadioText);
        }
        PlayTestEnding();
        foreach (int t in new[]{5,23,32,40,55,62,66,69,72,78,86,100,109,116,123,128,133,141})
        {
            await CaptureAt(() => scene.Elapsed >= t, $"06-highland-outro-{t:00}");
            if (t is 66 or 78 or 100 or 128)
                Expect(messagePanel.Visible && !messageFace.Visible && !fieldRadio.Visible, "Narration runs without a portrait");
        }
        Expect(fieldRadio.Visible && scene.Caption == "灰港收到。货场已经腾空，可以进站。", "Final harbor dispatch");
        await CaptureAt(() => scene.Elapsed >= 146, "06-highland-fade");
        await CaptureAt(() => scene.Elapsed >= 154, "06-highland-thanks");
        Expect(hillBlack.Visible && thanks.Modulate.A>.95f && !Finished && !fieldRadio.Visible, "Thanks before the results");
        await CaptureAt(() => scene.Complete, "06-highland-result");
        Expect(hillBlack.IsVisibleInTree() && hillBlack.Color.A==1 && !thanks.Visible && !top.Visible &&
            hillBlack.GetIndex()<messagePanel.GetIndex() && messagePanel.IsVisibleInTree() &&
            takeCommand.IsVisibleInTree(), "The debrief appears over black after the credits");
        CheckFit(message);
        Expect(message.GetRect().End.Y <= takeCommand.Position.Y, "Result buttons clear the debrief");
        GD.Print("PASS: Highland selector, presentation, objectives and epilogue.");
    }
}
