namespace PaymentService.Application.DTOs.Responses;

public record AccountDto(Guid Id, string AccountNumber, string Name, string Type,
    decimal Balance, string Currency, DateTime CreatedAt);
