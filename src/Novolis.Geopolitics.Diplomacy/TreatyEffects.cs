using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Diplomacy;

/// <summary>Monthly non-trade treaty effects: EP GDP, research, aid transfers, alliance relation floor.</summary>
public static class TreatyEffects
{
    public static void RunMonth(WorldState world, WorldTelemetry telemetry)
    {
        TreatyEffectsPartnerships.ApplyEconomicPartnerships(world, telemetry);
        TreatyEffectsPartnerships.ApplyResearchPartnerships(world);
        ApplyCulturalExchanges(world);
        TreatyEffectsAid.ApplyEconomicAid(world, telemetry);
        ApplyAllianceRelationFloor(world);
        ApplyForumDrift(world);
    }

    private static void ApplyCulturalExchanges(WorldState world)
    {
        foreach (var cx in world.ActiveTreaties(TreatyKind.CulturalExchanges))
        {
            var members = cx.Members.ToList();
            for (var i = 0; i < members.Count; i++)
            {
                for (var j = i + 1; j < members.Count; j++)
                {
                    // Slow yearly cultural relation gain (~1/year → ~0.08/month).
                    world.Relations.Adjust(members[i], members[j], 0.08);
                }
            }
        }
    }

    private static void ApplyForumDrift(WorldState world)
    {
        foreach (var org in world.ActiveOrgs.Where(o => o.Kind == SupranationalKind.Forum))
        {
            var members = org.MemberIds.ToList();
            if (members.Count < 2)
            {
                continue;
            }

            // Light multilateral socialization inside forums.
            for (var i = 0; i < members.Count; i++)
            {
                var j = (i + 1 + (world.Day % 7)) % members.Count;
                if (i != j)
                {
                    world.Relations.Adjust(members[i], members[j], 0.03);
                }
            }
        }
    }

    private static void ApplyAllianceRelationFloor(WorldState world)
    {
        foreach (var al in world.ActiveTreaties(TreatyKind.Alliance))
        {
            var members = al.Members.ToList();
            for (var i = 0; i < members.Count; i++)
            {
                for (var j = i + 1; j < members.Count; j++)
                {
                    if (world.Relations.Get(members[i], members[j]) < 25)
                    {
                        world.Relations.Set(members[i], members[j], 25);
                    }
                }
            }
        }
    }
}
