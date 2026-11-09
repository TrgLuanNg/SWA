namespace PaymentService.Application.DTOs;

public record TripSettlementRequest(
    string TripId,
    string RiderId,
    string DriverId,
    decimal TotalFare,
    string Currency = "VND",
    string? IdempotencyKey = null);

public record WalletTopUpRequest(
    string UserId,
    decimal Amount,
    string ReferenceId,
    string? IdempotencyKey = null);

public record AccountDto(Guid Id, string AccountNumber, string Name, string Type,
    decimal Balance, string Currency, DateTime CreatedAt);

public record PostingDto(Guid Id, Guid JournalEntryId, Guid AccountId, decimal Amount,
    string Direction, DateTime CreatedAt, AccountDto? Account);

public record JournalEntryDto(Guid Id, string IdempotencyKey, string? ReferenceId,
    string Description, DateTime CreatedAt, IReadOnlyList<PostingDto> Postings);
