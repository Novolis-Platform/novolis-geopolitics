using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Diplomacy;

internal static class DiplomaticRulesBilateral
{
    internal static TreatyRefusal Evaluate(
        WorldState world,
        TreatyKind kind,
        PolityId proposer,
        PolityId responder)
    {
        var profile = EvaluateBilateralProfile(world, kind, proposer, responder);
        if (profile != TreatyRefusal.Accepted)
        {
            return profile;
        }

        var a = world.Polity(proposer);
        var b = world.Polity(responder);
        var rel = world.Relations.Get(proposer, responder);
        if (rel < BilateralRelationBar(kind, a, b))
        {
            return TreatyRefusal.RelationsTooLow;
        }

        var stability = RefuseDeepTieIfUnstable(kind, b);
        if (stability != TreatyRefusal.Accepted)
        {
            return stability;
        }

        var friends = RefuseIfHostileWithProposerAllies(world, kind, proposer, responder);
        if (friends != TreatyRefusal.Accepted)
        {
            return friends;
        }

        var afford = RefuseAidIfBroke(kind, a);
        if (afford != TreatyRefusal.Accepted)
        {
            return afford;
        }

        return RefuseDeepTieIfPowerSkewed(kind, a, b);
    }

    private static TreatyRefusal EvaluateBilateralProfile(
        WorldState world,
        TreatyKind kind,
        PolityId proposer,
        PolityId responder)
    {
        if (proposer == responder)
        {
            return TreatyRefusal.WrongProfile;
        }

        if (world.HaveTreaty(proposer, responder, kind))
        {
            return TreatyRefusal.AlreadyBound;
        }

        if (kind is TreatyKind.EconomicEmbargo or TreatyKind.WeaponTradeEmbargo)
        {
            return TreatyRefusal.Accepted;
        }

        if (kind == TreatyKind.Peace)
        {
            var atWar = world.AreAtWar(proposer, responder);
            return atWar || world.HaveTreaty(proposer, responder, TreatyKind.Peace)
                ? TreatyRefusal.Accepted
                : TreatyRefusal.WrongProfile;
        }

        return world.AreAtWar(proposer, responder) ? TreatyRefusal.AtWar : TreatyRefusal.Accepted;
    }

    private static double BilateralRelationBar(TreatyKind kind, Polity a, Polity b)
    {
        var relationBar = MinRelationFor(kind);
        if (kind is not (TreatyKind.Alliance or TreatyKind.MilitaryAccess or TreatyKind.CommonMarket))
        {
            return relationBar;
        }

        relationBar -= GovernmentRules.AllianceRelationBonus(b.Government);
        relationBar -= GovernmentRules.AllianceRelationBonus(a.Government) * 0.5;
        return relationBar;
    }

    private static TreatyRefusal RefuseDeepTieIfUnstable(TreatyKind kind, Polity b)
    {
        if ((b.Stability < 0.25 || b.Civic.Legitimacy < 0.22)
            && kind is TreatyKind.Alliance or TreatyKind.CommonMarket)
        {
            return TreatyRefusal.Unstable;
        }

        return TreatyRefusal.Accepted;
    }

    private static TreatyRefusal RefuseIfHostileWithProposerAllies(
        WorldState world,
        TreatyKind kind,
        PolityId proposer,
        PolityId responder)
    {
        if (kind is not (TreatyKind.Alliance or TreatyKind.MilitaryAccess or TreatyKind.CommonMarket))
        {
            return TreatyRefusal.Accepted;
        }

        foreach (var allyT in world.TreatiesContaining(proposer, TreatyKind.Alliance))
        {
            foreach (var friend in allyT.Members.Where(m => m != proposer))
            {
                if (world.Relations.Get(responder, friend) < -35)
                {
                    return TreatyRefusal.HostileWithFriend;
                }
            }
        }

        return TreatyRefusal.Accepted;
    }

    private static TreatyRefusal RefuseAidIfBroke(TreatyKind kind, Polity a)
    {
        if (kind is TreatyKind.EconomicAid && a.Treasury < a.Gdp * 0.02)
        {
            return TreatyRefusal.CannotAfford;
        }

        return TreatyRefusal.Accepted;
    }

    private static TreatyRefusal RefuseDeepTieIfPowerSkewed(TreatyKind kind, Polity a, Polity b)
    {
        if (kind is not (TreatyKind.Alliance or TreatyKind.CommonMarket))
        {
            return TreatyRefusal.Accepted;
        }

        var ratio = a.PowerScore / Math.Max(1, b.PowerScore);
        return ratio > 8 || ratio < 0.12 ? TreatyRefusal.PowerImbalance : TreatyRefusal.Accepted;
    }
}