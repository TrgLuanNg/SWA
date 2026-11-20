namespace PaymentService.Domain;

/// <summary>
/// Accounting invariants shared by the ledger entities. These stay in the
/// domain model and never depend on application use-case rules.
/// </summary>
internal static class LedgerMoney
{
    public const decimal MaximumAmount = 999999999999.99m;

    public static bool Fits(decimal value) =>
        Math.Abs(value) <= MaximumAmount && decimal.Round(value, 2) == value;
}
