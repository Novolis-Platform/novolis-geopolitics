using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Conflict;

/// <summary>Resolves one battle attempt per active war per day: frontiers, staging, and captures.</summary>
public sealed class ConflictResolver(Random rng)
{
    public bool TryResolveFront(WorldState world, War war)
    {
        var fronts = ResolveFrontList(world, war);
        if (fronts.Count == 0)
        {
            return false;
        }

        // One battle attempt per day per war.
        var (from, to) = fronts[rng.Next(fronts.Count)];
        var attacker = world.Polity(war.Attacker);
        var defender = world.Polity(war.Defender);
        var target = world.Province(to);

        var forces = ConflictResolverCombat.ComputeBattleForces(world, war, from, to, attacker, defender, target);
        ConflictResolverCombat.ApplyBattleCasualties(rng, attacker, defender);

        if (!ConflictResolverCombat.AttackerWinsBattle(rng, forces.Attacker, forces.Defender))
        {
            return false;
        }

        var previousOwner = target.OwnerId;
        ConflictResolverCombat.ApplyProvinceCapture(world, war, attacker, defender, target, from, previousOwner);
        return true;
    }

    private static List<(ProvinceId From, ProvinceId To)> ResolveFrontList(WorldState world, War war)
    {
        var fronts = FindFrontiers(world, war.Attacker, war.Defender).ToList();
        if (fronts.Count != 0)
        {
            return fronts;
        }

        // Naval raid: coastal provinces if either side has naval power.
        return FindCoastalTargets(world, war.Attacker, war.Defender).ToList();
    }

    private static IEnumerable<(ProvinceId From, ProvinceId To)> FindFrontiers(
        WorldState world,
        PolityId attacker,
        PolityId defender)
    {
        foreach (var pr in world.Provinces)
        {
            if (pr.OwnerId != attacker)
            {
                continue;
            }

            foreach (var n in pr.Neighbors)
            {
                if (world.Province(n).OwnerId == defender)
                {
                    yield return (pr.Id, n);
                }
            }
        }
    }

    private static IEnumerable<(ProvinceId From, ProvinceId To)> FindCoastalTargets(
        WorldState world,
        PolityId attacker,
        PolityId defender)
    {
        if (world.Polity(attacker).Military.Naval < 30)
        {
            yield break;
        }

        var staging = world.Provinces.FirstOrDefault(p => p.OwnerId == attacker && p.Coastal);
        if (staging is null)
        {
            yield break;
        }

        foreach (var pr in world.Provinces)
        {
            if (pr.OwnerId == defender && pr.Coastal)
            {
                yield return (staging.Id, pr.Id);
            }
        }
    }
}
