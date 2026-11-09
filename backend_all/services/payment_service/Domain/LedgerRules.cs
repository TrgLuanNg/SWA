namespace PaymentService.Domain;

public static class LedgerRules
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

    public static void Balance(decimal amount)
    {
        if (Math.Abs(amount) > MaximumAmount || decimal.Round(amount, 2) != amount)
            throw new LedgerValidationException("Account balance must fit NUMERIC(14,2).");
    }

    public static void Currency(string? currency)
    {
        if (currency != "VND")
            throw new LedgerValidationException("Only VND is supported.");
    }
}
