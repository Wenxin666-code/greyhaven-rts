using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Greyhaven {
public partial class Campaign {
    internal const int TestReinforcementCount = 16;

    internal List<Piece> SendTestReinforcements() {
        var reinforcements = new List<Piece>(TestReinforcementCount);
        if (Won || Lost) return reinforcements;
        var anchor = Live(0).FirstOrDefault(p => p.T.Key is "hq" or "mcv") ?? Live(0).FirstOrDefault();
        if (anchor == null) return reinforcements;
        var type = Info("arty");
        for (int ring = 2; ring <= 12; ring++) {
            for (int y = -ring; y <= ring; y++) for (int x = -ring; x <= ring; x++) {
                if (Math.Max(Math.Abs(x), Math.Abs(y)) != ring) continue;
                var point = new PointF(anchor.P.X + x * Tile, anchor.P.Y + y * Tile);
                if (OreAt(point) != null || !ExitClear(null, type, point)) continue;
                reinforcements.Add(Spawn(type.Key, 0, point.X, point.Y));
                if (reinforcements.Count == TestReinforcementCount) return reinforcements;
            }
        }
        return reinforcements;
    }

    internal bool DefeatTestFaction(int defeated, int victor) {
        if (Won || Lost || defeated <= 0 || defeated >= FactionCount || !AreHostile(0, defeated) ||
            victor < 0 || victor >= FactionCount || !AreHostile(victor, defeated)) return false;
        var winner = Live(victor).FirstOrDefault();
        var units = Units.Where(unit => unit.Alive && unit.Side == defeated && !IsRelayStation(unit)).OrderBy(unit => unit.T.Building).ToArray();
        if (winner == null || units.Length == 0) return false;
        foreach (var unit in units)
            if (unit.Alive) CombatKill(unit, winner);
        return true;
    }

    internal void AdvanceTestRelay(int percent) {
        if (!RelayMission || Won || Lost || RelayStation is not { Alive: true } ||
            percent is not (0 or 25 or 50 or 75 or 100)) return;
        RelayStation.Side = 0;
        RelayProgress = Math.Max(RelayProgress, RelayDuration * percent / 100);
        Changed();
        Reveal();
        TickMissionObjectives(0);
    }

    internal void CompleteTestObjectives() {
        if (Won || Lost) return;
        if (HighlandMission) { JumpHighland(HighlandOperation.Duration); return; }
        if (RelayMission) {
            AdvanceTestRelay(100);
            return;
        }
        for (int side = 1; side < FactionCount; side++)
            if (AreHostile(0, side)) DefeatTestFaction(side, 0);

        // Settle the actual objectives without advancing AI or production another turn.
        TickMissionObjectives(0);
        if (BasinOperation != null)
            while (BasinOperation.Orders.UnreadCount > 0) BasinOperation.Orders.Acknowledge();
    }
}
}
