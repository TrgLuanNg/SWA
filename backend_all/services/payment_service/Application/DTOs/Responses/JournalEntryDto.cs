namespace PaymentService.Application.DTOs.Responses;

public record JournalEntryDto(Guid Id, string IdempotencyKey, string? ReferenceId,
    string Description, DateTime CreatedAt, IReadOnlyList<PostingDto> Postings);
