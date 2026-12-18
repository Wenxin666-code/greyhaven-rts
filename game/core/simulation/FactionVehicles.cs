using System;
using System.Linq;

namespace Greyhaven;

internal enum CampaignFaction { Standard, Coalition, NorthLine, Mining, Transport, LocalDefense, Frontier, RelayGuard }

internal static class FactionVehicles
{
    // These keys also identify the shipped sprites and units in existing saves.
    internal const string RocketCarrier = "basin-rocket", FlameCarrier = "basin-flame";
    internal const float RocketWarningSeconds = 4.4f;
    internal static readonly TypeInfo RocketType = new TypeInfo(RocketCarrier, "多管火箭车", "factory", 57);
    internal static readonly TypeInfo FlameType = new TypeInfo(FlameCarrier, "喷火装甲车", "factory", 57);

    internal static TypeInfo ForFaction(CampaignFaction faction) => faction switch
    {
        CampaignFaction.NorthLine => RocketType,
        CampaignFaction.LocalDefense => FlameType,
        _ => null
    };

    internal static string TacticalTip(CampaignFaction faction) => faction switch
    {
        CampaignFaction.NorthLine => "北线火箭车：地面出现红圈时，散开离开落点。",
        CampaignFaction.LocalDefense => "南岸喷火车：会烧到房屋和碉堡里的驻军，拉开距离打。",
        _ => null
    };
}

public partial class Campaign
{
    private void EscortShimenArmor(int side, AiBrain brain)
    {
        var repairCar = Live(side).FirstOrDefault(RepairVehicle);
        if (repairCar == null || repairCar.SupportTarget != null) return;

        var armor = brain.Wings.Where(wing => !wing.Raid && wing.Phase != 3)
            .SelectMany(wing => wing.Units)
            .Where(unit => unit.Deployed && unit.Side == side && unit.T.Key == "tank")
            .ToArray();
        if (repairCar.Escort != null && armor.Contains(repairCar.Escort)) return;
        var next = armor.OrderBy(unit => Dist(unit.P, repairCar.P)).FirstOrDefault();
        if (next != null) EscortUnit(repairCar, next);
    }

    internal void ApplyRestoredVehicleBalance()
    {
        foreach (var unit in Units)
        {
            if (unit.T.Key is FactionVehicles.RocketCarrier or FactionVehicles.FlameCarrier)
                unit.Hp = Math.Min(unit.T.Hp, unit.Hp);
            if (!unit.Queue.TryPeek(out var job) || job.Key is not (FactionVehicles.RocketCarrier or FactionVehicles.FlameCarrier)) continue;
            unit.Work = Math.Min(unit.Work, job.Seconds);
            int overpaid = Math.Max(0, unit.WorkPaid - job.Price);
            unit.WorkPaid -= overpaid;
            Funds[unit.Side] += overpaid;
        }
    }
}
