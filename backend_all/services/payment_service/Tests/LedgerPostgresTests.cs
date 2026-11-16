using Microsoft.EntityFrameworkCore;
using Npgsql;
using PaymentService.Application.Common.Exceptions;
using PaymentService.Application.DTOs;
using PaymentService.Application.Services;
using PaymentService.Domain;
using PaymentService.Infrastructure;
using PaymentService.Infrastructure.Repositories;
using Xunit;

namespace PaymentService.PostgresTests;

public class LedgerPostgresTests : IAsyncLifetime
{
    private TestDatabase _database = null!;

    public async Task InitializeAsync()
    {
        _database = new TestDatabase();
        await _database.InitializeAsync();
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    [Fact]
    public async Task Concurrent_balance_change_rolls_back_the_entire_losing_entry()
    {
        var options = _database.CreateOptions();
        await using var firstDb = new PaymentDbContext(options);
        await using var secondDb = new PaymentDbContext(options);
        var first = new LedgerRepository(firstDb);
        var second = new LedgerRepository(secondDb);
        var numbers = new[] { "1010", "2010" };
        var firstAccounts = await first.GetAccountsAsync(numbers);
        var secondAccounts = await second.GetAccountsAsync(numbers);
        var instructions = new PostingInstruction[] { new("1010", 100, "DEBIT"), new("2010", 100, "CREDIT") };
        first.Add(JournalEntry.Record("first", "ref-1", "topup", instructions, firstAccounts));
        second.Add(JournalEntry.Record("second", "ref-2", "topup", instructions, secondAccounts));
        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<PaymentConflictException>(() => second.SaveChangesAsync());

        await using var verify = new PaymentDbContext(options);
        Assert.Equal(1, await verify.JournalEntries.CountAsync());
        Assert.Equal(2, await verify.Postings.CountAsync());
        Assert.Equal(500000100m, (await verify.Accounts.SingleAsync(a => a.AccountNumber == "1010")).Balance);
        Assert.Equal(10000100m, (await verify.Accounts.SingleAsync(a => a.AccountNumber == "2010")).Balance);
    }

    [Fact]
    public async Task Cancelled_request_does_not_create_a_journal()
    {
        var options = _database.CreateOptions();
        await using var db = new PaymentDbContext(options);
        var service = new LedgerService(new LedgerRepository(db));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.TopUpWalletAsync(new WalletTopUpRequest("rider", 100, "ref"), cancellation.Token));
        Assert.Equal(0, await db.JournalEntries.CountAsync());
    }

    [Fact]
    public async Task Duplicate_idempotency_key_maps_postgres_unique_violation_to_payment_conflict()
    {
        var options = _database.CreateOptions();
        await using (var firstDb = new PaymentDbContext(options))
        {
            var first = new LedgerRepository(firstDb);
            var accounts = await first.GetAccountsAsync(["1010"]);
            // A debit and an equal credit on the same account keep the balance
            // unchanged, so the only database violation is the duplicate key.
            first.Add(JournalEntry.Record("duplicate-key", "ref-1", "net zero",
                [new("1010", 100, "DEBIT"), new("1010", 100, "CREDIT")], accounts));
            await first.SaveChangesAsync();
        }

        await using var secondDb = new PaymentDbContext(options);
        var second = new LedgerRepository(secondDb);
        var secondAccounts = await second.GetAccountsAsync(["1010"]);
        second.Add(JournalEntry.Record("duplicate-key", "ref-2", "net zero",
            [new("1010", 50, "DEBIT"), new("1010", 50, "CREDIT")], secondAccounts));

        var conflict = await Assert.ThrowsAsync<PaymentConflictException>(() => second.SaveChangesAsync());
        var dbUpdate = Assert.IsType<DbUpdateException>(conflict.InnerException);
        var postgres = Assert.IsType<PostgresException>(dbUpdate.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);

        await using var verify = new PaymentDbContext(options);
        Assert.Equal(1, await verify.JournalEntries.CountAsync());
        Assert.Equal(500000000m, (await verify.Accounts.SingleAsync(a => a.AccountNumber == "1010")).Balance);
    }

    [Fact]
    public async Task Invalid_service_input_does_not_write_to_postgres()
    {
        var options = _database.CreateOptions();
        await using var db = new PaymentDbContext(options);
        var service = new LedgerService(new LedgerRepository(db));

        await Assert.ThrowsAsync<LedgerValidationException>(() =>
            service.TopUpWalletAsync(new WalletTopUpRequest("rider", 1.001m, "ref")));
        await Assert.ThrowsAsync<LedgerValidationException>(() =>
            service.SettleTripAsync(new TripSettlementRequest("trip", "rider", "driver", 100, "USD")));
        await Assert.ThrowsAsync<LedgerValidationException>(() =>
            service.SettleTripAsync(new TripSettlementRequest("trip", "rider", "", 100)));

        Assert.Equal(0, await db.JournalEntries.CountAsync());
    }
}
