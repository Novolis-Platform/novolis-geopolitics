using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Trade;

internal static class TradeClearingMarkets
{
    internal static void ClearCommonMarkets(WorldState world, ResourceVector[] surplus, WorldTelemetry telemetry)
    {
        foreach (var cm in world.ActiveTreaties(TreatyKind.CommonMarket))
        {
            ClearOneCommonMarket(world, surplus, telemetry, cm);
        }
    }

    private static void ClearOneCommonMarket(
        WorldState world,
        ResourceVector[] surplus,
        WorldTelemetry telemetry,
        Treaty cm)
    {
        var members = cm.Members.Select(m => m.Value).ToArray();
        if (members.Length < 2)
        {
            return;
        }

        foreach (var kind in ResourceKinds.All)
        {
            ClearCommonMarketKind(surplus, telemetry, members, kind);
        }
    }

    private static void ClearCommonMarketKind(
        ResourceVector[] surplus,
        WorldTelemetry telemetry,
        int[] members,
        ResourceKind kind)
    {
        double pool = 0;
        var needers = new List<int>();
        foreach (var idx in members)
        {
            if (surplus[idx][kind] > 0)
            {
                pool += surplus[idx][kind];
            }
            else if (surplus[idx][kind] < 0)
            {
                needers.Add(idx);
            }
        }

        if (pool <= 0 || needers.Count == 0)
        {
            return;
        }

        var totalNeed = needers.Sum(i => -surplus[i][kind]);
        var filled = Math.Min(pool, totalNeed);
        telemetry.CommonMarketVolume += filled;
        DrawCommonMarketSurplus(surplus, members, kind, pool, filled);
        FillCommonMarketDeficits(surplus, needers, kind, totalNeed, filled);
    }

    private static void DrawCommonMarketSurplus(
        ResourceVector[] surplus,
        int[] members,
        ResourceKind kind,
        double pool,
        double filled)
    {
        foreach (var idx in members)
        {
            if (surplus[idx][kind] <= 0)
            {
                continue;
            }

            var share = surplus[idx][kind] / pool;
            surplus[idx][kind] -= filled * share;
        }
    }

    private static void FillCommonMarketDeficits(
        ResourceVector[] surplus,
        List<int> needers,
        ResourceKind kind,
        double totalNeed,
        double filled)
    {
        foreach (var idx in needers)
        {
            var need = -surplus[idx][kind];
            var get = filled * (need / totalNeed);
            surplus[idx][kind] += get;
        }
    }

    internal static void ClearWorldMarket(WorldState world, ResourceVector[] surplus, WorldTelemetry telemetry)
    {
        foreach (var kind in ResourceKinds.All)
        {
            ClearWorldMarketKind(world, surplus, telemetry, kind);
        }
    }

    private static void ClearWorldMarketKind(
        WorldState world,
        ResourceVector[] surplus,
        WorldTelemetry telemetry,
        ResourceKind kind)
    {
        var sides = PartitionWorldMarketSides(world, surplus, kind);
        if (sides.Sellers.Count == 0 || sides.Buyers.Count == 0)
        {
            return;
        }

        var volume = ComputeWorldMarketVolume(sides);
        if (volume <= 0)
        {
            return;
        }

        telemetry.WorldMarketVolume += volume;
        ApplyWorldMarketSells(world, sides.Sellers, surplus, kind, volume);
        ApplyWorldMarketBuys(world, sides.Sellers, sides.Buyers, surplus, kind, volume);
    }

    private readonly record struct WorldMarketSides(
        List<(int Idx, double Amt, double Gdp)> Sellers,
        List<(int Idx, double Need, double Gdp)> Buyers);

    private static WorldMarketSides PartitionWorldMarketSides(WorldState world, ResourceVector[] surplus, ResourceKind kind)
    {
        var sellers = new List<(int, double, double)>();
        var buyers = new List<(int, double, double)>();
        for (var i = 0; i < world.Polities.Count; i++)
        {
            if (surplus[i][kind] > 0.01)
            {
                sellers.Add((i, surplus[i][kind], world.Polities[i].Gdp));
            }
            else if (surplus[i][kind] < -0.01)
            {
                buyers.Add((i, -surplus[i][kind], world.Polities[i].Gdp));
            }
        }

        return new WorldMarketSides(sellers, buyers);
    }

    private static double ComputeWorldMarketVolume(WorldMarketSides sides)
    {
        var totalBuy = sides.Buyers.Sum(b => b.Need);
        return Math.Min(sides.Sellers.Sum(s => s.Amt), totalBuy) * 0.65;
    }

    private static void ApplyWorldMarketSells(
        WorldState world,
        List<(int Idx, double Amt, double Gdp)> sellers,
        ResourceVector[] surplus,
        ResourceKind kind,
        double volume)
    {
        var sellPool = sellers.Sum(s => s.Amt);
        foreach (var (idx, amt, _) in sellers)
        {
            ApplyWorldMarketSell(world, surplus, kind, volume, sellPool, idx, amt);
        }
    }

    private static void ApplyWorldMarketBuys(
        WorldState world,
        List<(int Idx, double Amt, double Gdp)> sellers,
        List<(int Idx, double Need, double Gdp)> buyers,
        ResourceVector[] surplus,
        ResourceKind kind,
        double volume)
    {
        var buyNeed = buyers.Sum(b => b.Need);
        foreach (var (idx, need, _) in buyers)
        {
            ApplyWorldMarketBuy(world, sellers, surplus, kind, volume, buyNeed, idx, need);
        }
    }

    private static void ApplyWorldMarketSell(
        WorldState world,
        ResourceVector[] surplus,
        ResourceKind kind,
        double volume,
        double sellPool,
        int idx,
        double amt)
    {
        var contrib = volume * (amt / sellPool);
        surplus[idx][kind] -= contrib;
        world.Polities[idx].Treasury += contrib * 0.5;
    }

    private static void ApplyWorldMarketBuy(
        WorldState world,
        List<(int Idx, double Amt, double Gdp)> sellers,
        ResourceVector[] surplus,
        ResourceKind kind,
        double volume,
        double buyNeed,
        int idx,
        double need)
    {
        var blockFactor = WorldMarketEmbargoFactor(world, sellers, idx);
        var get = volume * (need / buyNeed) * blockFactor;
        surplus[idx][kind] += get;
        world.Polities[idx].Treasury -= get * 0.55;
    }

    private static double WorldMarketEmbargoFactor(
        WorldState world,
        List<(int Idx, double Amt, double Gdp)> sellers,
        int buyerIdx)
    {
        if (sellers.Count == 0)
        {
            return 1;
        }

        var blocked = sellers.Count(s => world.AreEmbargoed(new PolityId(buyerIdx), new PolityId(s.Idx)));
        return 1.0 - blocked / (double)sellers.Count * 0.85;
    }

    internal static void ApplyShortageAndSurplus(WorldState world, ResourceVector[] surplus, WorldTelemetry telemetry)
    {
        for (var i = 0; i < world.Polities.Count; i++)
        {
            ApplyPolityShortageAndSurplus(world, surplus, telemetry, i);
        }
    }

    private static void ApplyPolityShortageAndSurplus(
        WorldState world,
        ResourceVector[] surplus,
        WorldTelemetry telemetry,
        int index)
    {
        var p = world.Polities[index];
        var shortage = SyncBalancesAndTreasury(p, surplus, index);
        if (shortage <= 12)
        {
            return;
        }

        telemetry.ResourceShortageEvents++;
        ApplyShortagePenalties(p, shortage);
        LogSevereShortage(world, p, shortage);
    }

    private static void ApplyShortagePenalties(Polity p, double shortage)
    {
        DentStabilityFromShortage(p, shortage);
        DentGdpFromShortage(p, shortage);
    }

    private static void DentStabilityFromShortage(Polity p, double shortage)
    {
        p.Stability = Math.Max(0.05, p.Stability - Math.Min(0.02, shortage * 0.0008));
    }

    private static void DentGdpFromShortage(Polity p, double shortage)
    {
        p.Gdp *= 1.0 - Math.Min(0.002, shortage * 0.00005);
    }

    private static double SyncBalancesAndTreasury(Polity p, ResourceVector[] surplus, int index)
    {
        var shortage = 0.0;
        foreach (var kind in ResourceKinds.All)
        {
            p.Balance[kind] = surplus[index][kind];
            if (surplus[index][kind] < 0)
            {
                shortage += -surplus[index][kind];
            }
            else if (surplus[index][kind] > 0)
            {
                p.Treasury += surplus[index][kind] * 0.05;
            }
        }

        return shortage;
    }

    private static void LogSevereShortage(WorldState world, Polity p, double shortage)
    {
        if (world.Day % (WorldState.DaysPerMonth * 6) == 0 && shortage > 40)
        {
            world.AddEvent(
                GeoEventKind.ResourceShortage,
                $"{p.Name} resource shortage ({shortage:0.0})",
                p.Id);
        }
    }
}