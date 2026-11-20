namespace PaymentService.Domain;

public class Account
{
    private Account() { }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string AccountNumber { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Type { get; private set; } = AccountType.Asset;
    public decimal Balance { get; private set; }
    public string Currency { get; private set; } = "VND";
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    public static Account Create(Guid id, string number, string name, string type, decimal balance, string currency = "VND")
    {
        if (string.IsNullOrWhiteSpace(number) || number.Length > 32)
            throw new LedgerValidationException("number is required and must not exceed 32 characters.");
        if (string.IsNullOrWhiteSpace(name) || name.Length > 128)
            throw new LedgerValidationException("name is required and must not exceed 128 characters.");
        if (type is not (AccountType.Asset or AccountType.Liability or AccountType.Equity or AccountType.Revenue or AccountType.Expense))
            throw new LedgerValidationException("Invalid account type.");
        if (currency != "VND")
            throw new LedgerValidationException("Only VND is supported.");
        if (!LedgerMoney.Fits(balance))
            throw new LedgerValidationException("Account balance must fit NUMERIC(14,2).");
        return new Account { Id = id, AccountNumber = number, Name = name, Type = type, Balance = balance, Currency = currency };
    }

    internal decimal GetBalanceDelta(decimal amount, string direction)
    {
        var debitIncreases = Type is AccountType.Asset or AccountType.Expense;
        return (direction == PostingDirection.Debit) == debitIncreases ? amount : -amount;
    }

    internal void ApplyDelta(decimal delta) => Balance += delta;
}
