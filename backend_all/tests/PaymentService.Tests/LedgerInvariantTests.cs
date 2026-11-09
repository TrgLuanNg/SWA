using PaymentService.Domain.Entities;
using Xunit;

namespace PaymentService.Tests;

public class LedgerInvariantTests
{
    [Fact]
    public void PostingDirection_ProvidesDebitAndCreditValues()
    {
        Assert.Equal("DEBIT", PostingDirection.Debit);
        Assert.Equal("CREDIT", PostingDirection.Credit);
    }
}
