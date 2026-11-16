using PaymentService.Application.Common;
using PaymentService.Domain;

namespace PaymentService.Application.Services;

public record SettlementBreakdown(decimal Commission, decimal DriverAmount, IReadOnlyList<PostingInstruction> Postings);

public static class SettlementPolicy
{
    public static SettlementBreakdown Calculate(decimal totalFare, string currency)
    {
        PaymentRequestGuard.Currency(currency);
        PaymentRequestGuard.PositiveAmount(totalFare);
        var commission = decimal.Round(totalFare * 0.20m, 2);
        var postings = new List<PostingInstruction>
        {
            new("2010", totalFare, PostingDirection.Debit),
            new("2020", totalFare - commission, PostingDirection.Credit)
        };
        if (commission > 0)
            postings.Add(new("4010", commission, PostingDirection.Credit));
        return new SettlementBreakdown(commission, totalFare - commission, postings);
    }
}
