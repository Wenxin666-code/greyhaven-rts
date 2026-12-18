using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Greyhaven;

public partial class Campaign
{
    private bool IsShimenGuard(int side) => side == 3 && ShimenMission && River.FreightYard;

    // Side 3 has two crossings a full yard apart. Do not abandon one of them
    // just because the guard post there has already fallen.
    private Piece[] ShimenIncursions(Piece[] known, Piece[] assets)
    {
        var west = River.ShimenWorld(301, -17);
        var east = River.ShimenWorld(339, -17);
        var platform = River.ShimenWorld(317, -10);
        // The player's western deployment area shares the defense perimeter.
        // A forward expansion across the river must not draw the yard guard out.
        var arrival = River.ShimenWorld(289, -10);
        var farBank = River.ShimenWorld(320, -30).Y;
        var alliedBase = Live(0).Where(u => u.P.Y > farBank &&
            (u.T.Key == "mcv" || u.T.Building && !u.T.Civilian && !u.T.IsWall)).ToArray();
        return known.Where(enemy => enemy.Deployed && !enemy.T.Building && Armed(enemy) &&
            enemy.P.Y >= farBank &&
            (Dist(enemy.P, arrival) <= 11 * Tile ||
             alliedBase.Any(asset => TargetDistance(enemy, asset) <= Math.Max(9 * Tile, CombatRange(enemy) + Tile)) ||
             Dist(enemy.P, west) <= 10 * Tile || Dist(enemy.P, east) <= 10 * Tile ||
             Dist(enemy.P, platform) <= 11 * Tile ||
             assets.Any(asset => TargetDistance(enemy, asset) <= Math.Max(10 * Tile, CombatRange(enemy) + Tile))))
            .ToArray();
    }

    private void StaffShimenPosts(AiBrain brain, Piece[] troops)
    {
        brain.HomeGuard.RemoveWhere(u => !troops.Contains(u));
        foreach (var unit in brain.GuardPosts.Keys.Where(u => !troops.Contains(u)).ToArray())
            brain.GuardPosts.Remove(unit);

        // Production and returning groups used to assemble behind the HQ. Move
        // that shared rendezvous into the yard, including on older checkpoints.
        if (brain.Rally.Y >= River.ShimenWorld(320, -3).Y)
            brain.Rally = AiOpenPoint(River.ShimenWorld(320, -10));

        int wanted = HomeGuardTarget(3);
        (PointF Point, bool Infantry)[] watch =
        [
            (River.ShimenWorld(304, -18), false), (River.ShimenWorld(336, -18), false),
            (River.ShimenWorld(298, -18), true), (River.ShimenWorld(341, -18), true),
            (River.ShimenWorld(318, 4), false), (River.ShimenWorld(294, -12), true),
            // As the guard grows from six to eighteen, fill the two approaches
            // and the loading apron instead of forming a second ring at HQ.
            (River.ShimenWorld(307, -14), true), (River.ShimenWorld(332, -14), true),
            (River.ShimenWorld(299, -11), false), (River.ShimenWorld(340, -11), false),
            (River.ShimenWorld(311, -13), true), (River.ShimenWorld(328, -13), true),
            (River.ShimenWorld(293, -18), true), (River.ShimenWorld(344, -16), true),
            (River.ShimenWorld(312, -8), false), (River.ShimenWorld(329, -8), false),
            (River.ShimenWorld(306, -5), true), (River.ShimenWorld(335, -6), true)
        ];
        // Match existing posts first, including when loading an ongoing battle.
        // If the whole guard was stationed at HQ, redistribute only vacant posts.
        var reserve = brain.HomeGuard.OrderBy(u => u.Id).ToList();
        var vacant = new List<(PointF, bool)>();
        foreach (var (point, infantry) in watch.Take(Math.Max(wanted, reserve.Count)))
        {
            var sentry = reserve.Where(u => brain.GuardPosts.ContainsKey(u))
                .MinBy(u => Dist(brain.GuardPosts[u], point));
            if (sentry != null && Dist(brain.GuardPosts[sentry], point) > 3 * Tile) sentry = null;
            if (sentry != null) reserve.Remove(sentry);
            else vacant.Add((point, infantry));
        }
        if (vacant.Count == 0) return;
        var available = troops.Where(u => !brain.HomeGuard.Contains(u) && !brain.FieldGuard.Contains(u) &&
            !brain.Wings.Any(w => w.Units.Contains(u)) && !aiMovesPending.Contains(u)).ToList();
        foreach (var (point, infantryPost) in vacant)
        {
            var pool = brain.HomeGuard.Count < wanted && available.Count > 0 ? available : reserve;
            if (pool.Count == 0) break;
            var unit = pool.MinBy(u => Dist(u.P, point) + (infantryPost == u.T.Foot ? 0 : 8 * Tile));
            pool.Remove(unit);
            brain.HomeGuard.Add(unit);
            brain.GuardPosts[unit] = AiGuardSpot(3, point, unit);
        }
    }

    // An unassigned unit stays eligible for the next attack group while it
    // moves up. The existing march queue spreads path searches over frames.
    private void AssembleShimenReserves(AiBrain brain, Piece[] troops, HashSet<Piece> responding)
    {
        float rail = River.ShimenWorld(320, -3).Y;
        // Respect independent guard orders outside the production area.
        var waiting = troops.Where(u => u.P.Y >= rail && u.Target == null &&
            (u.GuardHome is not PointF home || Dist(home, Home(3)) <= 14 * Tile) &&
            !responding.Contains(u) && !brain.FieldGuard.Contains(u) && !aiMovesPending.Contains(u) &&
            !brain.Wings.Any(w => w.Units.Contains(u)) &&
            (u.Path.Count == 0 || u.Goal.Y >= rail)).ToArray();
        foreach (var group in waiting.GroupBy(u => u.Id % 3))
        {
            var point = River.ShimenWorld(310 + group.Key * 10, -9);
            QueueAiMarch(group.ToArray(), point, attackMove: true, splitByMobility: true);
        }
    }

    // Use the destination of an attack move so the reserve can leave while
    // the player is crossing. Scouts on the opposite bank do not commit it.
    internal int ShimenPushOpponent()
    {
        var divide = River.ShimenWorld(320, -30);
        int west = 0, east = 0;
        foreach (var unit in Live(0))
        {
            if (unit.T.Building || unit.T.Hit <= 0) continue;
            var point = unit.Advancing && !unit.Goal.IsEmpty && unit.Goal.Y <= divide.Y ? unit.Goal : unit.P;
            if (point.Y > divide.Y) continue;
            if (point.X < divide.X) west++; else east++;
        }
        if (Math.Max(west, east) < 6) return -1;
        int opponent = west >= east ? 1 : 2;
        return ShimenActive(opponent) ? opponent : -1;
    }

    private bool SupportShimenPush(AiBrain brain, Piece[] known, HashSet<Piece> defenders)
    {
        if (Time < brain.NextPush || ShimenUnderPressure ||
            brain.HomeGuard.Count < HomeGuardTarget(3) ||
            brain.Wings.Count(w => !w.Raid) >= AssaultSlots(3)) return false;

        int opponent = ShimenPushOpponent();
        if (opponent < 0) return false;

        // Both bridge sentries and units responding to an alarm are reserved.
        // Leave through the normal wing scheduler, skipping the rear muster.
        var reserve = AiAvailable(3, brain, anywhere: true).Where(u => !defenders.Contains(u)).ToArray();
        if (reserve.Length < StoryWingMinimum(3)) return false;
        var wing = SelectAssaultUnits(3, brain, reserve);
        if (!LaunchAiWing(3, brain, wing, opponent, known, raid: false, support: true)) return false;
        brain.Opponent = opponent;
        brain.NextPush = Time + AssaultInterval(3);
        return true;
    }

    private HashSet<Piece> DefendShimenYard(AiBrain brain, Piece[] troops, Piece[] incursions)
    {
        StaffShimenPosts(brain, troops);
        var responding = new HashSet<Piece>();
        var middle = River.ShimenWorld(320, -9);
        float playerEdge = River.ShimenWorld(304, 0).X;
        int Sector(PointF p) => p.X < playerEdge ? 1 :
            p.Y >= middle.Y ? 0 : p.X < middle.X ? 1 : 2;
        var east = River.ShimenWorld(339, -17);
        var west = River.ShimenWorld(301, -17);
        bool CanRespond(Piece unit, Piece enemy)
        {
            if (!UsefulTarget(unit, enemy)) return false;
            if (CanShootAt(unit, enemy)) return true;
            // Only bridge sentries hold their own crossing. The second line
            // can cross the yard; slow recruits must not be excluded by distance.
            if (!brain.HomeGuard.Contains(unit) || !brain.GuardPosts.TryGetValue(unit, out var post)) return true;
            return Sector(enemy.P) switch
            {
                1 => Dist(post, east) > 5 * Tile,
                2 => Dist(post, west) > 5 * Tile,
                _ => true
            };
        }

        // Each front gets its own response. Keep effective contacts; repeated
        // orders would restart path planning, aiming and infantry deployment.
        if (incursions.Length > 0)
        {
            float farBank = River.ShimenWorld(320, -30).Y;
            // Award each threatened sector one responder per pass. A crowded
            // bridge cannot absorb all the available units before the other
            // flank or the player's base gets its first response.
            var fronts = incursions.GroupBy(e => Sector(e.P)).ToArray();
            var candidates = fronts.SelectMany(front => troops.Where(u => u.P.Y >= farBank)
                .Select(u => (unit: u, sector: front.Key, enemy: front.Where(e => CanRespond(u, e))
                    .MinBy(e => TargetDistance(u, e) - (u.Target == e ? 4 * Tile : 0) -
                        (e.Target?.T.Building == true && AreAllies(3, e.Target.Side) ? 2 * Tile : 0))))
                .Where(pair => pair.enemy != null))
                .OrderBy(pair => pair.unit.Target == pair.enemy && CanShootAt(pair.unit, pair.enemy) ? -1 :
                    Math.Max(0, TargetDistance(pair.unit, pair.enemy) - CombatRange(pair.unit) -
                        (pair.unit.Target == pair.enemy ? 4 * Tile : 0)) / Math.Max(1, ReferenceBalance.Speed(pair.unit)))
                .ToArray();
            // Two units per contact plus two in support, up to sixteen per front.
            var demand = fronts.ToDictionary(g => g.Key, g => Math.Min(16, 2 * g.Count() + 2));
            var sent = new int[3];
            for (int pass = 0; pass < demand.Values.Max(); pass++)
            {
                int previous = responding.Count;
                foreach (var (unit, sector, enemy) in candidates)
                {
                    if (sent[sector] > pass || sent[sector] >= demand[sector] || !responding.Add(unit)) continue;
                    sent[sector]++;
                    brain.FieldGuard.Remove(unit);
                    brain.GuardPosts.TryAdd(unit, unit.P.Y >= River.ShimenWorld(320, -3).Y ? brain.Rally : unit.P);
                    CancelAiMove(unit);
                    if (unit.Target != enemy || unit.GuardReturning || unit.GuardTravelling)
                        Attack(unit, enemy);
                }
                if (previous == responding.Count) break;
            }
        }

        // A directed attack releases the old guard radius. Restore the post
        // when the threat leaves the yard, including after loading a checkpoint.
        foreach (var (unit, assigned) in brain.GuardPosts.ToArray())
        {
            if (responding.Contains(unit)) continue;
            if (unit.Target != null && incursions.Contains(unit.Target) && CanShootAt(unit, unit.Target)) continue;
            // The player may have occupied this spot during a sortie, or before saving.
            // Move the assignment itself so the next defense tick keeps the new post.
            var post = assigned;
            if (AlliedFootAt(unit, assigned))
                brain.GuardPosts[unit] = post = AiGuardSpot(3, assigned, unit);
            if (unit.GuardHome is not PointF home || Dist(home, post) > Tile * .5f || unit.Target != null)
            {
                CancelAiMove(unit);
                if (Dist(unit.P, post) < Tile * .5f || !GuardAt(unit, post)) Guard(unit);
            }
            if (!brain.HomeGuard.Contains(unit)) brain.GuardPosts.Remove(unit);
        }
        responding.UnionWith(brain.HomeGuard);
        AssembleShimenReserves(brain, troops, responding);
        return responding;
    }
}
