namespace PaymentService.Application.Common.Exceptions;

public sealed class PaymentConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);
