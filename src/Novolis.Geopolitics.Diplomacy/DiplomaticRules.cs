using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Diplomacy;

/// <summary>Acceptance / refusal checks for bilateral treaties and org joins.</summary>
public static class DiplomaticRules
{
    public static TreatyRefusal EvaluateBilateral(
        WorldState world,
        TreatyKind kind,
        PolityId proposer,
        PolityId responder) =>
        DiplomaticRulesBilateral.Evaluate(world, kind, proposer, responder);

    public static TreatyRefusal EvaluateOrgJoin(WorldState world, Supranational org, PolityId joiner) =>
        DiplomaticRulesOrgJoin.Evaluate(world, org, joiner);

    public static double MinRelationFor(TreatyKind kind) => kind switch
    {
        TreatyKind.Peace => -100,
        TreatyKind.EconomicEmbargo or TreatyKind.WeaponTradeEmbargo => -100,
        TreatyKind.CulturalExchanges => 15,
        TreatyKind.EconomicPartnership => 25,
        TreatyKind.EconomicAid => 10,
        TreatyKind.CommonMarket => 35,
        TreatyKind.ResearchPartnership => 30,
        TreatyKind.MilitaryAccess => 40,
        TreatyKind.WeaponTrade => 35,
        TreatyKind.Alliance => 50,
        _ => 20,
    };

    public static bool WouldAcceptBilateral(WorldState world, TreatyKind kind, PolityId proposer, PolityId responder) =>
        EvaluateBilateral(world, kind, proposer, responder) == TreatyRefusal.Accepted;

    public static bool WouldAcceptOrgJoin(WorldState world, Supranational org, PolityId joiner) =>
        EvaluateOrgJoin(world, org, joiner) == TreatyRefusal.Accepted;
}
