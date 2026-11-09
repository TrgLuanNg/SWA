using Microsoft.EntityFrameworkCore;
using PaymentService.Domain.Entities;
using PaymentService.Infrastructure.Persistence;

namespace PaymentService.Application.Services;

public record PostingRequest(string AccountNumber, decimal Amount, string Direction);

public record TripSettlementRequest(
    string TripId,
    string RiderId,
    string DriverId,
    decimal TotalFare,
    string Currency = "VND",
    string? IdempotencyKey = null
);

public record WalletTopUpRequest(
    string UserId,
    decimal Amount,
    string ReferenceId,
    string? IdempotencyKey = null
);

public class LedgerService
{
    private readonly PaymentDbContext _db;
    private readonly ILogger<LedgerService> _logger;

    public LedgerService(PaymentDbContext db, ILogger<LedgerService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<JournalEntry> RecordJournalEntryAsync(
        string idempotencyKey,
        string? referenceId,
        string description,
        List<PostingRequest> postingRequests)
    {
        // 1. Idempotency check
        var existing = await _db.JournalEntries
            .Include(j => j.Postings)
            .ThenInclude(p => p.Account)
            .FirstOrDefaultAsync(j => j.IdempotencyKey == idempotencyKey);

        if (existing != null)
        {
            _logger.LogInformation("Idempotent hit for key {IdempotencyKey}, returning existing record", idempotencyKey);
            return existing;
        }

        // 2. Validate double-entry equality (Sum Debit == Sum Credit)
        decimal totalDebits = 0;
        decimal totalCredits = 0;

        foreach (var p in postingRequests)
        {
            if (p.Amount <= 0)
                throw new ArgumentException($"Posting amount must be strictly positive: {p.Amount}");

            if (p.Direction.Equals(PostingDirection.Debit, StringComparison.OrdinalIgnoreCase))
                totalDebits += p.Amount;
            else if (p.Direction.Equals(PostingDirection.Credit, StringComparison.OrdinalIgnoreCase))
                totalCredits += p.Amount;
            else
                throw new ArgumentException($"Invalid direction: {p.Direction}. Must be DEBIT or CREDIT.");
        }

        if (totalDebits != totalCredits)
        {
            throw new InvalidOperationException($"Double-entry invariant violated: Debits ({totalDebits}) != Credits ({totalCredits})");
        }

        // 3. Load affected accounts
        var accountNumbers = postingRequests.Select(p => p.AccountNumber).Distinct().ToList();
        var accounts = await _db.Accounts
            .Where(a => accountNumbers.Contains(a.AccountNumber))
            .ToDictionaryAsync(a => a.AccountNumber);

        foreach (var accNo in accountNumbers)
        {
            if (!accounts.ContainsKey(accNo))
            {
                throw new KeyNotFoundException($"Account with number '{accNo}' does not exist in ledger.");
            }
        }

        // 4. Create Journal Entry and Postings
        var entry = new JournalEntry
        {
            IdempotencyKey = idempotencyKey,
            ReferenceId = referenceId,
            Description = description,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var req in postingRequests)
        {
            var account = accounts[req.AccountNumber];
            var dir = req.Direction.ToUpperInvariant();

            // Update account balance based on account type
            bool isDebit = dir == PostingDirection.Debit;
            if (account.Type == AccountType.Asset || account.Type == AccountType.Expense)
            {
                account.Balance += isDebit ? req.Amount : -req.Amount;
            }
            else // Liability, Equity, Revenue
            {
                account.Balance += isDebit ? -req.Amount : req.Amount;
            }

            entry.Postings.Add(new Posting
            {
                JournalEntryId = entry.Id,
                AccountId = account.Id,
                Amount = req.Amount,
                Direction = dir,
                CreatedAt = DateTime.UtcNow,
                Account = account
            });
        }

        _db.JournalEntries.Add(entry);
        await _db.SaveChangesAsync();

        _logger.LogInformation("Successfully recorded balanced journal entry {EntryId} for ref {RefId}", entry.Id, referenceId);
        return entry;
    }

    public async Task<JournalEntry> SettleTripAsync(TripSettlementRequest req)
    {
        var idempotencyKey = req.IdempotencyKey ?? $"trip-settle-{req.TripId}";
        
        // 20% platform commission, 80% driver payout
        decimal commissionRate = 0.20m;
        decimal commissionAmount = Math.Round(req.TotalFare * commissionRate, 2);
        decimal driverAmount = req.TotalFare - commissionAmount;

        var postings = new List<PostingRequest>
        {
            // Debit Rider's wallet liability (reduces platform debt to rider)
            new("2010", req.TotalFare, PostingDirection.Debit),
            // Credit Driver's payable liability (increases platform debt to driver)
            new("2020", driverAmount, PostingDirection.Credit),
            // Credit Platform commission revenue
            new("4010", commissionAmount, PostingDirection.Credit)
        };

        return await RecordJournalEntryAsync(
            idempotencyKey,
            req.TripId,
            $"Trip settlement for Trip {req.TripId} (Driver {req.DriverId}): Total {req.TotalFare} VND (Driver: {driverAmount}, Platform: {commissionAmount})",
            postings
        );
    }

    public async Task<decimal> GetDriverEarningsAsync(string driverId)
    {
        var entries = await _db.JournalEntries
            .Include(j => j.Postings)
            .ThenInclude(p => p.Account)
            .Where(j => j.Description.Contains($"Driver {driverId}") && j.Description.Contains("Trip settlement"))
            .ToListAsync();

        decimal total = 0;
        foreach (var entry in entries)
        {
            var p = entry.Postings.FirstOrDefault(x => x.Account != null && x.Account.AccountNumber == "2020" && x.Direction == PostingDirection.Credit);
            if (p != null) total += p.Amount;
        }
        return total;
    }

    public async Task<JournalEntry> TopUpWalletAsync(WalletTopUpRequest req)
    {
        var idempotencyKey = req.IdempotencyKey ?? $"wallet-topup-{req.ReferenceId}";

        var postings = new List<PostingRequest>
        {
            // Platform Bank receives cash (Debit Asset)
            new("1010", req.Amount, PostingDirection.Debit),
            // Rider Wallet balance increases (Credit Liability)
            new("2010", req.Amount, PostingDirection.Credit)
        };

        return await RecordJournalEntryAsync(
            idempotencyKey,
            req.ReferenceId,
            $"Wallet top-up for User {req.UserId}: {req.Amount} VND",
            postings
        );
    }

    public async Task<List<Account>> GetAccountsAsync()
    {
        return await _db.Accounts.OrderBy(a => a.AccountNumber).ToListAsync();
    }

    public async Task<List<JournalEntry>> GetRecentJournalEntriesAsync(int limit = 50)
    {
        return await _db.JournalEntries
            .Include(j => j.Postings)
            .ThenInclude(p => p.Account)
            .OrderByDescending(j => j.CreatedAt)
            .Take(limit)
            .ToListAsync();
    }
}
