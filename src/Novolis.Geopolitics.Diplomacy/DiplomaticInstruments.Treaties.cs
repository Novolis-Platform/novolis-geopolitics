using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Diplomacy;

internal static class DiplomaticInstrumentsTreaties
{
    internal static Treaty? CreateMultilateral(
        WorldState world,
        WorldTelemetry telemetry,
        TreatyKind kind,
        PolityId creator,
        IEnumerable<PolityId> members,
        int durationDays,
        string? name = null,
        SupranationalId? linkedOrg = null)
    {
        if (Treaty.IsDirected(kind))
        {
            throw new ArgumentException("Use CreateDirected for directed treaty kinds.", nameof(kind));
        }

        var memberSet = members.ToHashSet();
        if (memberSet.Count < 2 || MembersAtWar(world, memberSet, kind))
        {
            return null;
        }

        var treaty = BuildMultilateralTreaty(world, kind, creator, memberSet, durationDays, name, linkedOrg);
        RegisterMultilateralTreaty(world, telemetry, treaty);
        return treaty;
    }

    private static bool MembersAtWar(WorldState world, HashSet<PolityId> memberSet, TreatyKind kind)
    {
        foreach (var x in memberSet)
        {
            foreach (var y in memberSet)
            {
                if (x.Value >= y.Value)
                {
                    continue;
                }

                if (world.AreAtWar(x, y) && kind is not TreatyKind.EconomicEmbargo)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static Treaty BuildMultilateralTreaty(
        WorldState world,
        TreatyKind kind,
        PolityId creator,
        HashSet<PolityId> memberSet,
        int durationDays,
        string? name,
        SupranationalId? linkedOrg)
    {
        var treaty = new Treaty
        {
            Id = world.NextTreatyId++,
            Name = name ?? DiplomaticInstruments.DefaultName(world, kind, creator),
            Kind = kind,
            Creator = creator,
            SignedDay = world.Day,
            ExpiresDay = durationDays < 0 ? -1 : world.Day + durationDays,
            Active = true,
            LinkedOrgId = linkedOrg,
        };
        foreach (var m in memberSet)
        {
            treaty.Members.Add(m);
        }

        return treaty;
    }

    private static void RegisterMultilateralTreaty(WorldState world, WorldTelemetry telemetry, Treaty treaty)
    {
        world.Treaties.Add(treaty);
        telemetry.TreatiesSigned++;
        DiplomaticInstruments.BoostRelationsAmong(world, treaty.Members, DiplomaticInstruments.RelationBoost(treaty.Kind));
        DiplomaticInstruments.EmitFormed(world, treaty);
    }

    internal static Treaty? CreateDirected(
        WorldState world,
        WorldTelemetry telemetry,
        TreatyKind kind,
        PolityId sideA,
        PolityId sideB,
        int durationDays,
        string? name = null)
    {
        if (!Treaty.IsDirected(kind) || sideA == sideB || world.HaveTreaty(sideA, sideB, kind))
        {
            return null;
        }

        var treaty = BuildDirectedTreaty(world, kind, sideA, sideB, durationDays, name);
        world.Treaties.Add(treaty);
        telemetry.TreatiesSigned++;
        ApplyDirectedTreatyEffects(world, treaty, sideA, sideB);
        return treaty;
    }

    private static Treaty BuildDirectedTreaty(
        WorldState world,
        TreatyKind kind,
        PolityId sideA,
        PolityId sideB,
        int durationDays,
        string? name)
    {
        var treaty = new Treaty
        {
            Id = world.NextTreatyId++,
            Name = name ?? DiplomaticInstruments.DefaultName(world, kind, sideA),
            Kind = kind,
            Creator = sideA,
            SignedDay = world.Day,
            ExpiresDay = durationDays < 0 ? -1 : world.Day + durationDays,
            Active = true,
        };
        treaty.SideA.Add(sideA);
        treaty.SideB.Add(sideB);
        return treaty;
    }

    private static void ApplyDirectedTreatyEffects(
        WorldState world,
        Treaty treaty,
        PolityId sideA,
        PolityId sideB)
    {
        if (treaty.Kind is not (TreatyKind.EconomicEmbargo or TreatyKind.WeaponTradeEmbargo))
        {
            return;
        }

        world.Relations.Adjust(sideA, sideB, -12);
        world.AddEvent(
            GeoEventKind.EmbargoImposed,
            $"{treaty.Name}: {world.Polity(sideA).Name} ↔ {world.Polity(sideB).Name}",
            sideA,
            sideB);
    }

    internal static bool LeaveTreaty(WorldState world, WorldTelemetry telemetry, Treaty treaty, PolityId leaver)
    {
        if (!treaty.Active || !treaty.Contains(leaver))
        {
            return false;
        }

        if (Treaty.IsDirected(treaty.Kind))
        {
            LeaveDirectedTreaty(treaty, leaver);
        }
        else
        {
            LeaveMultilateralTreaty(world, treaty, leaver);
        }

        LogTreatyLeave(world, telemetry, treaty, leaver);
        return true;
    }

    private static void LeaveDirectedTreaty(Treaty treaty, PolityId leaver)
    {
        treaty.SideA.Remove(leaver);
        treaty.SideB.Remove(leaver);
        if (treaty.SideA.Count == 0 || treaty.SideB.Count == 0)
        {
            treaty.Active = false;
        }
    }

    private static void LeaveMultilateralTreaty(WorldState world, Treaty treaty, PolityId leaver)
    {
        treaty.Members.Remove(leaver);
        foreach (var m in treaty.Members)
        {
            world.Relations.Adjust(leaver, m, -10);
        }

        if (treaty.Members.Count < 2)
        {
            treaty.Active = false;
        }
    }

    private static void LogTreatyLeave(WorldState world, WorldTelemetry telemetry, Treaty treaty, PolityId leaver)
    {
        telemetry.TreatyLeaves++;
        world.AddEvent(
            GeoEventKind.TreatyLeft,
            $"{world.Polity(leaver).Name} left {treaty.Name}",
            leaver);

        if (treaty.Kind == TreatyKind.Alliance && !treaty.Active)
        {
            world.AddEvent(GeoEventKind.AllianceBroken, $"{treaty.Name} dissolved");
        }
    }
}