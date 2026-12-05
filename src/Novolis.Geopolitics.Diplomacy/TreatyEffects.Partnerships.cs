using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Diplomacy;

internal static class TreatyEffectsPartnerships
{
    internal static void ApplyEconomicPartnerships(WorldState world, WorldTelemetry telemetry)
    {
        foreach (var ep in world.ActiveTreaties(TreatyKind.EconomicPartnership))
        {
            ApplyOneEconomicPartnership(world, telemetry, ep);
        }
    }

    private static void ApplyOneEconomicPartnership(WorldState world, WorldTelemetry telemetry, Treaty ep)
    {
        var members = ep.Members.ToList();
        if (members.Count < 2)
        {
            return;
        }

        var totalGdp = members.Sum(m => world.Polity(m).Gdp);
        if (totalGdp <= 0)
        {
            return;
        }

        foreach (var id in members)
        {
            BoostMemberGdpFromPartners(world, telemetry, id, totalGdp);
        }
    }

    private static void BoostMemberGdpFromPartners(
        WorldState world,
        WorldTelemetry telemetry,
        PolityId id,
        double totalGdp)
    {
        var p = world.Polity(id);
        var delta = PartnershipGdpDelta(p.Gdp, totalGdp);
        CreditPolityGdp(p, delta);
        RecordPartnershipTelemetry(telemetry, delta);
    }

    private static double PartnershipGdpDelta(double memberGdp, double totalGdp)
    {
        var partnerShare = (totalGdp - memberGdp) / totalGdp;
        var boost = 0.001 * Math.Min(1.0, partnerShare * 2.0);
        return memberGdp * boost / 12.0;
    }

    private static void CreditPolityGdp(Polity polity, double delta)
    {
        polity.Gdp += delta;
    }

    private static void RecordPartnershipTelemetry(WorldTelemetry telemetry, double delta)
    {
        telemetry.EconomicPartnershipGdpBoost += delta;
    }

    internal static void ApplyResearchPartnerships(WorldState world)
    {
        foreach (var rp in world.ActiveTreaties(TreatyKind.ResearchPartnership))
        {
            ApplyOneResearchPartnership(world, rp);
        }
    }

    private static void ApplyOneResearchPartnership(WorldState world, Treaty rp)
    {
        var members = rp.Members.ToList();
        if (members.Count < 2)
        {
            return;
        }

        var maxTech = members.Max(m => world.Polity(m).TechLevel);
        foreach (var id in members)
        {
            AdvanceResearchTowardPeers(world, id, maxTech);
        }
    }

    private static void AdvanceResearchTowardPeers(WorldState world, PolityId id, double maxTech)
    {
        var p = world.Polity(id);
        var gap = Math.Max(0, maxTech - p.TechLevel);
        p.TechProgress += 2.0 + gap * 4.0;
    }
}