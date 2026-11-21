namespace PaymentService.Domain;

public sealed class LedgerValidationException(string message) : Exception(message);
