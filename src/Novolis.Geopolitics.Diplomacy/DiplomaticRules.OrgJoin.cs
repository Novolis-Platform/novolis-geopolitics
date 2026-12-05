using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Diplomacy;

internal static class DiplomaticRulesOrgJoin
{
    internal static TreatyRefusal Evaluate(WorldState world, Supranational org, PolityId joiner)
    {
        var profile = EvaluateOrgJoinProfile(world, org, joiner);
        if (profile != TreatyRefusal.Accepted)
        {
            return profile;
        }

        if (MedianMemberRelation(world, org, joiner) < SupranationalCatalog.MinJoinRelation(org.Kind))
        {
            return TreatyRefusal.RelationsTooLow;
        }

        var stability = RefuseOrgIfUnstable(org, world.Polity(joiner));
        if (stability != TreatyRefusal.Accepted)
        {
            return stability;
        }

        var friends = RefuseOrgIfFriendlyWithMemberEnemies(world, org, joiner);
        if (friends != TreatyRefusal.Accepted)
        {
            return friends;
        }

        return RefuseOrgIfGdpTooSmall(world, org, joiner);
    }

    private static TreatyRefusal EvaluateOrgJoinProfile(WorldState world, Supranational org, PolityId joiner)
    {
        if (!org.Active || org.MemberIds.Contains(joiner))
        {
            return TreatyRefusal.AlreadyBound;
        }

        if (org.MemberIds.Count == 0)
        {
            return TreatyRefusal.WrongProfile;
        }

        return org.MemberIds.Any(m => world.AreAtWar(m, joiner)) ? TreatyRefusal.AtWar : TreatyRefusal.Accepted;
    }

    private static double MedianMemberRelation(WorldState world, Supranational org, PolityId joiner) =>
        org.MemberIds
            .Select(m => world.Relations.Get(joiner, m))
            .OrderBy(x => x)
            .Skip(org.MemberIds.Count / 2)
            .First();

    private static TreatyRefusal RefuseOrgIfUnstable(Supranational org, Polity self)
    {
        if ((self.Stability < 0.3 || self.Civic.Legitimacy < 0.28)
            && org.Kind is SupranationalKind.DefenceAlliance or SupranationalKind.PoliticalUnion)
        {
            return TreatyRefusal.Unstable;
        }

        return TreatyRefusal.Accepted;
    }

    private static TreatyRefusal RefuseOrgIfFriendlyWithMemberEnemies(
        WorldState world,
        Supranational org,
        PolityId joiner)
    {
        if (org.Kind is not (SupranationalKind.DefenceAlliance or SupranationalKind.PoliticalUnion))
        {
            return TreatyRefusal.Accepted;
        }

        foreach (var m in org.MemberIds)
        {
            foreach (var enemyWar in world.ActiveWars.Where(w => w.Attacker == m || w.Defender == m))
            {
                var foe = enemyWar.Attacker == m ? enemyWar.Defender : enemyWar.Attacker;
                if (world.Relations.Get(joiner, foe) > 40)
                {
                    return TreatyRefusal.HostileWithFriend;
                }
            }
        }

        return TreatyRefusal.Accepted;
    }

    private static TreatyRefusal RefuseOrgIfGdpTooSmall(WorldState world, Supranational org, PolityId joiner)
    {
        if (org.Kind is not (SupranationalKind.CustomsUnion or SupranationalKind.PoliticalUnion))
        {
            return TreatyRefusal.Accepted;
        }

        var self = world.Polity(joiner);
        var avgGdp = org.MemberIds.Average(m => world.Polity(m).Gdp);
        return self.Gdp < avgGdp * 0.08 ? TreatyRefusal.PowerImbalance : TreatyRefusal.Accepted;
    }
}