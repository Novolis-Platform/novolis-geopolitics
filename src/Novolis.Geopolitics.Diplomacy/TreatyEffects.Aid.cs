using Novolis.Geopolitics.Core;

namespace Novolis.Geopolitics.Diplomacy;

internal static class TreatyEffectsAid
{
    internal static void ApplyEconomicAid(WorldState world, WorldTelemetry telemetry)
    {
        foreach (var aid in world.ActiveTreaties(TreatyKind.EconomicAid))
        {
            RunEconomicAidTreaty(world, telemetry, aid);
        }
    }

    private static void RunEconomicAidTreaty(WorldState world, WorldTelemetry telemetry, Treaty aid)
    {
        foreach (var donorId in aid.SideA)
        {
            TryTransferDonorAid(world, telemetry, aid, donorId);
        }
    }

    private static void TryTransferDonorAid(
        WorldState world,
        WorldTelemetry telemetry,
        Treaty aid,
        PolityId donorId)
    {
        var pledge = ComputeMonthlyAidPledge(world, donorId);
        if (pledge is null)
        {
            return;
        }

        var recipients = aid.SideB.ToList();
        if (recipients.Count == 0)
        {
            return;
        }

        ExecuteAidTransfer(world, telemetry, donorId, recipients, pledge.Value);
    }

    private static double? ComputeMonthlyAidPledge(WorldState world, PolityId donorId)
    {
        var donor = world.Polity(donorId);
        var monthlyBudget = donor.Gdp * donor.TaxRate / 12.0;
        var pledge = monthlyBudget * 0.01;
        if (pledge <= 0 || donor.Treasury < pledge)
        {
            return null;
        }

        return pledge;
    }

    private static void ExecuteAidTransfer(
        WorldState world,
        WorldTelemetry telemetry,
        PolityId donorId,
        List<PolityId> recipients,
        double pledge)
    {
        DebitDonorTreasury(world, donorId, pledge);
        var each = pledge / recipients.Count;
        foreach (var r in recipients)
        {
            CreditAidRecipient(world, donorId, r, each);
        }

        telemetry.EconomicAidTransferred += pledge;
    }

    private static void DebitDonorTreasury(WorldState world, PolityId donorId, double pledge)
    {
        world.Polity(donorId).Treasury -= pledge;
    }

    private static void CreditAidRecipient(WorldState world, PolityId donorId, PolityId recipientId, double each)
    {
        var recipient = world.Polity(recipientId);
        recipient.Treasury += each;
        SoftenRecipientCivic(recipient);
        world.Relations.Adjust(donorId, recipientId, 0.5);
    }

    private static void SoftenRecipientCivic(Polity recipient)
    {
        BumpApproval(recipient);
        BumpHumanDevelopment(recipient);
    }

    private static void BumpApproval(Polity recipient)
    {
        recipient.Civic.Approval = Math.Min(1, recipient.Civic.Approval + 0.002);
    }

    private static void BumpHumanDevelopment(Polity recipient)
    {
        recipient.Civic.HumanDevelopment = Math.Min(2, recipient.Civic.HumanDevelopment + 0.001);
    }
}