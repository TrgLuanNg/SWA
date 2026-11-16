using PaymentService.Domain;
using Xunit;

namespace PaymentService.PostgresTests;

public class LedgerDomainTests
{
    [Theory]
    [InlineData(AccountType.Asset, 110)]
    [InlineData(AccountType.Expense, 110)]
    [InlineData(AccountType.Liability, 90)]
    [InlineData(AccountType.Equity, 90)]
    [InlineData(AccountType.Revenue, 90)]
    public void Debit_changes_balance_according_to_account_type(string type, decimal expected)
    {
        var account = Account.Create(Guid.NewGuid(), "A", "Account", type, 100);
        var contra = Account.Create(Guid.NewGuid(), "B", "Contra", AccountType.Asset, 100);
        var entry = JournalEntry.Record("key", "ref", "description",
            [new("A", 10, "DEBIT"), new("B", 10, "CREDIT")],
            new Dictionary<string, Account> { ["A"] = account, ["B"] = contra });

        Assert.Equal(expected, account.Balance);
        Assert.Equal(90, contra.Balance);
        Assert.Equal(2, entry.Postings.Count);
    }

    [Fact]
    public void Invalid_entry_does_not_change_any_balance()
    {
        var account = Account.Create(Guid.NewGuid(), "A", "Account", AccountType.Asset, 100);
        var accounts = new Dictionary<string, Account> { ["A"] = account };
        Assert.Throws<LedgerValidationException>(() => JournalEntry.Record("key", "ref", "description",
            [new("A", 10, "DEBIT"), new("A", 5, "CREDIT")], accounts));
        Assert.Equal(100, account.Balance);
        Assert.Throws<LedgerAccountNotFoundException>(() => JournalEntry.Record("key", "ref", "description",
            [new("A", 10, "DEBIT"), new("missing", 10, "CREDIT")], accounts));
        Assert.Equal(100, account.Balance);
    }

    [Fact]
    public void Settlement_splits_fare_and_keeps_debits_equal_to_credits()
    {
        var postings = SettlementPolicy.Calculate(100001.01m, "VND").Postings;
        Assert.Equal(20000.20m, postings.Single(p => p.AccountNumber == "4010").Amount);
        Assert.Equal(80000.81m, postings.Single(p => p.AccountNumber == "2020").Amount);
        Assert.Equal(postings.Where(p => p.Direction == "DEBIT").Sum(p => p.Amount),
            postings.Where(p => p.Direction == "CREDIT").Sum(p => p.Amount));
    }

    [Fact]
    public void Tiny_fare_does_not_generate_zero_amount_postings()
    {
        var postings = SettlementPolicy.Calculate(0.01m, "VND").Postings;
        Assert.Equal(2, postings.Count);
        Assert.All(postings, p => Assert.True(p.Amount > 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(1.001)]
    [InlineData(1000000000000)]
    public void Invalid_amount_is_rejected(decimal amount) =>
        Assert.Throws<LedgerValidationException>(() => SettlementPolicy.Calculate(amount, "VND"));

    [Fact]
    public void Unsupported_currency_is_rejected() =>
        Assert.Throws<LedgerValidationException>(() => SettlementPolicy.Calculate(100, "USD"));

    [Fact]
    public void Entity_rejects_three_decimal_precision_even_if_application_guard_is_bypassed()
    {
        var account = Account.Create(Guid.NewGuid(), "A", "Account", AccountType.Asset, 100);
        Assert.Throws<LedgerValidationException>(() => JournalEntry.Record("key", "ref", "description",
            [new("A", 1.001m, "DEBIT"), new("A", 1.001m, "CREDIT")],
            new Dictionary<string, Account> { ["A"] = account }));
        Assert.Equal(100, account.Balance);
    }
}
