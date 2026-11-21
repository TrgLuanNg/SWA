namespace PaymentService.Application.DTOs.Responses;

public record PostingDto(Guid Id, Guid JournalEntryId, Guid AccountId, decimal Amount,
    string Direction, DateTime CreatedAt, AccountDto? Account);
