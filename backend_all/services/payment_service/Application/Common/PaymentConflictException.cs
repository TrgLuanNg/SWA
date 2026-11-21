namespace PaymentService.Application.Common;

public sealed class PaymentConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);
