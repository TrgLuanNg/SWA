namespace PaymentService.Domain;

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
