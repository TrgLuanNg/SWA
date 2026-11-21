namespace PaymentService.Domain;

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
