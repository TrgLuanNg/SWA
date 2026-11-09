using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PaymentService.Application.Common.Exceptions;
using PaymentService.Application.DTOs;
using PaymentService.Application.Services;
using PaymentService.Domain;
using PaymentService.Infrastructure;
using PaymentService.Infrastructure.Repositories;
using Xunit;

namespace PaymentService.Tests;

public class LedgerPersistenceTests
{
    [Fact]
    public async Task Concurrent_balance_change_rolls_back_the_entire_losing_entry()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PaymentDbContext>().UseSqlite(connection).Options;
        await using (var setup = new PaymentDbContext(options))
        {
            await setup.Database.EnsureCreatedAsync();
            await setup.SeedDefaultsAsync();
        }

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
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PaymentDbContext>().UseSqlite(connection).Options;
        await using var db = new PaymentDbContext(options);
        await db.Database.EnsureCreatedAsync();
        await db.SeedDefaultsAsync();
        var service = new LedgerService(new LedgerRepository(db));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.TopUpWalletAsync(new WalletTopUpRequest("rider", 100, "ref"), cancellation.Token));
        Assert.Equal(0, await db.JournalEntries.CountAsync());
    }
}
