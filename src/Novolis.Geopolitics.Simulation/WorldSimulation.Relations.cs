using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Simulation;

internal static class WorldSimulationRelations
{
    internal static void Drift(WorldState world, Random rng)
    {
        DriftWarRelations(world);
        if (world.Day % 7 != 0)
        {
            return;
        }

        SamplePeacefulRelationDrift(world, rng);
    }

    private static void DriftWarRelations(WorldState world)
    {
        foreach (var war in world.ActiveWars)
        {
            world.Relations.Adjust(war.Attacker, war.Defender, -0.15);
        }
    }

    private static void SamplePeacefulRelationDrift(WorldState world, Random rng)
    {
        var n = world.Polities.Count;
        var samples = Math.Min(400, n * 2);
        for (var s = 0; s < samples; s++)
        {
            TryDriftRandomPair(world, rng, n);
        }
    }

    private static void TryDriftRandomPair(WorldState world, Random rng, int polityCount)
    {
        var a = new PolityId(rng.Next(polityCount));
        var b = new PolityId(rng.Next(polityCount));
        if (a == b || world.AreAtWar(a, b))
        {
            return;
        }

        var score = world.Relations.Get(a, b);
        var delta = RelationDriftDelta(world, rng, a, b, score);
        world.Relations.Adjust(a, b, delta);
    }

    private static double RelationDriftDelta(WorldState world, Random rng, PolityId a, PolityId b, double score)
    {
        var pull = -score * 0.01;
        var noise = (rng.NextDouble() - 0.5) * 0.8;
        if (world.AreAllied(a, b))
        {
            pull += 0.2;
        }

        if (world.HaveTreaty(a, b, TreatyKind.EconomicPartnership)
            || world.HaveTreaty(a, b, TreatyKind.CommonMarket))
        {
            pull += 0.12;
        }

        if (world.AreEmbargoed(a, b))
        {
            pull -= 0.15;
        }

        return pull + noise;
    }
}