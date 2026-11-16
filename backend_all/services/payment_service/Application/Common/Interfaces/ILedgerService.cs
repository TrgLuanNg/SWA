using PaymentService.Application.DTOs.Requests;
using PaymentService.Application.DTOs.Responses;

namespace PaymentService.Application.Common.Interfaces;

public interface ILedgerService
{
    Task<JournalEntryDto> SettleTripAsync(TripSettlementRequest request, CancellationToken cancellationToken = default);
    Task<JournalEntryDto> TopUpWalletAsync(WalletTopUpRequest request, CancellationToken cancellationToken = default);
    Task<decimal> GetDriverEarningsAsync(string driverId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JournalEntryDto>> GetRecentJournalEntriesAsync(int limit = 50, CancellationToken cancellationToken = default);
}
