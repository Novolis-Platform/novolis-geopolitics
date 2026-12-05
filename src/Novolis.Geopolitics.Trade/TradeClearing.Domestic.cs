using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Trade;

internal static class TradeClearingDomestic
{
    internal static void ComputeDomestic(WorldState world, Polity polity)
    {
        var owned = world.Provinces.Where(p => p.OwnerId == polity.Id).ToList();
        var pop = owned.Sum(p => p.Population);
        var wealth = owned.Sum(p => p.Wealth);
        var prod = ComputeProvinceProduction(owned, wealth, polity.TechLevel);
        var cons = ComputeConsumptionProfile(polity, pop, wealth);
        WriteBalanceSheets(polity, prod, cons);
    }

    private static ResourceVector ComputeProvinceProduction(
        List<Province> owned,
        double wealth,
        double tech)
    {
        var prod = new ResourceVector();
        foreach (var pr in owned)
        {
            AccumulateProvinceProduction(prod, pr, wealth, tech);
        }

        return prod;
    }

    private static void AccumulateProvinceProduction(
        ResourceVector prod,
        Province pr,
        double wealth,
        double tech)
    {
        var baseOut = ProvinceBaseOutput(pr, wealth, tech);
        AddWeightedKindOutputs(prod, pr, baseOut);
        AddCoastalOutputs(prod, pr, baseOut);
    }

    private static double ProvinceBaseOutput(Province pr, double wealth, double tech) =>
        (pr.Population / 1_000_000.0) * (0.6 + pr.Wealth / Math.Max(1, wealth) * 0.8) * (0.8 + tech * 0.15);

    private static void AddWeightedKindOutputs(ResourceVector prod, Province pr, double baseOut)
    {
        foreach (var kind in ResourceKinds.All)
        {
            var w = pr.ResourceWeights[kind];
            if (w <= 0)
            {
                w = 1.0 / ResourceKinds.Count;
            }

            prod[kind] += baseOut * w * 28.0;
        }
    }

    private static void AddCoastalOutputs(ResourceVector prod, Province pr, double baseOut)
    {
        if (!pr.Coastal)
        {
            return;
        }

        prod[ResourceKind.Energy] += baseOut * 0.35;
        prod[ResourceKind.Goods] += baseOut * 0.25;
    }

    private static ResourceVector ComputeConsumptionProfile(Polity polity, double pop, double wealth)
    {
        var cons = new ResourceVector();
        var popFactor = Math.Max(0.2, pop / 1_000_000.0);
        cons[ResourceKind.Food] = popFactor * 5.5;
        cons[ResourceKind.Energy] = popFactor * 4.0 + polity.Military.Total * 0.004;
        cons[ResourceKind.Materials] = popFactor * 3.5 + wealth / 400_000.0;
        cons[ResourceKind.Goods] = popFactor * 4.5;
        cons[ResourceKind.MilitaryGoods] = polity.Military.Total * 0.035 + 1.0;
        cons[ResourceKind.Rare] = popFactor * 0.7 + polity.TechLevel * 0.25;
        return cons;
    }

    private static void WriteBalanceSheets(Polity polity, ResourceVector prod, ResourceVector cons)
    {
        for (var i = 0; i < ResourceKinds.Count; i++)
        {
            var k = (ResourceKind)i;
            polity.Production[k] = prod[k];
            polity.Consumption[k] = cons[k];
            polity.Balance[k] = prod[k] - cons[k];
        }
    }
}