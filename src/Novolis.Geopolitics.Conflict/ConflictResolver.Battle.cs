using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Conflict;

internal static class ConflictResolverCombat
{
    internal readonly record struct BattleForces(double Attacker, double Defender);

    internal static BattleForces ComputeBattleForces(
        WorldState world,
        War war,
        ProvinceId from,
        ProvinceId to,
        Polity attacker,
        Polity defender,
        Province target)
    {
        var atkForce = attacker.Military.Land * 0.7
                       + attacker.Military.Air * 0.4
                       + (target.Coastal ? attacker.Military.Naval * 0.5 : 0);
        var defForce = defender.Military.Land * 0.7
                       + defender.Military.Air * 0.35
                       + (target.Coastal ? defender.Military.Naval * 0.45 : 0);
        atkForce *= 1.0 + attacker.TechLevel * 0.1;
        defForce *= 1.0 + defender.TechLevel * 0.1;
        defForce *= 1.15;

        var stagingOwner = world.Province(from).OwnerId;
        if (stagingOwner != war.Attacker && world.HasMilitaryAccess(war.Attacker, stagingOwner))
        {
            atkForce *= 1.08;
        }

        return new BattleForces(atkForce, defForce);
    }

    internal static void ApplyBattleCasualties(Random rng, Polity attacker, Polity defender)
    {
        var lossFactor = 0.004 + rng.NextDouble() * 0.006;
        ScaleLandToFraction(attacker, 1.0 - lossFactor);
        ScaleLandToFraction(defender, 1.0 - lossFactor * 0.9);
    }

    private static void ScaleLandToFraction(Polity polity, double retain)
    {
        polity.Military.Land = Math.Max(1, polity.Military.Land * retain);
    }

    internal static bool AttackerWinsBattle(Random rng, double atkForce, double defForce)
    {
        var roll = rng.NextDouble();
        var atkScore = atkForce * (0.85 + roll * 0.3);
        var defScore = defForce * (0.85 + rng.NextDouble() * 0.3);
        return atkScore > defScore;
    }

    internal static void ApplyProvinceCapture(
        WorldState world,
        War war,
        Polity attacker,
        Polity defender,
        Province target,
        ProvinceId from,
        PolityId previousOwner)
    {
        TransferOwnership(war, target);
        ApplyCaptureMorale(attacker, defender);
        world.Relations.Adjust(war.Attacker, war.Defender, -2);
        LogProvinceCaptured(world, war, attacker, defender, target);

        _ = previousOwner;
        _ = from;
    }

    private static void TransferOwnership(War war, Province target)
    {
        AssignProvinceOwner(target, war.Attacker);
        war.ProvincesTakenByAttacker++;
    }

    private static void AssignProvinceOwner(Province target, PolityId owner)
    {
        target.OwnerId = owner;
    }

    private static void ApplyCaptureMorale(Polity attacker, Polity defender)
    {
        BumpAttackerMorale(attacker);
        DentDefenderMorale(defender);
    }

    private static void BumpAttackerMorale(Polity attacker)
    {
        attacker.Stability = Math.Min(1.0, attacker.Stability + 0.01);
    }

    private static void DentDefenderMorale(Polity defender)
    {
        defender.Stability = Math.Max(0.05, defender.Stability - 0.03);
    }

    private static void LogProvinceCaptured(
        WorldState world,
        War war,
        Polity attacker,
        Polity defender,
        Province target)
    {
        world.AddEvent(
            GeoEventKind.ProvinceCaptured,
            $"{attacker.Name} took {target.Name} from {defender.Name}",
            war.Attacker,
            war.Defender,
            target.Id);
    }
}