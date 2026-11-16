namespace PaymentService.Application.DTOs.Requests;

public record WalletTopUpRequest(
    string UserId,
    decimal Amount,
    string ReferenceId,
    string? IdempotencyKey = null);
