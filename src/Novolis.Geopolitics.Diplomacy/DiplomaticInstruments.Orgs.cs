using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Diplomacy;

internal static class DiplomaticInstrumentsOrgs
{
    internal static Supranational CreateOrg(
        WorldState world,
        WorldTelemetry telemetry,
        string name,
        string? continentHint,
        IEnumerable<PolityId> members,
        SupranationalKind kind,
        SupranationalCharter? charter = null)
    {
        charter ??= SupranationalCatalog.CharterFor(kind);
        var org = BuildSupranational(world, name, continentHint, members, kind, charter);
        world.Supranationals.Add(org);
        telemetry.OrgsCreated++;

        var list = org.MemberIds.ToList();
        LinkOrgInstruments(world, telemetry, org, list, name, kind);
        LogOrgFounded(world, list, name, kind);
        return org;
    }

    private static Supranational BuildSupranational(
        WorldState world,
        string name,
        string? continentHint,
        IEnumerable<PolityId> members,
        SupranationalKind kind,
        SupranationalCharter charter)
    {
        var org = new Supranational
        {
            Id = new SupranationalId(world.NextOrgId++),
            Name = name,
            Kind = kind,
            ContinentHint = continentHint,
            Charter = charter,
            Active = true,
        };
        foreach (var m in members)
        {
            org.MemberIds.Add(m);
        }

        return org;
    }

    private static void LinkOrgInstruments(
        WorldState world,
        WorldTelemetry telemetry,
        Supranational org,
        List<PolityId> list,
        string name,
        SupranationalKind kind)
    {
        if (list.Count < 2)
        {
            return;
        }

        var creator = list.OrderByDescending(id => world.Polity(id).Gdp).First();
        foreach (var (treatyKind, suffix) in SupranationalCatalog.LinkedInstruments(kind))
        {
            var t = DiplomaticInstrumentsTreaties.CreateMultilateral(world, telemetry, treatyKind, creator, list, -1,
                $"{name} {suffix}", org.Id);
            if (t is not null)
            {
                org.LinkedTreatyIds.Add(t.Id);
            }
        }
    }

    private static void LogOrgFounded(WorldState world, List<PolityId> list, string name, SupranationalKind kind)
    {
        world.AddEvent(
            GeoEventKind.TreatyFormed,
            $"Org founded: {name} ({SupranationalCatalog.ShortLabel(kind)})",
            list.Count > 0 ? list[0] : default);
    }

    internal static bool LeaveOrg(WorldState world, WorldTelemetry telemetry, Supranational org, PolityId leaver)
    {
        if (!org.Active || !org.MemberIds.Remove(leaver))
        {
            return false;
        }

        telemetry.OrgLeaves++;
        LeaveOrgTreaties(world, telemetry, org, leaver);
        PenalizeOrgDeparture(world, org, leaver);
        LogOrgLeave(world, org, leaver);
        DeactivateOrgIfTooSmall(org);
        return true;
    }

    private static void LeaveOrgTreaties(
        WorldState world,
        WorldTelemetry telemetry,
        Supranational org,
        PolityId leaver)
    {
        foreach (var tid in org.LinkedTreatyIds)
        {
            var t = world.Treaties.FirstOrDefault(x => x.Id == tid);
            if (t is not null && t.Contains(leaver))
            {
                DiplomaticInstrumentsTreaties.LeaveTreaty(world, telemetry, t, leaver);
            }
        }
    }

    private static void PenalizeOrgDeparture(WorldState world, Supranational org, PolityId leaver)
    {
        foreach (var m in org.MemberIds)
        {
            world.Relations.Adjust(leaver, m, -10);
        }
    }

    private static void LogOrgLeave(WorldState world, Supranational org, PolityId leaver)
    {
        world.AddEvent(
            GeoEventKind.OrgLeft,
            $"{world.Polity(leaver).Name} left {org.Name}",
            leaver);
    }

    private static void DeactivateOrgIfTooSmall(Supranational org)
    {
        if (org.MemberIds.Count < 2)
        {
            org.Active = false;
        }
    }
}