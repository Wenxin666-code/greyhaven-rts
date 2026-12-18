using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Greyhaven {
public partial class Campaign {
    int AiRaidOpponent(int side, AiBrain brain) {
        var known=AiKnown(side);
        if ((StoryBattle&&!IslandMission) || Time<240 || OreReceipts[side]<3*LoadValue || brain.Launches==0)
            return AiOpponent(side,brain,known);

        // Once the economy can support reconnaissance, give recent targets a
        // break. The route-distance term still favours nearer opponents.
        return Enumerable.Range(0,FactionCount).Where(enemy=>enemy!=side&&!HasSurrendered(enemy)&&Remaining(enemy)>0)
            .OrderBy(enemy=>brain.LastDispatch[enemy]+Dist(Home(side),Home(enemy))/Tile)
            .DefaultIfEmpty(-1).First();
    }
    float AiWingStrength(IEnumerable<Piece> units) {
        float minimumHealth=RiverbendOperation==null?.25f:0;
        return units.Sum(unit=>unit.T.Price*Math.Max(minimumHealth,unit.Hp/unit.T.Hp));
    }
    bool LaunchAiWing(int side, AiBrain brain, Piece[] units, int opponent, Piece[] known, bool raid, bool support = false) {
        if (opponent < 0 || units.Length == 0 || ShimenDispatchPending(side, raid)) return false;
        units=units.Where(p=>!brain.HomeGuard.Contains(p)).ToArray();if(units.Length==0)return false;
        PointF goal = AiObjective(side, opponent, known);
        bool direct=raid||support||RiverbendOperation!=null;
        var destination=direct?goal:brain.Rally;
        int ordered = direct ? QueueFactionAdvance(side, units, destination, replace: false) :
            QueueAiMarch(units, destination, splitByMobility: true);
        if (ordered == 0) return false;
        brain.Wings.Add(new AiWing { Units = units, Opponent = opponent, Goal = destination, Objective=goal, Phase=direct?2:0, InitialValue=AiWingStrength(units), OrderedAt = Time, Raid = raid });
        brain.LastDispatch[opponent] = Time;
        brain.Launches++;
        if (raid) brain.Raids++;
        return true;
    }
    int QueueFactionAdvance(int side, Piece[] troops, PointF objective, bool replace = true) {
        var support = troops.Where(p => p.T.Key == FactionVehicles.RocketCarrier).ToArray();
        if (support.Length == 0) return QueueAiMarch(troops, objective, true, replace, true);

        int ordered = QueueAiMarch(troops.Except(support).ToArray(), objective, true, replace, true);
        var home = Home(side);
        float distance = Math.Max(Tile, Dist(home, objective));
        float rear = Math.Min(.75f, 7 * Tile / distance);
        var position = AiOpenPoint(new PointF(objective.X + (home.X - objective.X) * rear,
            objective.Y + (home.Y - objective.Y) * rear));
        return ordered + QueueAiMarch(support, position, true, replace, true);
    }
    void RecallUnescortedRockets(AiWing wing, PointF rally) {
        if (wing.Phase == 3 || !wing.Raid && wing.Units.Any(p => p.T.Key is "tank" or "ifv")) return;
        var support = wing.Units.Where(p => p.T.Key == FactionVehicles.RocketCarrier).ToArray();
        if (support.Length == 0) return;
        wing.Units = wing.Units.Except(support).ToArray();
        foreach (var unit in support) Halt(unit);
        QueueAiMarch(support, rally, false, true, true);
    }
    void AiPressureRaid(int side, AiBrain brain, Piece[] available, Piece[] known, bool defending) {
        int startingGuard=Math.Min(6,HomeGuardTarget(side));
        if (defending || Time < brain.NextRaid || brain.HomeGuard.Count(p=>p.Deployed&&p.Side==side)<startingGuard || brain.Wings.Any(w=>w.Raid) || !StoryRaidAllowed(side,brain,known)) return;
        var candidates = available.Where(p=>!p.T.Foot&&p.T.Key!=FactionVehicles.RocketCarrier&&Dist(p.P,Home(side))<800)
            .OrderByDescending(ReferenceBalance.Speed).ThenBy(p=>Dist(p.P,brain.Rally)).Take(RaidTeamSize).ToArray();
        if (candidates.Length < 2) return;
        int enemy = AiRaidOpponent(side, brain);
        if (LaunchAiWing(side, brain, candidates, enemy, known, true))
            brain.NextRaid = Time + StoryRaidInterval(side) + side % 3 * 5;
    }
}
}
