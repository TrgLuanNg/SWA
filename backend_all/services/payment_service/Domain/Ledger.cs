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

/// <summary>
/// Accounting invariants shared by the ledger entities. These stay in the
/// domain model and never depend on application use-case rules.
/// </summary>
internal static class LedgerMoney
{
    public const decimal MaximumAmount = 999999999999.99m;

    public static bool Fits(decimal value) =>
        Math.Abs(value) <= MaximumAmount && decimal.Round(value, 2) == value;
}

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
        if (string.IsNullOrWhiteSpace(key) || key.Length > 128)
            throw new LedgerValidationException("key is required and must not exceed 128 characters.");
        if (referenceId?.Length > 128)
            throw new LedgerValidationException("ReferenceId must not exceed 128 characters.");
        if (string.IsNullOrWhiteSpace(description))
            throw new LedgerValidationException("description is required.");
        if (instructions.Count < 2)
            throw new LedgerValidationException("A journal entry must contain at least two postings.");

        decimal debits = 0, credits = 0;
        var normalized = new List<(Account Account, decimal Amount, string Direction)>();
        var deltas = new Dictionary<Account, decimal>();
        foreach (var instruction in instructions)
        {
            if (instruction.Amount <= 0 || !LedgerMoney.Fits(instruction.Amount))
                throw new LedgerValidationException("Amount must be positive, fit NUMERIC(14,2), and have at most two decimal places.");
            var direction = instruction.Direction?.ToUpperInvariant();
            if (direction is not (PostingDirection.Debit or PostingDirection.Credit))
                throw new LedgerValidationException("Direction must be DEBIT or CREDIT.");
            if (!accounts.TryGetValue(instruction.AccountNumber, out var account))
                throw new LedgerAccountNotFoundException(instruction.AccountNumber);
            if (account.Currency != "VND")
                throw new LedgerValidationException("Only VND is supported.");
            if (direction == PostingDirection.Debit) debits += instruction.Amount;
            else credits += instruction.Amount;
            normalized.Add((account, instruction.Amount, direction));
            deltas[account] = deltas.GetValueOrDefault(account) + account.GetBalanceDelta(instruction.Amount, direction);
        }

        if (debits != credits)
            throw new LedgerValidationException($"Double-entry invariant violated: Debits ({debits}) != Credits ({credits})");

        // Validate the entire entry before changing any account.
        foreach (var (account, delta) in deltas)
            if (!LedgerMoney.Fits(account.Balance + delta))
                throw new LedgerValidationException("Account balance must fit NUMERIC(14,2).");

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
