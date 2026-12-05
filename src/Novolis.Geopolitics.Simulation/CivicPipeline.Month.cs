using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Simulation;

internal static class CivicPipelineMonth
{
    internal static void Run(WorldState world, WorldTelemetry telemetry)
    {
        var techAdvances = 0;
        var crises = 0;
        double legitSum = 0;
        double approvalSum = 0;

        foreach (var polity in world.Polities)
        {
            var slice = SettlePolityMonth(world, polity);
            techAdvances += slice.TechAdvances;
            crises += slice.Crises;
            legitSum += polity.Civic.Legitimacy;
            approvalSum += polity.Civic.Approval;
        }

        PublishMonthTelemetry(telemetry, techAdvances, crises, legitSum, approvalSum, world.Polities.Count);
    }

    private readonly record struct PolityMonthSlice(int TechAdvances, int Crises);

    private static PolityMonthSlice SettlePolityMonth(WorldState world, Polity polity)
    {
        var ctx = BuildMonthContext(world, polity);
        var beforeTech = polity.TechLevel;
        var beforeTreasury = polity.Treasury;

        CivicEngine.ApplyMonth(polity, ctx, world);

        var techAdvances = LogTechAdvanceIfNeeded(world, polity, beforeTech);
        var crises = LogTreasuryAndLegitimacyCrises(world, polity, beforeTreasury);
        return new PolityMonthSlice(techAdvances, crises);
    }

    private static CivicEngine.MonthContext BuildMonthContext(WorldState world, Polity polity)
    {
        var control = world.PopWeightedControlRatio(polity.Id);
        var wars = world.ActiveWars.Count(w => w.Attacker == polity.Id || w.Defender == polity.Id);
        var shortage = ResourceKinds.All.Sum(k => polity.Balance[k] < 0 ? -polity.Balance[k] : 0);
        var occupying = world.Provinces.Any(p => p.OwnerId == polity.Id && p.HomePolityId != polity.Id);
        var lostHome = world.Provinces.Any(p => p.HomePolityId == polity.Id && p.OwnerId != polity.Id);
        var researchMult = world.TreatiesContaining(polity.Id, TreatyKind.ResearchPartnership).Any()
            ? 1.15
            : 1.0;

        return new CivicEngine.MonthContext
        {
            ControlRatio = control,
            ActiveWars = wars,
            ResourceShortage = shortage,
            OccupyingForeignLand = occupying,
            LostHomeProvinces = lostHome,
            ResearchMultiplier = researchMult,
            NetMigration = polity.Civic.LastNetMigration,
        };
    }

    private static int LogTechAdvanceIfNeeded(WorldState world, Polity polity, double beforeTech)
    {
        if (polity.TechLevel <= beforeTech + 0.05)
        {
            return 0;
        }

        world.AddEvent(
            GeoEventKind.TechAdvance,
            $"{polity.Name} tech → {polity.TechLevel:0.0}",
            polity.Id);
        return 1;
    }

    private static int LogTreasuryAndLegitimacyCrises(WorldState world, Polity polity, double beforeTreasury)
    {
        var crises = 0;
        if (polity.Treasury < 0)
        {
            crises++;
            if (beforeTreasury >= 0 || world.Day % (WorldState.DaysPerMonth * 3) == 0)
            {
                world.AddEvent(
                    GeoEventKind.BudgetCrisis,
                    $"{polity.Name} treasury crisis ({polity.Treasury:0})",
                    polity.Id);
            }
        }

        if (polity.Civic.Legitimacy < 0.22 && world.Day % (WorldState.DaysPerMonth * 4) == 0)
        {
            world.AddEvent(
                GeoEventKind.BudgetCrisis,
                $"{polity.Name} legitimacy crisis ({polity.Civic.Legitimacy:0.00})",
                polity.Id);
        }

        return crises;
    }

    private static void PublishMonthTelemetry(
        WorldTelemetry telemetry,
        int techAdvances,
        int crises,
        double legitSum,
        double approvalSum,
        int polityCount)
    {
        telemetry.TechAdvances += techAdvances;
        telemetry.BudgetCrises += crises;
        var n = Math.Max(1, polityCount);
        telemetry.MeanLegitimacy = legitSum / n;
        telemetry.MeanApproval = approvalSum / n;
    }
}