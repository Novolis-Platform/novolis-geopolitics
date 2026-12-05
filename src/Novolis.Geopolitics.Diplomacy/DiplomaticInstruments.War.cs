using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Diplomacy;

internal static class DiplomaticInstrumentsWar
{
    internal static War? DeclareWar(WorldState world, WorldTelemetry telemetry, PolityId attacker, PolityId defender)
    {
        if (attacker == defender || world.AreAtWar(attacker, defender))
        {
            return null;
        }

        if (!InvalidateRecentPeace(world, attacker, defender))
        {
            return null;
        }

        if (world.AreAllied(attacker, defender))
        {
            return null;
        }

        var war = RegisterWar(world, telemetry, attacker, defender);
        RallyDefenderAllies(world, telemetry, defender, attacker);
        return war;
    }

    private static bool InvalidateRecentPeace(WorldState world, PolityId attacker, PolityId defender)
    {
        if (!world.HaveTreaty(attacker, defender, TreatyKind.Peace))
        {
            return true;
        }

        var peace = world.FindSharedTreaty(attacker, defender, TreatyKind.Peace);
        if (peace is not null && world.Day - peace.SignedDay < 180)
        {
            return false;
        }

        if (peace is not null)
        {
            peace.Active = false;
        }

        return true;
    }

    private static War RegisterWar(
        WorldState world,
        WorldTelemetry telemetry,
        PolityId attacker,
        PolityId defender)
    {
        var war = NewWarRecord(world, attacker, defender);
        TrackWarStart(world, telemetry, war);
        LogWarDeclared(world, attacker, defender);
        return war;
    }

    private static War NewWarRecord(WorldState world, PolityId attacker, PolityId defender) =>
        new War
        {
            Id = world.NextWarId++,
            Attacker = attacker,
            Defender = defender,
            StartedDay = world.Day,
            Active = true,
        };

    private static void TrackWarStart(WorldState world, WorldTelemetry telemetry, War war)
    {
        world.Wars.Add(war);
        telemetry.WarsStarted++;
    }

    private static void LogWarDeclared(WorldState world, PolityId attacker, PolityId defender)
    {
        world.Relations.Set(attacker, defender, Math.Min(world.Relations.Get(attacker, defender), -40));
        world.AddEvent(
            GeoEventKind.WarDeclared,
            $"War: {world.Polity(attacker).Name} → {world.Polity(defender).Name}",
            attacker,
            defender);
    }

    private static void RallyDefenderAllies(
        WorldState world,
        WorldTelemetry telemetry,
        PolityId defender,
        PolityId attacker)
    {
        foreach (var allyTreaty in world.TreatiesContaining(defender, TreatyKind.Alliance).ToList())
        {
            foreach (var ally in allyTreaty.Members.Where(m => m != defender).ToList())
            {
                TryJoinWarAsAlly(world, telemetry, ally, defender, attacker);
            }
        }
    }

    private static void TryJoinWarAsAlly(
        WorldState world,
        WorldTelemetry telemetry,
        PolityId ally,
        PolityId defender,
        PolityId attacker)
    {
        if (ally == attacker || world.AreAtWar(ally, attacker))
        {
            return;
        }

        if (world.Relations.Get(ally, defender) >= 40 && world.Relations.Get(ally, attacker) < 15)
        {
            DiplomaticInstrumentsWar.DeclareWar(world, telemetry, ally, attacker);
        }
    }
}