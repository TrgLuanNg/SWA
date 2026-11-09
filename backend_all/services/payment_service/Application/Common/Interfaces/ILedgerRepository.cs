using PaymentService.Domain;

namespace PaymentService.Application.Common.Interfaces;

public interface ILedgerRepository
{
    Task<JournalEntry?> FindByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<string, Account>> GetAccountsAsync(IEnumerable<string> numbers, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Account>> GetAllAccountsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JournalEntry>> GetRecentEntriesAsync(int limit, CancellationToken cancellationToken = default);
    Task<decimal> GetDriverEarningsAsync(string driverId, CancellationToken cancellationToken = default);
    void Add(JournalEntry entry);
    // Commit the journal, postings and all account balances atomically.
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
