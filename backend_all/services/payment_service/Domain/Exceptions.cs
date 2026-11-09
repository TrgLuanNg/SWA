namespace PaymentService.Domain;

public sealed class LedgerValidationException(string message) : Exception(message);

public sealed class LedgerAccountNotFoundException(string accountNumber)
    : Exception($"Account with number '{accountNumber}' does not exist in ledger.");
