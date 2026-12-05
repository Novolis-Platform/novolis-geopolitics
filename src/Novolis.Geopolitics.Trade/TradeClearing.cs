using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Trade;

/// <summary>Monthly resource production, common-market clear, world market, embargo gates.</summary>
public static class TradeClearing
{
    public static void RunMonth(WorldState world, WorldTelemetry telemetry)
    {
        foreach (var polity in world.Polities)
        {
            TradeClearingDomestic.ComputeDomestic(world, polity);
        }

        var surplus = world.Polities.Select(p => p.Balance.Clone()).ToArray();
        TradeClearingMarkets.ClearCommonMarkets(world, surplus, telemetry);
        TradeClearingMarkets.ClearWorldMarket(world, surplus, telemetry);
        TradeClearingMarkets.ApplyShortageAndSurplus(world, surplus, telemetry);
    }
}
