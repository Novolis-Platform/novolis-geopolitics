namespace Novolis.Geopolitics.Core;

/// <summary>
/// Spatial population flows driven by Civics pressures, tax differentials, war, and occupation.
/// Mutates <see cref="Province.Population"/> only; nation demography is re-synced by hosts / CivicEngine.
/// </summary>
public static class PopulationMigration
{
    /// <summary>Maximum fraction of a province's population that can leave in one month.</summary>
    public const double MaxOutflowShare = 0.04;

    /// <summary>
    /// Run one month of inter-province migration. Call after civic settlement so pressures are fresh.
    /// Soft-blends polity GDP toward owned population × wealth afterward.
    /// </summary>
    public static void RunMonth(WorldState world, WorldTelemetry telemetry)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(telemetry);

        var netByPolity = world.Polities.ToDictionary(p => p.Id, _ => 0.0);
        var pops = world.Provinces.ToDictionary(p => p.Id, p => p.Population);
        var flow = RunProvinceFlows(world, pops, netByPolity);
        ApplyPolitySettlement(world, netByPolity);

        telemetry.PopulationMigrated += flow.Migrated;
        telemetry.RefugeesDisplaced += flow.Displaced;
    }

    private readonly record struct MigrationFlowTotals(double Migrated, double Displaced);

    private static MigrationFlowTotals RunProvinceFlows(
        WorldState world,
        IReadOnlyDictionary<ProvinceId, double> pops,
        Dictionary<PolityId, double> netByPolity)
    {
        var migrated = 0.0;
        var displaced = 0.0;
        foreach (var origin in world.Provinces)
        {
            var slice = MigrateFromOrigin(world, origin, pops, netByPolity);
            migrated += slice.Migrated;
            displaced += slice.Displaced;
        }

        return new MigrationFlowTotals(migrated, displaced);
    }

    private static MigrationFlowTotals MigrateFromOrigin(
        WorldState world,
        Province origin,
        IReadOnlyDictionary<ProvinceId, double> pops,
        Dictionary<PolityId, double> netByPolity)
    {
        if (pops[origin.Id] < 100)
            return default;

        var originPolity = world.Polity(origin.OwnerId);
        var push = OriginPush(world, origin, originPolity);
        if (push < 0.08)
            return default;

        var candidates = DestinationCandidates(world, origin);
        if (candidates.Count == 0)
            return default;

        var outflow = pops[origin.Id] * MaxOutflowShare * Math.Clamp(push, 0, 1);
        if (outflow < 1)
            return default;

        var pullSum = candidates.Sum(c => c.Pull);
        if (pullSum <= 1e-9)
            return default;

        return DistributeOutflow(world, origin, candidates, outflow, pullSum, netByPolity);
    }

    private static MigrationFlowTotals DistributeOutflow(
        WorldState world,
        Province origin,
        List<(Province Dest, double Pull)> candidates,
        double outflow,
        double pullSum,
        Dictionary<PolityId, double> netByPolity)
    {
        var migrated = 0.0;
        var displaced = 0.0;
        var left = outflow;
        foreach (var (dest, pull) in candidates)
        {
            var slice = TryMoveAlongPull(world, origin, dest, pull, outflow, pullSum, ref left, netByPolity);
            migrated += slice.Migrated;
            displaced += slice.Displaced;
        }

        return new MigrationFlowTotals(migrated, displaced);
    }

    private static MigrationFlowTotals TryMoveAlongPull(
        WorldState world,
        Province origin,
        Province dest,
        double pull,
        double outflow,
        double pullSum,
        ref double left,
        Dictionary<PolityId, double> netByPolity)
    {
        var move = ComputeMoveAmount(outflow, pull, pullSum, left);
        if (move < 0.5)
            return default;

        ShiftPopulation(origin, dest, move);
        left -= move;
        RecordNetMigration(netByPolity, origin, dest, move);
        var displaced = CountAsDisplaced(world, origin, dest, move);
        return new MigrationFlowTotals(move, displaced);
    }

    private static void ShiftPopulation(Province origin, Province dest, double move)
    {
        ReduceOriginPopulation(origin, move);
        IncreaseDestPopulation(dest, move);
    }

    private static void ReduceOriginPopulation(Province origin, double move)
    {
        origin.Population = Math.Max(0, origin.Population - move);
    }

    private static void IncreaseDestPopulation(Province dest, double move)
    {
        dest.Population += move;
    }

    private static double ComputeMoveAmount(double outflow, double pull, double pullSum, double left)
    {
        var share = pull / pullSum;
        var move = outflow * share;
        return Math.Min(move, left);
    }

    private static void RecordNetMigration(
        Dictionary<PolityId, double> netByPolity,
        Province origin,
        Province dest,
        double move)
    {
        netByPolity[origin.OwnerId] = netByPolity.GetValueOrDefault(origin.OwnerId) - move;
        netByPolity[dest.OwnerId] = netByPolity.GetValueOrDefault(dest.OwnerId) + move;
    }

    private static double CountAsDisplaced(WorldState world, Province origin, Province dest, double move)
    {
        if (origin.OwnerId != origin.HomePolityId || world.AreAtWar(origin.OwnerId, dest.OwnerId))
            return move;

        return 0;
    }

    private static void ApplyPolitySettlement(WorldState world, Dictionary<PolityId, double> netByPolity)
    {
        foreach (var polity in world.Polities)
        {
            polity.Civic.LastNetMigration = netByPolity.GetValueOrDefault(polity.Id);
            SoftBlendGdp(world, polity);
        }
    }

    static double OriginPush(WorldState world, Province origin, Polity polity)
    {
        var tax = polity.Policy.HouseholdTaxRate;
        var pressure = polity.Civic.EmigrationPressure;
        var war = world.ActiveWars.Count(w => w.Attacker == polity.Id || w.Defender == polity.Id);
        var occupied = origin.OwnerId != origin.HomePolityId;
        var hdGap = Math.Clamp(0.55 - polity.Civic.HumanDevelopment, 0, 0.55);

        return Math.Clamp(
            0.15 * pressure
            + 0.9 * Math.Max(0, tax - 0.22)
            + 0.12 * war
            + 0.35 * (occupied ? 1.0 : 0)
            + 0.25 * hdGap
            + 0.1 * polity.Civic.WarFatigue,
            0,
            1.5);
    }

    static List<(Province Dest, double Pull)> DestinationCandidates(WorldState world, Province origin)
    {
        var list = new List<(Province, double)>();
        var neighborIds = origin.Neighbors.ToHashSet();

        foreach (var dest in world.Provinces)
        {
            if (dest.Id == origin.Id)
                continue;

            var destPolity = world.Polity(dest.OwnerId);
            var adjacent = neighborIds.Contains(dest.Id);
            var sameContinent = world.Polity(origin.OwnerId).Continent == destPolity.Continent;
            if (!adjacent && !sameContinent)
                continue;

            // Prefer not fleeing into active war against origin owner (unless occupied escape to home)
            if (world.AreAtWar(origin.OwnerId, dest.OwnerId) && dest.OwnerId != origin.HomePolityId)
                continue;

            var pull =
                0.25
                + 0.45 * destPolity.Civic.ImmigrationAttractiveness
                + 0.35 * (1.0 - destPolity.Policy.HouseholdTaxRate)
                + 0.25 * destPolity.Civic.HumanDevelopment
                + (adjacent ? 0.2 : 0.05)
                - 0.15 * destPolity.Civic.WarFatigue;

            if (dest.OwnerId == origin.HomePolityId && origin.OwnerId != origin.HomePolityId)
                pull += 0.35; // return home / escape occupation toward homeland-held land

            if (pull > 0.15)
                list.Add((dest, pull));
        }

        return list.OrderByDescending(x => x.Item2).Take(4).ToList();
    }

    static void SoftBlendGdp(WorldState world, Polity polity)
    {
        var ownedPop = world.OwnedPopulation(polity.Id);
        var wealth = world.Provinces.Where(p => p.OwnerId == polity.Id).Sum(p => p.Wealth);
        if (ownedPop <= 0)
            return;

        // Stylized: GDP ~ pop × wealth-intensity; blend 5% toward pop-wealth anchor.
        var anchor = ownedPop * Math.Max(0.01, wealth / Math.Max(1.0, ownedPop)) * 0.08;
        polity.Gdp = polity.Gdp * 0.95 + anchor * 0.05;
    }
}
