namespace PaymentService.Domain;

public static class AccountType
{
    public const string Asset = "ASSET";
    public const string Liability = "LIABILITY";
    public const string Equity = "EQUITY";
    public const string Revenue = "REVENUE";
    public const string Expense = "EXPENSE";
}

public static class PostingDirection
{
    public const string Debit = "DEBIT";
    public const string Credit = "CREDIT";
}

public record PostingInstruction(string AccountNumber, decimal Amount, string Direction);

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
        LedgerRules.Required(number, nameof(number), 32);
        LedgerRules.Required(name, nameof(name), 128);
        if (type is not (AccountType.Asset or AccountType.Liability or AccountType.Equity or AccountType.Revenue or AccountType.Expense))
            throw new LedgerValidationException("Invalid account type.");
        LedgerRules.Currency(currency);
        LedgerRules.Balance(balance);
        return new Account { Id = id, AccountNumber = number, Name = name, Type = type, Balance = balance, Currency = currency };
    }

    internal decimal GetBalanceDelta(decimal amount, string direction)
    {
        var debitIncreases = Type is AccountType.Asset or AccountType.Expense;
        return (direction == PostingDirection.Debit) == debitIncreases ? amount : -amount;
    }

    internal void ApplyDelta(decimal delta) => Balance += delta;
}

public class JournalEntry
{
    private readonly List<Posting> _postings = new();
    private JournalEntry() { }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string? ReferenceId { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public IReadOnlyCollection<Posting> Postings => _postings.AsReadOnly();

    public static JournalEntry Record(string key, string? referenceId, string description,
        IReadOnlyList<PostingInstruction> instructions, IReadOnlyDictionary<string, Account> accounts)
    {
        LedgerRules.Required(key, nameof(key), 128);
        if (referenceId?.Length > 128)
            throw new LedgerValidationException("ReferenceId must not exceed 128 characters.");
        LedgerRules.Required(description, nameof(description), int.MaxValue);
        if (instructions.Count < 2)
            throw new LedgerValidationException("A journal entry must contain at least two postings.");

        decimal debits = 0, credits = 0;
        var normalized = new List<(Account Account, decimal Amount, string Direction)>();
        var deltas = new Dictionary<Account, decimal>();
        foreach (var instruction in instructions)
        {
            LedgerRules.PositiveAmount(instruction.Amount);
            var direction = instruction.Direction?.ToUpperInvariant();
            if (direction is not (PostingDirection.Debit or PostingDirection.Credit))
                throw new LedgerValidationException("Direction must be DEBIT or CREDIT.");
            if (!accounts.TryGetValue(instruction.AccountNumber, out var account))
                throw new LedgerAccountNotFoundException(instruction.AccountNumber);
            LedgerRules.Currency(account.Currency);
            if (direction == PostingDirection.Debit) debits += instruction.Amount;
            else credits += instruction.Amount;
            normalized.Add((account, instruction.Amount, direction));
            deltas[account] = deltas.GetValueOrDefault(account) + account.GetBalanceDelta(instruction.Amount, direction);
        }

        if (debits != credits)
            throw new LedgerValidationException($"Double-entry invariant violated: Debits ({debits}) != Credits ({credits})");

        // Validate the entire entry before changing any account.
        foreach (var (account, delta) in deltas)
            LedgerRules.Balance(account.Balance + delta);

        var entry = new JournalEntry { IdempotencyKey = key, ReferenceId = referenceId, Description = description };
        foreach (var posting in normalized)
            entry._postings.Add(Posting.Create(entry.Id, posting.Account, posting.Amount, posting.Direction, entry.CreatedAt));
        foreach (var (account, delta) in deltas)
            account.ApplyDelta(delta);
        return entry;
    }
}

public class Posting
{
    private Posting() { }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid JournalEntryId { get; private set; }
    public Guid AccountId { get; private set; }
    public decimal Amount { get; private set; }
    public string Direction { get; private set; } = PostingDirection.Debit;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public Account? Account { get; private set; }

    internal static Posting Create(Guid entryId, Account account, decimal amount, string direction, DateTime createdAt) =>
        new() { JournalEntryId = entryId, AccountId = account.Id, Account = account, Amount = amount, Direction = direction, CreatedAt = createdAt };
}
