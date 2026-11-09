using Microsoft.EntityFrameworkCore;
using Npgsql;
using PaymentService.Application.Common.Exceptions;
using PaymentService.Application.Common.Interfaces;
using PaymentService.Domain;

namespace PaymentService.Infrastructure.Repositories;

public sealed class LedgerRepository(PaymentDbContext db) : ILedgerRepository
{
    private IQueryable<JournalEntry> Entries => db.JournalEntries.Include(j => j.Postings).ThenInclude(p => p.Account);

    public Task<JournalEntry?> FindByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default) =>
        Entries.AsNoTracking().FirstOrDefaultAsync(j => j.IdempotencyKey == key, cancellationToken);

    public async Task<IReadOnlyDictionary<string, Account>> GetAccountsAsync(IEnumerable<string> numbers, CancellationToken cancellationToken = default) =>
        await db.Accounts.Where(a => numbers.Contains(a.AccountNumber)).ToDictionaryAsync(a => a.AccountNumber, cancellationToken);

    public async Task<IReadOnlyList<Account>> GetAllAccountsAsync(CancellationToken cancellationToken = default) =>
        await db.Accounts.AsNoTracking().OrderBy(a => a.AccountNumber).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<JournalEntry>> GetRecentEntriesAsync(int limit, CancellationToken cancellationToken = default) =>
        await Entries.AsNoTracking().OrderByDescending(j => j.CreatedAt).Take(limit).ToListAsync(cancellationToken);

    public async Task<decimal> GetDriverEarningsAsync(string driverId, CancellationToken cancellationToken = default)
    {
        // Keep existing ledger rows readable without introducing a schema migration.
        var amounts = await db.Postings.AsNoTracking()
            .Where(p => p.Account!.AccountNumber == "2020" && p.Direction == PostingDirection.Credit &&
                db.JournalEntries.Any(j => j.Id == p.JournalEntryId && j.Description.StartsWith("Trip settlement for Trip ") &&
                    j.Description.Contains($"(Driver {driverId}):")))
            .Select(p => p.Amount).ToListAsync(cancellationToken);
        return amounts.Sum();
    }

    public void Add(JournalEntry entry) => db.JournalEntries.Add(entry);

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new PaymentConflictException("Account balances changed concurrently. Retry the request with the same idempotency key.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new PaymentConflictException("The idempotency key is already being processed. Retry with the same key.", ex);
        }
    }
}
