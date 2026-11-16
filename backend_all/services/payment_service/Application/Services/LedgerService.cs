using PaymentService.Application.Common;
using PaymentService.Application.Common.Interfaces;
using PaymentService.Application.DTOs.Requests;
using PaymentService.Application.DTOs.Responses;
using PaymentService.Domain;

namespace PaymentService.Application.Services;

public sealed class LedgerService(ILedgerRepository repository) : ILedgerService
{
    public async Task<JournalEntryDto> SettleTripAsync(TripSettlementRequest request, CancellationToken cancellationToken = default)
    {
        PaymentRequestGuard.Required(request.TripId, nameof(request.TripId), 128);
        PaymentRequestGuard.Required(request.RiderId, nameof(request.RiderId), 128);
        PaymentRequestGuard.Required(request.DriverId, nameof(request.DriverId), 128);
        var settlement = SettlementPolicy.Calculate(request.TotalFare, request.Currency);
        return await RecordAsync(
            request.IdempotencyKey ?? $"trip-settle-{request.TripId}",
            request.TripId,
            $"Trip settlement for Trip {request.TripId} (Driver {request.DriverId}): Total {request.TotalFare} VND (Driver: {settlement.DriverAmount}, Platform: {settlement.Commission})",
            settlement.Postings, cancellationToken);
    }

    public async Task<JournalEntryDto> TopUpWalletAsync(WalletTopUpRequest request, CancellationToken cancellationToken = default)
    {
        PaymentRequestGuard.Required(request.UserId, nameof(request.UserId), 128);
        PaymentRequestGuard.Required(request.ReferenceId, nameof(request.ReferenceId), 128);
        PaymentRequestGuard.PositiveAmount(request.Amount);
        return await RecordAsync(
            request.IdempotencyKey ?? $"wallet-topup-{request.ReferenceId}", request.ReferenceId,
            $"Wallet top-up for User {request.UserId}: {request.Amount} VND",
            [new("1010", request.Amount, PostingDirection.Debit), new("2010", request.Amount, PostingDirection.Credit)],
            cancellationToken);
    }

    private async Task<JournalEntryDto> RecordAsync(string key, string referenceId, string description,
        IReadOnlyList<PostingInstruction> postings, CancellationToken cancellationToken)
    {
        PaymentRequestGuard.Required(key, "IdempotencyKey", 128);
        var existing = await repository.FindByIdempotencyKeyAsync(key, cancellationToken);
        if (existing != null) return ToDto(existing);

        var accounts = await repository.GetAccountsAsync(postings.Select(p => p.AccountNumber).Distinct(), cancellationToken);
        var entry = JournalEntry.Record(key, referenceId, description, postings, accounts);
        repository.Add(entry);
        await repository.SaveChangesAsync(cancellationToken);
        return ToDto(entry);
    }

    public Task<decimal> GetDriverEarningsAsync(string driverId, CancellationToken cancellationToken = default)
    {
        PaymentRequestGuard.Required(driverId, nameof(driverId), 128);
        return repository.GetDriverEarningsAsync(driverId, cancellationToken);
    }

    public async Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken cancellationToken = default) =>
        (await repository.GetAllAccountsAsync(cancellationToken)).Select(ToDto).ToList();

    public async Task<IReadOnlyList<JournalEntryDto>> GetRecentJournalEntriesAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 1000)
            throw new LedgerValidationException("Limit must be between 1 and 1000.");
        return (await repository.GetRecentEntriesAsync(limit, cancellationToken)).Select(ToDto).ToList();
    }

    private static AccountDto ToDto(Account account) => new(account.Id, account.AccountNumber, account.Name,
        account.Type, account.Balance, account.Currency, account.CreatedAt);

    private static JournalEntryDto ToDto(JournalEntry entry) => new(entry.Id, entry.IdempotencyKey,
        entry.ReferenceId, entry.Description, entry.CreatedAt, entry.Postings.Select(p => new PostingDto(
            p.Id, p.JournalEntryId, p.AccountId, p.Amount, p.Direction, p.CreatedAt,
            p.Account == null ? null : ToDto(p.Account))).ToList());
}
