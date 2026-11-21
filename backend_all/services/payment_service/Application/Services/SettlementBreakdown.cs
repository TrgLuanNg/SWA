using PaymentService.Domain;

namespace PaymentService.Application.Services;

public record SettlementBreakdown(decimal Commission, decimal DriverAmount, IReadOnlyList<PostingInstruction> Postings);
