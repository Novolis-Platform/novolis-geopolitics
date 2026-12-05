using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Diplomacy;

/// <summary>Treaty and supranational-organization lifecycle: sign, join, leave, declare war.</summary>
public static class DiplomaticInstruments
{
    public static bool IsMultilateral(TreatyKind kind) => !Treaty.IsDirected(kind);

    /// <summary>Bilateral convenience: Peace/Aid/Embargo use sides; others create a 2-member multilateral.</summary>
    public static Treaty? SignTreaty(
        WorldState world,
        WorldTelemetry telemetry,
        TreatyKind kind,
        PolityId a,
        PolityId b,
        int durationDays,
        string? name = null)
    {
        if (a == b)
        {
            return null;
        }

        if (kind != TreatyKind.Peace && world.AreAtWar(a, b) && kind is not TreatyKind.EconomicEmbargo
            and not TreatyKind.WeaponTradeEmbargo)
        {
            return null;
        }

        if (world.HaveTreaty(a, b, kind))
        {
            return null;
        }

        // Hostile instruments and peace skip bilateral consent gates (peace is set by war end).
        if (kind is not TreatyKind.EconomicEmbargo and not TreatyKind.WeaponTradeEmbargo
            and not TreatyKind.Peace)
        {
            if (!DiplomaticRules.WouldAcceptBilateral(world, kind, a, b))
            {
                return null;
            }

            if (kind is TreatyKind.Alliance or TreatyKind.CommonMarket or TreatyKind.EconomicPartnership
                or TreatyKind.MilitaryAccess or TreatyKind.ResearchPartnership or TreatyKind.CulturalExchanges
                or TreatyKind.WeaponTrade)
            {
                if (!DiplomaticRules.WouldAcceptBilateral(world, kind, b, a))
                {
                    return null;
                }
            }
        }

        if (Treaty.IsDirected(kind))
        {
            return DiplomaticInstrumentsTreaties.CreateDirected(world, telemetry, kind, a, b, durationDays, name);
        }

        return DiplomaticInstrumentsTreaties.CreateMultilateral(world, telemetry, kind, a, [a, b], durationDays, name);
    }

    public static Treaty? CreateMultilateral(
        WorldState world,
        WorldTelemetry telemetry,
        TreatyKind kind,
        PolityId creator,
        IEnumerable<PolityId> members,
        int durationDays,
        string? name = null,
        SupranationalId? linkedOrg = null) =>
        DiplomaticInstrumentsTreaties.CreateMultilateral(
            world, telemetry, kind, creator, members, durationDays, name, linkedOrg);

    public static Treaty? CreateDirected(
        WorldState world,
        WorldTelemetry telemetry,
        TreatyKind kind,
        PolityId sideA,
        PolityId sideB,
        int durationDays,
        string? name = null) =>
        DiplomaticInstrumentsTreaties.CreateDirected(world, telemetry, kind, sideA, sideB, durationDays, name);

    public static bool LeaveTreaty(WorldState world, WorldTelemetry telemetry, Treaty treaty, PolityId leaver) =>
        DiplomaticInstrumentsTreaties.LeaveTreaty(world, telemetry, treaty, leaver);

    public static Supranational CreateOrg(
        WorldState world,
        WorldTelemetry telemetry,
        string name,
        string? continentHint,
        IEnumerable<PolityId> members,
        SupranationalKind kind,
        SupranationalCharter? charter = null) =>
        DiplomaticInstrumentsOrgs.CreateOrg(world, telemetry, name, continentHint, members, kind, charter);

    public static bool LeaveOrg(WorldState world, WorldTelemetry telemetry, Supranational org, PolityId leaver) =>
        DiplomaticInstrumentsOrgs.LeaveOrg(world, telemetry, org, leaver);

    public static War? DeclareWar(WorldState world, WorldTelemetry telemetry, PolityId attacker, PolityId defender) =>
        DiplomaticInstrumentsWar.DeclareWar(world, telemetry, attacker, defender);

    public static bool JoinTreaty(WorldState world, WorldTelemetry telemetry, Treaty treaty, PolityId joiner)
    {
        if (!treaty.Active || Treaty.IsDirected(treaty.Kind) || treaty.Members.Contains(joiner))
        {
            return false;
        }

        if (treaty.Members.Any(m => world.AreAtWar(m, joiner)))
        {
            return false;
        }

        treaty.Members.Add(joiner);
        telemetry.TreatyJoins++;
        foreach (var m in treaty.Members)
        {
            if (m != joiner)
            {
                world.Relations.Adjust(joiner, m, RelationBoost(treaty.Kind) * 0.5);
            }
        }

        world.AddEvent(
            GeoEventKind.TreatyJoined,
            $"{world.Polity(joiner).Name} joined {treaty.Name}",
            joiner);
        return true;
    }

    public static bool JoinOrg(WorldState world, WorldTelemetry telemetry, Supranational org, PolityId joiner)
    {
        if (DiplomaticRules.EvaluateOrgJoin(world, org, joiner) != TreatyRefusal.Accepted)
        {
            return false;
        }

        org.MemberIds.Add(joiner);
        telemetry.OrgJoins++;
        foreach (var tid in org.LinkedTreatyIds)
        {
            var t = world.Treaties.FirstOrDefault(x => x.Id == tid && x.Active);
            if (t is not null)
            {
                JoinTreaty(world, telemetry, t, joiner);
            }
        }

        world.AddEvent(
            GeoEventKind.OrgJoined,
            $"{world.Polity(joiner).Name} joined {org.Name}",
            joiner);
        return true;
    }

    internal static void BoostRelationsAmong(WorldState world, IEnumerable<PolityId> members, double boost)
    {
        var list = members.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            for (var j = i + 1; j < list.Count; j++)
            {
                world.Relations.Adjust(list[i], list[j], boost);
            }
        }
    }

    internal static double RelationBoost(TreatyKind kind) => kind switch
    {
        TreatyKind.Alliance => 20,
        TreatyKind.MilitaryAccess => 10,
        TreatyKind.EconomicPartnership => 8,
        TreatyKind.CommonMarket => 12,
        TreatyKind.ResearchPartnership => 6,
        TreatyKind.EconomicAid => 5,
        TreatyKind.CulturalExchanges => 4,
        TreatyKind.WeaponTrade => 7,
        _ => 2,
    };

    internal static void EmitFormed(WorldState world, Treaty treaty)
    {
        var kind = treaty.Kind switch
        {
            TreatyKind.Alliance => GeoEventKind.AllianceFormed,
            TreatyKind.EconomicPartnership or TreatyKind.CommonMarket or TreatyKind.CulturalExchanges
                or TreatyKind.WeaponTrade => GeoEventKind.TradeSigned,
            _ => GeoEventKind.TreatyFormed,
        };
        world.AddEvent(kind, $"Treaty formed: {treaty.Name} ({treaty.Kind})", treaty.Creator);
    }

    internal static string DefaultName(WorldState world, TreatyKind kind, PolityId creator) =>
        $"{world.Polity(creator).Name} {kind} #{world.NextTreatyId}";
}
