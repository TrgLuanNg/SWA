using PaymentService.Domain;

namespace PaymentService.Application.Common;

/// <summary>
/// Guards applied to payment use-case input before it reaches the domain model.
/// Entity accounting invariants remain enforced by the domain types.
/// </summary>
public static class PaymentRequestGuard
{
    public const decimal MaximumAmount = 999999999999.99m;

    public static void Required(string? value, string name, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximumLength)
            throw new LedgerValidationException($"{name} is required and must not exceed {maximumLength} characters.");
    }

    public static void PositiveAmount(decimal amount)
    {
        if (amount <= 0 || amount > MaximumAmount || decimal.Round(amount, 2) != amount)
            throw new LedgerValidationException("Amount must be positive, fit NUMERIC(14,2), and have at most two decimal places.");
    }

    public static void Currency(string? currency)
    {
        if (currency != "VND")
            throw new LedgerValidationException("Only VND is supported.");
    }
}
